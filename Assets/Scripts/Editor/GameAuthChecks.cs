#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

// Offline checks of GameAuth's rules (no network, no PlayerPrefs). Signing in needs a real account.
public static class GameAuthChecks
{
    [MenuItem("Tools/Echoes/Auth/Run Checks")]
    public static void Run()
    {
        RunChecks();
        Debug.Log("GameAuth: checks passed.");
        EditorUtility.DisplayDialog("GameAuth", "Checks passed. Signing in still needs a real account.", "OK");
    }

    public static void RunChecks()
    {
        Require(GameAuth.ValidateEmail("a@b.co") == null && GameAuth.ValidateEmail(" a@b.co ") == null, "valid email");
        Require(GameAuth.ValidateEmail("") != null && GameAuth.ValidateEmail("a@b") != null && GameAuth.ValidateEmail("a b@c.d") != null, "invalid email");

        Require(GameAuth.SignInFailure(400, "invalid_credentials").message == "Correo o contraseña incorrectos."
            && GameAuth.SignInFailure(400, "email_not_confirmed").field == "email"
            && GameAuth.SignInFailure(0, null).message.StartsWith("Sin conexión")
            && GameAuth.SignInFailure(503, null).message.Contains("no responde"), "Supabase errors map to readable messages");

        Require(GameAuth.IsSessionRejected(400, "refresh_token_not_found") && GameAuth.IsSessionRejected(401, null)
            && !GameAuth.IsSessionRejected(0, null) && !GameAuth.IsSessionRejected(503, null) && !GameAuth.IsSessionRejected(429, null)
            && !GameAuth.IsSessionRejected(400, "over_request_rate_limit"), "only a dead refresh token signs the player out");
    }

    static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException("GameAuth check failed: " + message); }
}
#endif
