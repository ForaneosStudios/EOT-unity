#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Echoes.GluttonyArena.Editor
{
    public static class ArenaSceneUpgradeV4
    {
        [MenuItem("Tools/Gluttony Boss Arena/Update Selected Arena to V4")]
        static void UpdateSelected()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            { EditorUtility.DisplayDialog("Arena V4", "Stop Play Mode first.", "OK"); return; }
            BossArenaController2D arena = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<BossArenaController2D>() : null;
            if (arena == null) { EditorUtility.DisplayDialog("Arena V4", "Select your existing GluttonyBossArena in Hierarchy. Do not create another arena to update it.", "OK"); return; }
            string kit = FindKitRoot(); if (kit == null) { Debug.LogError("Arena V4: installer not found."); return; }
            Undo.IncrementCurrentGroup(); int undo = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Update arena dynamics to V4");
            try
            {
                Apply(arena, kit);
                AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(arena.gameObject.scene);
                EditorUtility.DisplayDialog("Arena V4 updated", "Enemies now spawn on the ground. Platforms use ArenaPlatforms; Player ground masks updated. Arena enemies can descend. Extra Llorona gets aimed aerial shots from its own wave prefab. 4 kills return the boss early; 30s remains the maximum. Video/menu/soul references preserved. Save with Ctrl+S and test in Play Mode.", "OK");
            }
            catch (Exception e) { Debug.LogException(e); EditorUtility.DisplayDialog("Arena V4", "Setup stopped. Check Console and undo if needed.", "OK"); }
            finally { Undo.CollapseUndoOperations(undo); }
        }
        public static void Apply(BossArenaController2D arena, string kit)
        {
            int platformLayer = EnsureLayer();
            if (platformLayer < 0) throw new InvalidOperationException("No free user layer. Create an ArenaPlatforms layer in Project Settings and run the updater again; existing layers were not overwritten.");
            if (arena.GetComponent<ArenaVictoryFlow>() == null) ArenaSceneUpgradeV3.Apply(arena, kit, null, null, null);
            Undo.RecordObject(arena, "V4 ground waves and kill objective");
            arena.finishWaveOnKillGoal = true; arena.killsToReturnBoss = 4; arena.waveSeconds = 30;
            arena.enableEnemyPlatformDescent = true; arena.enableLloronaAimedAttacks = true;
            arena.enemyDescentDelay = 1; arena.lloronaAimWindup = 0.85f; arena.lloronaAimCooldown = 3.8f;
            arena.lloronaAimRange = 14;
            arena.upperSpawns = new Transform[0];
            if (arena.platformSet != null && arena.platformSet.platforms != null)
                foreach (Transform platform in arena.platformSet.platforms)
                    if (platform != null)
                        foreach (Collider2D col in platform.GetComponentsInChildren<Collider2D>(true))
                        { Undo.RecordObject(col.gameObject, "Separate platform query layer"); col.gameObject.layer = platformLayer; }
            if (arena.player != null)
                foreach (MonoBehaviour script in arena.player.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (script == null || !script.GetType().Name.StartsWith("Player")) continue;
                    var serialized = new SerializedObject(script);
                    bool changed = false;
                    foreach (string name in new[] { "groundLayer", "groundLayers", "platformLayers", "oneWayLayers" })
                    {
                        SerializedProperty field = serialized.FindProperty(name);
                        if (field == null || field.propertyType != SerializedPropertyType.LayerMask) continue;
                        if (!changed) { Undo.RecordObject(script, "Keep Player grounded on ArenaPlatforms"); changed = true; }
                        field.intValue |= 1 << platformLayer;
                    }
                    if (changed)
                    {
                        serialized.ApplyModifiedProperties(); EditorUtility.SetDirty(script);
                        if (PrefabUtility.IsPartOfPrefabInstance(script)) PrefabUtility.RecordPrefabInstancePropertyModifications(script);
                    }
                }
            EditorUtility.SetDirty(arena);
        }
        static int EnsureLayer()
        {
            int present = LayerMask.NameToLayer("ArenaPlatforms"); if (present >= 0) return present;
            UnityEngine.Object manager = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0];
            var serialized = new SerializedObject(manager); SerializedProperty layers = serialized.FindProperty("layers");
            for (int i = 8; i < 32; i++)
                if (string.IsNullOrEmpty(layers.GetArrayElementAtIndex(i).stringValue))
                {
                    Undo.RecordObject(manager, "Create ArenaPlatforms layer"); layers.GetArrayElementAtIndex(i).stringValue = "ArenaPlatforms";
                    serialized.ApplyModifiedProperties(); return i;
                }
            return -1;
        }
        static string FindKitRoot()
        {
            foreach (string id in AssetDatabase.FindAssets("GluttonyArenaBuilder t:MonoScript"))
            {
                string path = AssetDatabase.GUIDToAssetPath(id);
                MonoScript script = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
                if (script != null && script.GetClass() == typeof(GluttonyArenaBuilder))
                    return Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(path))).Replace('\\', '/');
            }
            return null;
        }
    }
}
#endif
