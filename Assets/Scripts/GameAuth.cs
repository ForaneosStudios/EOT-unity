using System;
using System.Collections;
using System.Text;
using System.Text.RegularExpressions;
using Echoes.RunStatistics;
using UnityEngine;
using UnityEngine.Networking;

// Sign-in / sign-up with the same accounts as the web portal (Supabase Auth + EOT-backend profile).
// Logic only, no UI. Every call answers exactly once through `done` (on the main thread):
//   GameAuth.SignIn(email, password, done)
//   GameAuth.Register(username, email, password, confirmation, done)   username and email must be unique
//   GameAuth.CheckUsername(username, done)                             live check, e.g. when leaving the field
//   GameAuth.RequestPasswordReset(email, done)                         emails the portal's reset link
//   GameAuth.SignOut()
//   GameAuth.ValidateUsername / ValidateEmail / ValidatePassword       instant field errors (null = valid)
// State: SignedIn, Username, Email, Busy; Changed fires whenever any of them changes.
// The access token goes to PlayerSession and is refreshed before it expires. The session is kept in PlayerPrefs,
// so the player stays signed in between launches, offline too (finished runs queue until there is a connection).
// Rules mirror the PWA (registerPage.jsx, passwordRules.js); Supabase and the backend enforce them again.
public sealed class GameAuth : MonoBehaviour
{
    public sealed class Result
    {
        public bool ok;
        public string field;   // "username" | "email" | "password" | "confirmation" | null = the whole form
        public string message; // Spanish, ready to show
        public static Result Ok(string message = null) => new Result {ok = true, message = message};
        public static Result Fail(string field, string message) => new Result {field = field, message = message};
    }

    public static bool SignedIn => !string.IsNullOrEmpty(PlayerSession.AccessToken);
    public static bool Busy { get; private set; }
    public static string Username { get; private set; }
    public static string Email { get; private set; }
    public static event Action Changed;

    public const string PasswordHelp = "Mínimo 8 caracteres, con una mayúscula y un número.";
    const string Offline = "Sin conexión. Necesitas internet para continuar.";
    const string AccessKey = "eot.auth.access", RefreshKey = "eot.auth.refresh", UserKey = "eot.auth.username", EmailKey = "eot.auth.email";
    static readonly Regex EmailPattern = new Regex(@"^[^\s@]+@[^\s@]+\.[^\s@]+$");
    static readonly Regex UsernamePattern = new Regex("^[a-zA-Z0-9_]+$");
    static GameAuth instance;

    DemoRunSettings settings;
    Coroutine refreshLoop;

    [Serializable] sealed class Metadata { public string username; }
    [Serializable] sealed class Credentials { public string email, password; }
    [Serializable] sealed class SignUpBody { public string email, password; public Metadata data; }
    [Serializable] sealed class RefreshBody { public string refresh_token; }
    [Serializable] sealed class EmailBody { public string email; }
    [Serializable] sealed class ProfileBody { public string username; }
    [Serializable] sealed class AuthUser { public string email; public Metadata user_metadata; }
    [Serializable] sealed class TokenResponse { public string access_token, refresh_token; public int expires_in; public AuthUser user; }
    [Serializable] sealed class AuthError { public string error_code, error; }
    [Serializable] sealed class Profile { public string username; }
    [Serializable] sealed class Availability { public bool available; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instance = null; Busy = false; Username = Email = null; Changed = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (instance != null) return;
        var go = new GameObject("GameAuth_Runtime");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<GameAuth>();
    }

    void Awake()
    {
        settings = Resources.Load<DemoRunSettings>(DemoRunTracker.ConfigPath);
        if (settings == null) settings = ScriptableObject.CreateInstance<DemoRunSettings>();
        if (PlayerPrefs.GetString(RefreshKey, "").Length == 0) return;
        // Signed in on a previous launch. An expired token still identifies the owner of runs finished offline;
        // the uploader waits until the refresh below brings a valid one.
        PlayerSession.AccessToken = PlayerPrefs.GetString(AccessKey, "");
        Username = PlayerPrefs.GetString(UserKey, "");
        Email = PlayerPrefs.GetString(EmailKey, "");
        refreshLoop = StartCoroutine(RefreshLoop(0));
    }

    // ---------- Public API ----------

    public static string ValidateUsername(string username)
    {
        username = (username ?? "").Trim();
        if (username.Length == 0) return "El nombre de usuario es obligatorio.";
        if (username.Length < 4) return "Debe tener al menos 4 caracteres.";
        if (username.Length > 50) return "No puede superar 50 caracteres.";
        return UsernamePattern.IsMatch(username) ? null : "Solo letras, números y guion bajo.";
    }

    public static string ValidateEmail(string email)
    {
        email = (email ?? "").Trim();
        if (email.Length == 0) return "El correo electrónico es obligatorio.";
        return EmailPattern.IsMatch(email) ? null : "Introduce un correo válido.";
    }

    public static string ValidatePassword(string password)
    {
        if (string.IsNullOrEmpty(password)) return "La contraseña es obligatoria.";
        if (password.Length < 8) return "Debe tener al menos 8 caracteres.";
        if (password.Length > 72) return "No puede superar 72 caracteres.";
        return Regex.IsMatch(password, "[A-Z]") && Regex.IsMatch(password, "[0-9]") ? null : "Incluye al menos una mayúscula y un número.";
    }

    public static void SignIn(string email, string password, Action<Result> done)
    {
        email = (email ?? "").Trim();
        string error = ValidateEmail(email);
        if (error != null) { Answer(done, Result.Fail("email", error)); return; }
        if (string.IsNullOrEmpty(password)) { Answer(done, Result.Fail("password", "La contraseña es obligatoria.")); return; }
        Run(done, i => i.SignInRoutine(email, password, done));
    }

    public static void Register(string username, string email, string password, string confirmation, Action<Result> done)
    {
        username = (username ?? "").Trim();
        email = (email ?? "").Trim();
        Result invalid = ValidateUsername(username) is string u ? Result.Fail("username", u)
            : ValidateEmail(email) is string e ? Result.Fail("email", e)
            : ValidatePassword(password) is string p ? Result.Fail("password", p)
            : string.IsNullOrEmpty(confirmation) ? Result.Fail("confirmation", "Confirma tu contraseña.")
            : confirmation != password ? Result.Fail("confirmation", "Las contraseñas no coinciden.")
            : null;
        if (invalid != null) { Answer(done, invalid); return; }
        Run(done, i => i.RegisterRoutine(username, email, password, done));
    }

    // Doesn't set Busy: it can run while the player is still typing.
    public static void CheckUsername(string username, Action<Result> done)
    {
        username = (username ?? "").Trim();
        string error = ValidateUsername(username);
        if (error != null) { Answer(done, Result.Fail("username", error)); return; }
        if (instance == null) { Answer(done, Result.Fail(null, "El sistema de sesión no está listo.")); return; }
        instance.StartCoroutine(instance.CheckUsernameRoutine(username, done));
    }

    public static void RequestPasswordReset(string email, Action<Result> done)
    {
        email = (email ?? "").Trim();
        string error = ValidateEmail(email);
        if (error != null) { Answer(done, Result.Fail("email", error)); return; }
        Run(done, i => i.PasswordResetRoutine(email, done));
    }

    public static void SignOut()
    {
        if (instance == null || !SignedIn) return;
        string token = PlayerSession.AccessToken;
        instance.Clear();
        // Ends only this device's session (scope=local), never the portal's. Best effort.
        if (instance.AuthBase(out string auth))
            instance.StartCoroutine(Send(instance.AuthRequest(auth + "/logout?scope=local", "{}", token)));
    }

    // ---------- Flows ----------

    static void Run(Action<Result> done, Func<GameAuth, IEnumerator> routine)
    {
        if (instance == null) { Answer(done, Result.Fail(null, "El sistema de sesión no está listo.")); return; }
        if (Busy) { Answer(done, Result.Fail(null, "Espera a que termine la operación anterior.")); return; }
        instance.StartCoroutine(instance.Guarded(routine(instance)));
    }

    IEnumerator Guarded(IEnumerator routine)
    {
        Busy = true; Changed?.Invoke();
        try { yield return routine; }
        finally { Busy = false; Changed?.Invoke(); }
    }

    IEnumerator SignInRoutine(string email, string password, Action<Result> done)
    {
        if (!AuthBase(out string auth)) { Answer(done, NotConfigured()); yield break; }
        using (var req = AuthRequest(auth + "/token?grant_type=password", JsonUtility.ToJson(new Credentials {email = email, password = password}), null))
        {
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) { Answer(done, AuthFailure(req)); yield break; }
            yield return Apply(req.downloadHandler.text, done);
        }
    }

    IEnumerator RegisterRoutine(string username, string email, string password, Action<Result> done)
    {
        if (!AuthBase(out string auth)) { Answer(done, NotConfigured()); yield break; }
        Result available = null;
        yield return CheckUsernameRoutine(username, r => available = r);
        if (!available.ok) { Answer(done, available); yield break; }

        // Supabase rejects a registered email; the username travels as metadata and becomes the profile below.
        var body = new SignUpBody {email = email, password = password, data = new Metadata {username = username}};
        using (var req = AuthRequest(auth + "/signup", JsonUtility.ToJson(body), null))
        {
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) { Answer(done, AuthFailure(req)); yield break; }
            TokenResponse t = Parse<TokenResponse>(req.downloadHandler.text);
            if (string.IsNullOrEmpty(t?.access_token))
            {
                // Email confirmation is on: the profile is created on the first sign-in after confirming.
                Answer(done, Result.Ok("Te enviamos un correo para confirmar tu cuenta. Confírmala y luego inicia sesión."));
                yield break;
            }
            yield return Apply(req.downloadHandler.text, done);
        }
    }

    IEnumerator CheckUsernameRoutine(string username, Action<Result> done)
    {
        if (!ApiBase(out string api)) { Answer(done, NotConfigured()); yield break; }
        using (var req = UnityWebRequest.Get(api + "/users/availability?username=" + UnityWebRequest.EscapeURL(username)))
        {
            req.timeout = 60; // Render free-tier cold start
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) { Answer(done, Result.Fail(null, ServerMessage(req))); yield break; }
            Availability a = Parse<Availability>(req.downloadHandler.text);
            Answer(done, a == null ? Result.Fail(null, "Respuesta inesperada del servidor.")
                : a.available ? Result.Ok() : Result.Fail("username", "Este nombre de usuario ya está en uso."));
        }
    }

    IEnumerator PasswordResetRoutine(string email, Action<Result> done)
    {
        if (!ApiBase(out string api)) { Answer(done, NotConfigured()); yield break; }
        using (var req = BackendRequest("POST", api + "/auth/password-reset/request", JsonUtility.ToJson(new EmailBody {email = email}), null))
        {
            yield return req.SendWebRequest();
            // Same answer whether or not the email exists, like the portal.
            Answer(done, req.result == UnityWebRequest.Result.Success
                ? Result.Ok("Si el correo está registrado, te enviamos un enlace para restablecer tu contraseña.")
                : Result.Fail(null, ServerMessage(req)));
        }
    }

    // Stores the new session and makes sure the backend profile exists (created from the sign-up username, like
    // the portal's loadProfile). done == null for background refreshes.
    IEnumerator Apply(string json, Action<Result> done)
    {
        TokenResponse t = Parse<TokenResponse>(json);
        if (string.IsNullOrEmpty(t?.access_token) || string.IsNullOrEmpty(t.refresh_token))
        {
            Answer(done, Result.Fail(null, "Respuesta inesperada del servidor de sesión."));
            yield break;
        }
        PlayerSession.AccessToken = t.access_token;
        PlayerPrefs.SetString(AccessKey, t.access_token);
        PlayerPrefs.SetString(RefreshKey, t.refresh_token);
        if (!string.IsNullOrEmpty(t.user?.email)) Email = t.user.email;
        Save();
        if (refreshLoop != null) StopCoroutine(refreshLoop);
        refreshLoop = StartCoroutine(RefreshLoop(Mathf.Max(30, t.expires_in - 60)));

        if (ApiBase(out string api))
        {
            using (var me = BackendRequest("GET", api + "/users/me", null, t.access_token))
            {
                yield return me.SendWebRequest();
                if (me.result == UnityWebRequest.Result.Success) Username = Parse<Profile>(me.downloadHandler.text)?.username ?? Username;
                else if (me.responseCode == 403)
                {
                    string wanted = t.user?.user_metadata?.username?.Trim();
                    if (ValidateUsername(wanted) != null)
                    {
                        Clear();
                        Answer(done, Result.Fail(null, "La cuenta no tiene un nombre de usuario válido para crear su perfil. Contacta a soporte."));
                        yield break;
                    }
                    using (var create = BackendRequest("POST", api + "/users/me/profile", JsonUtility.ToJson(new ProfileBody {username = wanted}), t.access_token))
                    {
                        yield return create.SendWebRequest();
                        if (create.result == UnityWebRequest.Result.Success) Username = Parse<Profile>(create.downloadHandler.text)?.username ?? wanted;
                        else if (create.responseCode == 409)
                        {
                            Clear();
                            Answer(done, Result.Fail("username", "El nombre de usuario o el correo ya pertenecen a otra cuenta."));
                            yield break;
                        }
                        // Offline / server down: stay signed in, the next sign-in or refresh retries the profile.
                    }
                }
            }
        }
        Save();
        RunStatisticsUploader.FlushPending();
        Answer(done, Result.Ok());
    }

    // Refreshes `delay` seconds from now, then again before each new token expires.
    IEnumerator RefreshLoop(float delay)
    {
        while (true)
        {
            if (delay > 0) yield return new WaitForSecondsRealtime(delay);
            if (!AuthBase(out string auth)) { Debug.LogWarning(NotConfigured().message); yield break; }
            string body = JsonUtility.ToJson(new RefreshBody {refresh_token = PlayerPrefs.GetString(RefreshKey, "")});
            using (var req = AuthRequest(auth + "/token?grant_type=refresh_token", body, null))
            {
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                {
                    refreshLoop = null; // Apply starts the next one
                    yield return Apply(req.downloadHandler.text, null);
                    yield break;
                }
                if (IsSessionRejected(req.responseCode, ErrorCode(req))) { refreshLoop = null; Clear(); yield break; }
            }
            delay = 30; // offline or server down: keep the session and retry
        }
    }

    void Clear()
    {
        if (refreshLoop != null) { StopCoroutine(refreshLoop); refreshLoop = null; }
        foreach (string key in new[] {AccessKey, RefreshKey, UserKey, EmailKey}) PlayerPrefs.DeleteKey(key);
        PlayerPrefs.Save();
        PlayerSession.AccessToken = null;
        Username = Email = null;
        Changed?.Invoke();
    }

    void Save()
    {
        PlayerPrefs.SetString(UserKey, Username ?? "");
        PlayerPrefs.SetString(EmailKey, Email ?? "");
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    // ---------- Helpers ----------

    // The refresh token is dead (signed out elsewhere, reused, password reset): sign out. Anything else is temporary.
    public static bool IsSessionRejected(long code, string errorCode) =>
        code == 401 || code == 403 || code == 400 && errorCode != "over_request_rate_limit";

    public static Result AuthFailure(long code, string errorCode)
    {
        if (code == 0) return Result.Fail(null, Offline);
        switch (errorCode)
        {
            case "invalid_credentials": case "invalid_grant": return Result.Fail(null, "Correo o contraseña incorrectos.");
            case "email_not_confirmed": return Result.Fail("email", "Confirma tu correo desde el enlace que te enviamos antes de iniciar sesión.");
            case "user_already_exists": case "email_exists": return Result.Fail("email", "Este correo ya está registrado.");
            case "weak_password": return Result.Fail("password", PasswordHelp);
            case "email_address_invalid": return Result.Fail("email", "Introduce un correo válido.");
            case "over_request_rate_limit": case "over_email_send_rate_limit": return Result.Fail(null, "Demasiados intentos. Espera un momento.");
            case "signup_disabled": return Result.Fail(null, "El registro está deshabilitado por ahora.");
        }
        return Result.Fail(null, code >= 500 ? "El servidor de sesión no responde. Inténtalo más tarde." : "No se pudo completar la operación.");
    }

    static Result AuthFailure(UnityWebRequest req) =>
        AuthFailure(req.result == UnityWebRequest.Result.ConnectionError ? 0 : req.responseCode, ErrorCode(req));

    static string ServerMessage(UnityWebRequest req) =>
        req.result == UnityWebRequest.Result.ConnectionError ? Offline
        : req.responseCode == 429 ? "Demasiados intentos. Espera un momento."
        : "El servidor no responde. Inténtalo más tarde.";

    static Result NotConfigured() => Result.Fail(null, "Falta configurar el servidor en DemoRunStatisticsConfig.");

    bool AuthBase(out string auth)
    {
        string url = (settings.supabaseUrl ?? "").Trim().TrimEnd('/');
        auth = url + "/auth/v1";
        return Uri.TryCreate(url, UriKind.Absolute, out _) && !string.IsNullOrWhiteSpace(settings.supabasePublishableKey);
    }

    bool ApiBase(out string api)
    {
        api = (settings.apiBaseUrl ?? "").Trim().TrimEnd('/');
        return Uri.TryCreate(api, UriKind.Absolute, out _);
    }

    UnityWebRequest AuthRequest(string url, string json, string bearer)
    {
        var req = BackendRequest("POST", url, json, bearer);
        req.timeout = 20;
        req.SetRequestHeader("apikey", settings.supabasePublishableKey.Trim());
        return req;
    }

    static UnityWebRequest BackendRequest(string method, string url, string json, string bearer)
    {
        var req = new UnityWebRequest(url, method) {downloadHandler = new DownloadHandlerBuffer(), timeout = 60}; // Render cold start
        if (json != null)
        {
            req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            req.SetRequestHeader("Content-Type", "application/json");
        }
        if (bearer != null) req.SetRequestHeader("Authorization", "Bearer " + bearer);
        return req;
    }

    static IEnumerator Send(UnityWebRequest req) { using (req) yield return req.SendWebRequest(); }

    static string ErrorCode(UnityWebRequest req)
    {
        AuthError e = Parse<AuthError>(req.downloadHandler?.text);
        return e?.error_code ?? e?.error;
    }

    static T Parse<T>(string json) where T : class
    {
        try { return string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<T>(json); }
        catch { return null; }
    }

    static void Answer(Action<Result> done, Result result)
    {
        try { done?.Invoke(result); }
        catch (Exception e) { Debug.LogException(e); } // a UI bug must not break the session flow
    }
}
