#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace Echoes.GluttonyArena.Editor
{
    [CustomEditor(typeof(BossArenaController2D))]
    public sealed class ArenaControllerInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var arena = (BossArenaController2D)target;
            EditorGUILayout.Space();
            if (arena.bossHealth is ArenaDemoHealth)
                EditorGUILayout.HelpBox("TEST BOSS ONLY: phase/lever preview, no boss combat AI. Assign your actual boss when ready.", MessageType.Warning);
            if (GUILayout.Button("Configure Departure / Return / Entrance"))
            { Selection.activeGameObject = arena.gameObject; ArenaTransitionsInstaller.ConfigureSelected(); }
            if (GUILayout.Button("Validate Arena References")) Validate(arena);
            using (new EditorGUI.DisabledScope(!Application.isPlaying))
            {
                EditorGUILayout.LabelField("Play Mode Test", EditorStyles.boldLabel);
                if (GUILayout.Button("Start Fight")) arena.BeginFight();
                if (GUILayout.Button("Trigger Wave Now")) arena.DebugWave();
                if (GUILayout.Button("Finish Wave Now")) arena.DebugEndWave();
                if (GUILayout.Button("Reset Encounter")) arena.ResetFight();
            }
        }
        [MenuItem("Tools/Gluttony Boss Arena/Validate Selected Arena")]
        static void ValidateSelected()
        {
            BossArenaController2D arena = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<BossArenaController2D>() : null;
            if (arena == null) { EditorUtility.DisplayDialog("Arena", "Select GluttonyBossArena in Hierarchy first.", "OK"); return; }
            Validate(arena);
        }
        public static void Validate(BossArenaController2D arena)
        {
            int errors = 0, warnings = 0;
            if (arena.player == null) { Debug.LogError("Arena: Player missing.", arena); errors++; }
            if (arena.bossRoot == null) { Debug.LogError("Arena: Boss Root missing.", arena); errors++; }
            var reader = new ArenaHealthReader();
            if (!reader.Bind(arena.bossHealth)) { Debug.LogError("Arena: Boss Health needs CurrentHealth and MaxHealth properties.", arena); errors++; }
            if (arena.platformSet == null || arena.platformSet.platforms == null || arena.platformSet.platforms.Length == 0)
            { Debug.LogError("Arena: platform references missing.", arena); errors++; }
            if (arena.lever == null || arena.lever.player == null || arena.lever.worldCamera == null)
            { Debug.LogError("Arena: lever player/camera missing.", arena); errors++; }
            if (arena.secondThreshold >= arena.firstThreshold)
            { Debug.LogError("Arena: Second Threshold must be below First Threshold.", arena); errors++; }
            bool anyEnemy = false;
            if (arena.enemyPrefabs != null) foreach (GameObject p in arena.enemyPrefabs) if (p != null) anyEnemy = true;
            if (!anyEnemy) { Debug.LogWarning("Arena: no Enemy Prefabs assigned. Waves will be empty.", arena); warnings++; }
            ArenaHealingSoulSpawner2D rewards = arena.GetComponent<ArenaHealingSoulSpawner2D>();
            if (rewards == null || rewards.redSoulPrefab == null)
            { Debug.LogWarning("Arena: assign your healing RedSoul prefab on Arena Healing Soul Spawner 2D.", arena); warnings++; }
            if (arena.lloronaPrefab == null)
            { Debug.LogWarning("Arena V3: assign Llorona Prefab to guarantee one extra Llorona per wave.", arena); warnings++; }
            ArenaVictoryFlow victory = arena.GetComponent<ArenaVictoryFlow>();
            if (victory == null || victory.defeatVideo == null)
            { Debug.LogWarning("Arena V3: assign Defeat Video on Arena Victory Flow for the defeat cinematic.", arena); warnings++; }
            if (victory == null || string.IsNullOrWhiteSpace(victory.menuSceneName))
            { Debug.LogWarning("Arena V3: assign Menu Scene Asset on Arena Victory Flow for the return button.", arena); warnings++; }
            int platformLayer = LayerMask.NameToLayer("ArenaPlatforms");
            if (platformLayer < 0) { Debug.LogWarning("Arena V4: run Update Selected Arena to V4 to create the platform layer and update Player ground masks.", arena); warnings++; }
            if (platformLayer >= 0 && arena.player != null && Physics2D.GetIgnoreLayerCollision(arena.player.gameObject.layer, platformLayer))
            { Debug.LogWarning("Arena V4: enable Player/ArenaPlatforms in the Physics 2D Layer Collision Matrix.", arena); warnings++; }
            if (arena.lloronaPrefab != null && arena.enableLloronaAimedAttacks)
            {
                MonoBehaviour ai = ArenaReflection.Named(arena.lloronaPrefab, "LloronaPatrol");
                if (ai == null || ArenaReflection.Read<Component>(ai, "wavePrefab", null) == null)
                { Debug.LogWarning("Arena V4: extra Llorona needs its configured LloronaPatrol and Wave Prefab for aimed shots.", arena); warnings++; }
            }
            if (arena.bossTransition == null)
            { Debug.LogWarning("Arena: run Configure Transitions And Entrance to expose the jump/return settings.", arena); warnings++; }
            if (!(ArenaReflection.Named(arena.bossRoot, "GluttonyBoss2D") is IArenaBossPresentation) && !(arena.bossHealth is ArenaDemoHealth))
            { Debug.LogWarning("Arena: import the matching combat package for the animated departure and return poses.", arena); warnings++; }
            int ground = LayerMask.NameToLayer("Ground");
            if (arena.player != null && ground >= 0 && Physics2D.GetIgnoreLayerCollision(arena.player.gameObject.layer, ground))
            { Debug.LogError("Arena: Player/Ground collision is disabled in Physics 2D Layer Collision Matrix.", arena); errors++; }
            if (arena.bossHealth is ArenaDemoHealth) { Debug.LogWarning("Arena uses the visual test boss; no combat AI.", arena); warnings++; }
            Debug.Log("Arena validation: " + errors + " errors, " + warnings + " warnings. Adjust spawn/return heights and test jumps in Play Mode.", arena);
            EditorUtility.DisplayDialog("Arena validation", errors + " errors / " + warnings + " warnings. Details in Console.", "OK");
        }
    }
}
#endif
