using System;
using System.Collections;
using System.Text;
using System.Text.RegularExpressions;
using Echoes.RunStatistics;
using UnityEngine;
using UnityEngine.Networking;

// Game sign-in with the player's web-portal account (Supabase Auth + EOT-backend profile). Logic only, no UI.
// Sign-up and password recovery live in the PWA; the game only opens those pages.
//   GameAuth.SignIn(email, password, done)   done gets a Result exactly once, on the main thread
//   GameAuth.SignOut()
//   GameAuth.OpenRegisterPage() / GameAuth.OpenForgotPasswordPage()
//   GameAuth.ValidateEmail(email)            instant field error (null = valid)
// State: SignedIn, Username, Email, Busy; Changed fires whenever any of them changes.
// The access token goes to PlayerSession and is refreshed before it expires. The session is kept in PlayerPrefs,
// so the player stays signed in between launches, offline too (finished runs queue until there is a connection).
public sealed class GameAuth : MonoBehaviour
{
    public sealed class Result
    {
        public bool ok;
        public string field;   // "email" | "password" | null = the whole form
        public string message; // Spanish, ready to show
        public static Result Ok(string message = null) => new Result {ok = true, message = message};
        public static Result Fail(string field, string message) => new Result {field = field, message = message};
    }

    public static bool SignedIn => !string.IsNullOrEmpty(PlayerSession.AccessToken);
    public static bool Busy { get; private set; }
    public static string Username { get; private set; }
    public static string Email { get; private set; }
    public static event Action Changed;

    const string Offline = "Sin conexión. Necesitas internet para iniciar sesión.";
    const string AccessKey = "eot.auth.access", RefreshKey = "eot.auth.refresh", UserKey = "eot.auth.username", EmailKey = "eot.auth.email";
    static readonly Regex EmailPattern = new Regex(@"^[^\s@]+@[^\s@]+\.[^\s@]+$");
    static readonly Regex UsernamePattern = new Regex("^[a-zA-Z0-9_]{4,50}$"); // backend CreateProfileRequest
    static GameAuth instance;

    DemoRunSettings settings;
    Coroutine refreshLoop;
    UnityWebRequest activeRequest;

    [Serializable] sealed class Metadata { public string username; }
    [Serializable] sealed class Credentials { public string email, password; }
    [Serializable] sealed class RefreshBody { public string refresh_token; }
    [Serializable] sealed class ProfileBody { public string username; }
    [Serializable] sealed class AuthUser { public string email; public Metadata user_metadata; }
    [Serializable] sealed class TokenResponse { public string access_token, refresh_token; public int expires_in; public AuthUser user; }
    [Serializable] sealed class AuthError { public string error_code, error; }
    [Serializable] sealed class Profile { public string username; }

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

    public static string ValidateEmail(string email)
    {
        email = (email ?? "").Trim();
        if (email.Length == 0) return "El correo electrónico es obligatorio.";
        return EmailPattern.IsMatch(email) ? null : "Introduce un correo válido.";
    }

    public static void SignIn(string email, string password, Action<Result> done)
    {
        email = (email ?? "").Trim();
        string error = ValidateEmail(email);
        if (error != null) { Answer(done, Result.Fail("email", error)); return; }
        if (string.IsNullOrEmpty(password)) { Answer(done, Result.Fail("password", "La contraseña es obligatoria.")); return; }
        if (instance == null) { Answer(done, Result.Fail(null, "El sistema de sesión no está listo.")); return; }
        if (Busy) { Answer(done, Result.Fail(null, "Espera a que termine el inicio de sesión.")); return; }
        instance.StartCoroutine(instance.SignInRoutine(email, password, done));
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

    // Local guest mode: cancel refresh/sign-in before clearing the session.
    // No logout request is required to play without an account on this device.
    public static void EnterOfflineMode()
    {
        if (instance != null)
        {
            if (instance.activeRequest != null)
            {
                UnityWebRequest request = instance.activeRequest;
                instance.activeRequest = null;
                try { request.Abort(); }
                catch (ObjectDisposedException) { }
                catch (NullReferenceException) { } // Unity native request already released.
            }
            instance.StopAllCoroutines();
            instance.refreshLoop = null;
            instance.Clear();
        }
        else
        {
            PlayerSession.AccessToken = null;
            foreach (string key in new[] { AccessKey, RefreshKey, UserKey, EmailKey }) PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
            Username = Email = null;
        }
        Busy = false;
        Changed?.Invoke();
    }

    public static void OpenRegisterPage() => OpenPortal("/register");
    public static void OpenForgotPasswordPage() => OpenPortal("/auth/forgot-password");

    // ---------- Flows ----------

    static void OpenPortal(string path)
    {
        string url = instance != null ? (instance.settings.portalUrl ?? "").Trim().TrimEnd('/') : "";
        if (Uri.TryCreate(url, UriKind.Absolute, out _)) Application.OpenURL(url + path);
        else Debug.LogWarning("GameAuth: portalUrl is not set in DemoRunStatisticsConfig.");
    }

    IEnumerator SignInRoutine(string email, string password, Action<Result> done)
    {
        if (!AuthBase(out string auth)) { Answer(done, NotConfigured()); yield break; }
        Busy = true; Changed?.Invoke();
        try
        {
            using (var req = AuthRequest(auth + "/token?grant_type=password", JsonUtility.ToJson(new Credentials {email = email, password = password}), null))
            {
                yield return SendTracked(req);
                if (req.result != UnityWebRequest.Result.Success) { Answer(done, SignInFailure(req)); yield break; }
                yield return Apply(req.downloadHandler.text, done);
            }
        }
        finally { Busy = false; Changed?.Invoke(); }
    }

    // Stores the new session and makes sure the backend profile exists. Accounts made in the PWA already have one;
    // if not (e.g. email confirmed later) it's created from the sign-up username, like the PWA's loadProfile.
    // done == null for background refreshes.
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
                yield return SendTracked(me);
                if (me.result == UnityWebRequest.Result.Success) Username = Parse<Profile>(me.downloadHandler.text)?.username ?? Username;
                else if (me.responseCode == 403)
                {
                    string wanted = t.user?.user_metadata?.username?.Trim();
                    if (string.IsNullOrEmpty(wanted) || !UsernamePattern.IsMatch(wanted))
                    {
                        Clear();
                        Answer(done, Result.Fail(null, "Tu cuenta aún no tiene perfil. Inicia sesión una vez en el portal web y vuelve a intentarlo."));
                        yield break;
                    }
                    using (var create = BackendRequest("POST", api + "/users/me/profile", JsonUtility.ToJson(new ProfileBody {username = wanted}), t.access_token))
                    {
                        yield return SendTracked(create);
                        if (create.result == UnityWebRequest.Result.Success) Username = Parse<Profile>(create.downloadHandler.text)?.username ?? wanted;
                        else if (create.responseCode == 409)
                        {
                            Clear();
                            Answer(done, Result.Fail(null, "Tu nombre de usuario o correo ya pertenece a otra cuenta. Revísalo en el portal web."));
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
                yield return SendTracked(req);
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

    public static Result SignInFailure(long code, string errorCode)
    {
        if (code == 0) return Result.Fail(null, Offline);
        switch (errorCode)
        {
            case "invalid_credentials": case "invalid_grant": return Result.Fail(null, "Correo o contraseña incorrectos.");
            case "email_not_confirmed": return Result.Fail("email", "Confirma tu correo desde el enlace que te enviamos antes de iniciar sesión.");
            case "over_request_rate_limit": return Result.Fail(null, "Demasiados intentos. Espera un momento.");
        }
        return Result.Fail(null, code >= 500 ? "El servidor de sesión no responde. Inténtalo más tarde." : "No se pudo iniciar sesión.");
    }

    static Result SignInFailure(UnityWebRequest req) =>
        SignInFailure(req.result == UnityWebRequest.Result.ConnectionError ? 0 : req.responseCode, ErrorCode(req));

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

    // The request remains owned by its caller's using block. Clear the handle
    // before that block can dispose the native request, including cancellation.
    IEnumerator SendTracked(UnityWebRequest request)
    {
        activeRequest = request;
        try { yield return request.SendWebRequest(); }
        finally
        {
            if (ReferenceEquals(activeRequest, request)) activeRequest = null;
        }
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
