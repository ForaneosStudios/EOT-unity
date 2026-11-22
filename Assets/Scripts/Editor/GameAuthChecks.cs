#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

// Offline checks of GameAuth's rules (no network, no PlayerPrefs). The flows themselves need a real Supabase project.
public static class GameAuthChecks
{
    [MenuItem("Tools/Echoes/Auth/Run Checks")]
    public static void Run()
    {
        RunChecks();
        Debug.Log("GameAuth: checks passed.");
        EditorUtility.DisplayDialog("GameAuth", "Checks passed. Sign-in and sign-up still need a real Supabase project.", "OK");
    }

    public static void RunChecks()
    {
        Require(GameAuth.ValidateUsername("ivan_01") == null && GameAuth.ValidateUsername("  ivan  ") == null, "valid usernames (trimmed)");
        Require(GameAuth.ValidateUsername("") != null && GameAuth.ValidateUsername("abc") != null && GameAuth.ValidateUsername(new string('a', 51)) != null, "username length 4..50");
        Require(GameAuth.ValidateUsername("iván") != null && GameAuth.ValidateUsername("ivan eot") != null && GameAuth.ValidateUsername("ivan-1") != null, "username only a-z, 0-9, _");

        Require(GameAuth.ValidateEmail("a@b.co") == null && GameAuth.ValidateEmail(" a@b.co ") == null, "valid email");
        Require(GameAuth.ValidateEmail("") != null && GameAuth.ValidateEmail("a@b") != null && GameAuth.ValidateEmail("a b@c.d") != null, "invalid email");

        Require(GameAuth.ValidatePassword("Secreto1") == null, "valid password");
        Require(GameAuth.ValidatePassword("Secr1") != null && GameAuth.ValidatePassword("secreto1") != null && GameAuth.ValidatePassword("Secretos") != null
            && GameAuth.ValidatePassword("A1" + new string('a', 71)) != null, "password: 8..72, one uppercase and one number");

        Require(GameAuth.AuthFailure(400, "invalid_credentials").field == null && GameAuth.AuthFailure(422, "user_already_exists").field == "email"
            && GameAuth.AuthFailure(422, "weak_password").field == "password" && GameAuth.AuthFailure(0, null).message.StartsWith("Sin conexión"), "Supabase errors map to the right field");

        Require(GameAuth.IsSessionRejected(400, "refresh_token_not_found") && GameAuth.IsSessionRejected(401, null)
            && !GameAuth.IsSessionRejected(0, null) && !GameAuth.IsSessionRejected(503, null) && !GameAuth.IsSessionRejected(429, null)
            && !GameAuth.IsSessionRejected(400, "over_request_rate_limit"), "only a dead refresh token signs the player out");
    }

    static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException("GameAuth check failed: " + message); }
}
#endif
