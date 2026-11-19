#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Echoes.GluttonyArena.Editor
{
    public static class ArenaSceneUpgrade
    {
        [MenuItem("Tools/Gluttony Boss Arena/Legacy/Update Selected Arena to V2")]
        public static void UpdateSelected()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            { EditorUtility.DisplayDialog("Arena", "Stop Play Mode before updating the scene.", "OK"); return; }
            BossArenaController2D arena = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<BossArenaController2D>() : null;
            if (arena == null) { EditorUtility.DisplayDialog("Arena", "Select the existing GluttonyBossArena root in Hierarchy first. Do not create another arena.", "OK"); return; }
            string kit = FindKitRoot();
            if (string.IsNullOrEmpty(kit)) { Debug.LogError("Arena V2: cannot locate installer."); return; }
            Undo.IncrementCurrentGroup(); int undo = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Update existing Gluttony arena to V2");
            try
            {
                Apply(arena, kit, null, null);
                EditorSceneManager.MarkSceneDirty(arena.gameObject.scene);
                AssetDatabase.SaveAssets();
                var rewards = arena.GetComponent<ArenaHealingSoulSpawner2D>();
                string soul = rewards != null && rewards.redSoulPrefab != null ? "RedSoul prefab assigned." : "Assign your RedSoul prefab on Arena Healing Soul Spawner 2D (it was not found automatically).";
                EditorUtility.DisplayDialog("Arena updated", "Updated this arena without recreating it. E opens the lever menu. Platforms stay active. Upper candles removed. Camera closer. Enemy cap 4, interval 12s. " + soul + " Save the scene with Ctrl+S.", "OK");
            }
            catch (Exception e) { Debug.LogException(e); }
            finally { Undo.CollapseUndoOperations(undo); }
        }
        public static void Apply(BossArenaController2D arena, string kit, GameObject soulPrefab, Sprite frame)
        {
            Undo.RecordObject(arena, "Reduce arena waves");
            arena.maximumLivingEnemies = 4; arena.spawnInterval = 12;
            if (arena.platformSet != null)
            { Undo.RecordObject(arena.platformSet, "Keep platforms active"); arena.platformSet.permanentAfterActivation = true; EditorUtility.SetDirty(arena.platformSet); }
            if (arena.lever != null)
            { Undo.RecordObject(arena.lever, "Configure E lever menu"); arena.lever.lockPlayerDuringMenu = true; EditorUtility.SetDirty(arena.lever); }
            if (arena.arenaCamera != null)
            {
                var cam = arena.arenaCamera; Undo.RecordObject(cam, "Zoom arena camera");
                cam.followWithCloserView = true; cam.closerOrthographicSize = 8; cam.followPlayer = arena.player;
                cam.arenaOrigin = arena.transform; cam.lowestCenterY = 6.8f;
                if (cam.arenaCamera != null) { Undo.RecordObject(cam.arenaCamera, "Zoom lens"); cam.arenaCamera.orthographicSize = 8; }
                Undo.RecordObject(cam.transform, "Lower camera center");
                cam.transform.localPosition = new Vector3(cam.transform.localPosition.x, 6.8f, cam.transform.localPosition.z);
                EditorUtility.SetDirty(cam);
            }
            foreach (Transform t in arena.GetComponentsInChildren<Transform>(true))
                if (t != null && t.name.StartsWith("Candles_Animated") && arena.transform.InverseTransformPoint(t.position).y > 1.8f)
                    Undo.DestroyObjectImmediate(t.gameObject);
            ArenaHUD hud = arena.GetComponent<ArenaHUD>();
            if (hud == null) hud = Undo.AddComponent<ArenaHUD>(arena.gameObject);
            Undo.RecordObject(hud, "Style independent boss HUD");
            hud.arena = arena; hud.lever = arena.lever; hud.platforms = arena.platformSet;
            hud.bossHealthFrame = frame != null ? frame : ImportHealthFrame(kit);
            hud.titleFont = AssetDatabase.LoadAssetAtPath<Font>(kit + "/Art/Fonts/Boss_Title.ttf");
            hud.bossBarOffset = new Vector2(24, 22); hud.bossBarMaxWidth = 500; hud.bossBarScreenWidth = 0.40f;
            EditorUtility.SetDirty(hud);
            var rewards = arena.GetComponent<ArenaHealingSoulSpawner2D>();
            if (rewards == null) rewards = Undo.AddComponent<ArenaHealingSoulSpawner2D>(arena.gameObject);
            Undo.RecordObject(rewards, "Assign red soul rewards");
            rewards.platformSet = arena.platformSet;
            if (soulPrefab != null) rewards.redSoulPrefab = soulPrefab;
            if (rewards.redSoulPrefab == null) rewards.redSoulPrefab = FindRedSoulPrefab();
            Transform markers = FindOrMake(arena.transform, "03_Markers", Vector3.zero);
            rewards.soulContainer = FindOrMake(arena.transform, "08_Healing_Souls", Vector3.zero);
            var drops = new List<Transform>();
            float[] xs = { -13, -8, 8, 13 };
            string[] names = { "RedSoul_Left_1", "RedSoul_Left_2", "RedSoul_Right_1", "RedSoul_Right_2" };
            for (int i = 0; i < xs.Length; i++) drops.Add(FindOrMake(markers, names[i], new Vector3(xs[i], 0.7f, 0)));
            rewards.dropPoints = drops.ToArray();
            EditorUtility.SetDirty(rewards); EditorUtility.SetDirty(arena);
        }
        public static GameObject FindRedSoulPrefab()
        {
            string[] ids = AssetDatabase.FindAssets("RedSoul t:Prefab");
            GameObject fallback = null;
            foreach (string id in ids)
            {
                GameObject candidate = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(id));
                if (candidate == null) continue;
                if (candidate.name == "RedSoul") return candidate;
                if (fallback == null) fallback = candidate;
            }
            return fallback;
        }
        static Transform FindOrMake(Transform parent, string name, Vector3 local)
        {
            Transform existing = parent.Find(name); if (existing != null) return existing;
            var go = new GameObject(name); Undo.RegisterCreatedObjectUndo(go, "Create arena reward marker");
            go.transform.SetParent(parent, false); go.transform.localPosition = local; return go.transform;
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
        static Sprite ImportHealthFrame(string kit)
        {
            string folder = kit + "/GeneratedInterface";
            string path = kit + "/Art/Sprites/Boss_Health_Frame.png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) { Debug.LogWarning("Arena V2: Boss_Health_Frame.png is missing. Copy the new Art folder too."); return null; }
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.isReadable = true; importer.alphaIsTransparency = true; importer.mipmapEnabled = false;
            importer.maxTextureSize = 4096; importer.textureCompression = TextureImporterCompression.Uncompressed; importer.SaveAndReimport();
            Directory.CreateDirectory(folder); AssetDatabase.Refresh();
            string assetPath = folder + "/BossHealthFrame.asset";
            Sprite existing = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath); if (existing != null) return existing;
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            Color32[] pixels = tex.GetPixels32(); int minX = tex.width, minY = tex.height, maxX = -1, maxY = -1;
            for (int y = 0; y < tex.height; y++) for (int x = 0; x < tex.width; x++) if (pixels[y * tex.width + x].a >= 128)
            { minX = Mathf.Min(minX, x); minY = Mathf.Min(minY, y); maxX = Mathf.Max(maxX, x); maxY = Mathf.Max(maxY, y); }
            Rect rect = maxX >= minX ? new Rect(minX, minY, maxX - minX + 1, maxY - minY + 1) : new Rect(0, 0, tex.width, tex.height);
            Sprite result = Sprite.Create(tex, rect, new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect);
            AssetDatabase.CreateAsset(result, assetPath); return result;
        }
    }
}
#endif
