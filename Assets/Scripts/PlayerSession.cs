using UnityEngine;

// Filled by GameAuth (Supabase access token of the signed-in player). Null/empty = guest: runs are not uploaded.
public static class PlayerSession
{
    public static string AccessToken;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { AccessToken = null; }
}
