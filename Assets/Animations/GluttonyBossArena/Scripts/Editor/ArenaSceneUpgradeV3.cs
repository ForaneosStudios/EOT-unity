#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Video;

namespace Echoes.GluttonyArena.Editor
{
    public static class ArenaSceneUpgradeV3
    {
        [MenuItem("Tools/Gluttony Boss Arena/Legacy/Update Selected Arena to V3")]
        static void UpdateSelected()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            { EditorUtility.DisplayDialog("Arena V3", "Stop Play Mode first.", "OK"); return; }
            BossArenaController2D arena = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<BossArenaController2D>() : null;
            if (arena == null) { EditorUtility.DisplayDialog("Arena V3", "Select your existing GluttonyBossArena in Hierarchy. Do not create another arena to update it.", "OK"); return; }
            string kit = FindKitRoot(); if (kit == null) { Debug.LogError("Cannot find GluttonyArenaBuilder."); return; }
            Undo.IncrementCurrentGroup(); int undo = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Update arena to V3");
            try
            {
                Apply(arena, kit, null, null, null);
                AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(arena.gameObject.scene);
                Selection.activeGameObject = arena.gameObject;
                EditorUtility.DisplayDialog("Arena V3 updated", "Small E hint above the player. Platforms reset when boss returns. Extra Llorona slot and victory flow added. Assign Llorona Prefab, Defeat Video and Menu Scene Asset in Inspector. Save with Ctrl+S.", "OK");
            }
            finally { Undo.CollapseUndoOperations(undo); }
        }
        public static void Apply(BossArenaController2D arena, string kit, GameObject llorona, VideoClip movie, SceneAsset menu)
        {
            ArenaHUD hud = arena.GetComponent<ArenaHUD>();
            if (hud == null || hud.bossHealthFrame == null || arena.GetComponent<ArenaHealingSoulSpawner2D>() == null)
            { ArenaSceneUpgrade.Apply(arena, kit, null, null); hud = arena.GetComponent<ArenaHUD>(); }
            Undo.RecordObject(hud, "Small overhead lever hint");
            hud.leverHintFontSize = 14; hud.leverHintWorldOffset = 0.25f;
            EditorUtility.SetDirty(hud);
            if (arena.platformSet != null)
            {
                Undo.RecordObject(arena.platformSet, "Platforms stay only until boss return");
                arena.platformSet.permanentAfterActivation = true; EditorUtility.SetDirty(arena.platformSet);
            }
            Undo.RecordObject(arena, "Extra Llorona spawn references");
            if (llorona != null) arena.lloronaPrefab = llorona;
            if (arena.lloronaPrefab == null) arena.lloronaPrefab = FindLloronaPrefab();
            Transform markers = arena.transform.Find("03_Markers"); if (markers == null) markers = arena.transform;
            arena.lloronaLeftSpawn = Marker(markers, "Spawn_Llorona_Left", new Vector3(-16.5f, 0.2f, 0));
            arena.lloronaRightSpawn = Marker(markers, "Spawn_Llorona_Right", new Vector3(16.5f, 0.2f, 0));
            ArenaVictoryFlow flow = arena.GetComponent<ArenaVictoryFlow>();
            if (flow == null) flow = Undo.AddComponent<ArenaVictoryFlow>(arena.gameObject);
            Undo.RecordObject(flow, "Configure post-movie victory screen");
            flow.arena = arena; flow.buttonFrame = hud.bossHealthFrame; flow.titleFont = hud.titleFont;
            flow.victoryBackground = ImportVictoryBackground(kit);
            if (movie != null) flow.defeatVideo = movie;
            if (menu != null) flow.menuSceneName = AssetDatabase.GetAssetPath(menu);
            else if (string.IsNullOrWhiteSpace(flow.menuSceneName)) flow.menuSceneName = FindEnabledMenuScene();
            EditorUtility.SetDirty(flow); EditorUtility.SetDirty(arena);
        }
        public static GameObject FindLloronaPrefab()
        {
            foreach (string id in AssetDatabase.FindAssets("Llorona t:Prefab"))
            {
                GameObject p = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(id));
                if (p != null && p.name.ToLowerInvariant().Contains("enemy")) return p;
            }
            return null;
        }
        public static string FindEnabledMenuScene()
        {
            string fallback = string.Empty;
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (!scene.enabled) continue;
                string name = Path.GetFileNameWithoutExtension(scene.path).ToLowerInvariant();
                if (name == "mainmenu" || name == "main_menu" || name == "menuprincipal") return scene.path;
                if (name.Contains("menu") && string.IsNullOrEmpty(fallback)) fallback = scene.path;
            }
            return fallback;
        }
        static Transform Marker(Transform parent, string name, Vector3 at)
        {
            Transform existing = parent.Find(name); if (existing != null) return existing;
            var obj = new GameObject(name); Undo.RegisterCreatedObjectUndo(obj, "Create Llorona spawn marker");
            obj.transform.SetParent(parent, false); obj.transform.localPosition = at; return obj.transform;
        }
        static Sprite ImportVictoryBackground(string kit)
        {
            string path = kit + "/Art/Backgrounds/Victory_Background.png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) { Debug.LogWarning("V3: copy the new Art folder, including Victory_Background.png."); return null; }
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true; importer.mipmapEnabled = false; importer.maxTextureSize = 4096; importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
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
