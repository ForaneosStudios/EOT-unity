using UnityEngine;

// Filled by the Google login (Supabase access token). Null/empty = guest: runs are not uploaded.
// After setting it, call Echoes.RunStatistics.RunStatisticsUploader.FlushPending() to send queued runs.
public static class PlayerSession
{
    public static string AccessToken;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { AccessToken = null; }
}
