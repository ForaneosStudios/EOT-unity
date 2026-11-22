using System;
using UnityEngine;
namespace Echoes.RunStatistics
{
    // Links a run achievement id (DemoRunModel.Snapshot) to the backend achievement.
    [Serializable]
    public sealed class AchievementLink
    {
        public string runAchievementId;
        [Tooltip("achievements.ach_id in the backend. Preferred: survives renames and works for hidden achievements.")]
        public string achId;
        [Tooltip("Fallback when achId is empty: exact ach_name. Hidden achievements can't be matched by name.")]
        public string achName;
        [Tooltip("On: each run adds its count (enemies, souls). Off: completes the achievement when this run unlocks it.")]
        public bool cumulative;
        public AchievementLink() { }
        public AchievementLink(string id, string uuid, string name, bool sum) { runAchievementId = id; achId = uuid; achName = name; cumulative = sum; }
    }

    [CreateAssetMenu(menuName="Echoes/Run Statistics Settings")]
    public sealed class DemoRunSettings : ScriptableObject
    {
        public string[] gameplayScenes = {"Chapter01"};
        public string[] menuScenes = {"Menu"};
        public bool exportOnCompletion = true;
        public bool exportOnAbandon = true;

        [Header("Upload to EOT-backend")]
        [Tooltip("Base URL including /api/v1. Empty = runs stay queued locally.")]
        public string apiBaseUrl = "https://eot-backend.onrender.com/api/v1";

        [Header("Login (Supabase Auth, same project as the web portal)")]
        [Tooltip("Project URL, e.g. https://xxxx.supabase.co (the PWA's VITE_SUPABASE_URL).")]
        public string supabaseUrl = "https://doiaokokvbkiqfrqgmha.supabase.co";
        [Tooltip("Publishable key (the PWA's VITE_SUPABASE_PUBLISHABLE_KEY). Public by design. Never a secret / service_role key.")]
        public string supabasePublishableKey = "sb_publishable_ydRvRMJoIAoKI8XT5K7i4Q_OSGWF8Ba";
        [Tooltip("Web portal (PWA). The game opens its sign-up and password recovery pages.")]
        public string portalUrl = "https://eot-pwa.vercel.app";
        // Production ids (Supabase achievements table, 2026-11-21). The last two are hidden, so they're matched by achId only.
        public AchievementLink[] achievementLinks = {
            new AchievementLink("escape_underground_prison", "7614a17f-7f28-4cf7-a9a9-2b4e5ddf0c6f", "Ascenso del espectro carmesí", false),
            new AchievementLink("complete_crimson_hall", "34247027-cc41-45e8-8d3a-4d1e47c66814", "Descenso al Salón Carmesí", false),
            new AchievementLink("defeat_100_enemies", "a655df10-26a1-445a-8689-3705e84083a7", "Azote del osario", true),
            new AchievementLink("absorb_10_souls", "22df76b9-3cda-45d7-9644-a6af617cc7c0", "Susurros absorbidos", true),
            new AchievementLink("defeat_gluttony", "085843d8-d231-4097-9478-88fa472b7721", "El banquete termina", false),
            new AchievementLink("complete_demo_under_20_minutes", "705b530f-666d-47cb-a496-ece66c1492f2", "Legado veloz", false)};
    }
}
