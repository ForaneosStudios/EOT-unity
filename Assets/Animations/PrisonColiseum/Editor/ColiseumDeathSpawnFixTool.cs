using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class ColiseumDeathSpawnFixTool : EditorWindow
{
    private float idleAlpha = .35f;
    private int sortingOrder = 50;
    private Color markColor = new Color(1f, .6f, .18f, 1f);
    private const string Folder = "Assets/Animations/PrisonColiseum/DeathSpawnFixGenerated";

    [MenuItem("Tools/Prison Coliseum/Fix Death and Spawn Marks")]
    public static void Open()
    {
        GetWindow<ColiseumDeathSpawnFixTool>("Coliseum Fix");
    }
    private void OnGUI()
    {
        EditorGUILayout.HelpBox("Exit Play Mode and save your open scenes. Applies to existing Coliseums in loaded scenes. Death cleanup now waits for respawn. Occupied spawn points search inward on the same platform, with a full new warning. No permanent floor marks. Does not rebuild the arena.", MessageType.Info);
        EditorGUILayout.LabelField("Spawn marks: only during a warning.");
        sortingOrder = EditorGUILayout.IntField("Mark Sorting Order", sortingOrder);
        markColor = EditorGUILayout.ColorField("Mark Color", markColor);
        if (GUILayout.Button("APPLY DEATH AND SPAWN FIX", GUILayout.Height(48))) Apply();
    }
    private void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { Message("Exit Play Mode first."); return; }
        var arenas = new List<PrisonColiseum2D>();
        for (int index = 0; index < SceneManager.sceneCount; index++)
        {
            Scene scene = SceneManager.GetSceneAt(index);
            if (!scene.isLoaded || EditorSceneManager.IsPreviewScene(scene)) continue;
            if (scene.isDirty || string.IsNullOrEmpty(scene.path))
            { Message("Save every open scene with Ctrl+S first, then apply again."); return; }
            foreach (var root in scene.GetRootGameObjects())
                arenas.AddRange(root.GetComponentsInChildren<PrisonColiseum2D>(true));
        }
        if (arenas.Count == 0)
        { Message("No PrisonColiseum2D was found. Open your gameplay scene first."); return; }
        string backupRoot = Path.Combine("ColiseumDeathSpawnBackups", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
        var saved = new HashSet<string>();
        int marks = 0, missingPoints = 0;
        try
        {
            // Back up before creating assets or changing any scene object.
            foreach (var arena in arenas)
            {
                string scenePath = arena.gameObject.scene.path;
                if (!saved.Add(scenePath)) continue;
                string destination = Path.Combine(backupRoot, scenePath);
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                File.Copy(scenePath, destination, true);
                if (File.Exists(scenePath + ".meta")) File.Copy(scenePath + ".meta", destination + ".meta", true);
            }
            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder("Assets/Animations/PrisonColiseum", "DeathSpawnFixGenerated");
            Material fallback = GetFallbackMaterial();
            Sprite fallbackMark = null;
            foreach (var arena in arenas)
            {
                Undo.RecordObject(arena, "Fix Coliseum Spawn Marks");
                arena.showIdleSpawnMarks = false;
                arena.spawnBodyMargin = .3f;
                arena.spawnInwardSearchDistance = 5f;
                arena.idleSpawnMarkAlpha = idleAlpha;
                arena.spawnMarkSortingOrder = sortingOrder;
                arena.spawnMarkColor = markColor;
                if (arena.lanes != null) foreach (var lane in arena.lanes)
                {
                    if (lane == null) continue;
                    if (lane.left == null) missingPoints++;
                    if (lane.right == null) missingPoints++;
                    lane.leftWarning = ConfigureMark(arena, lane.left, lane.leftWarning, fallback, ref fallbackMark, ref marks);
                    lane.rightWarning = ConfigureMark(arena, lane.right, lane.rightWarning, fallback, ref fallbackMark, ref marks);
                }
                PrefabUtility.RecordPrefabInstancePropertyModifications(arena);
                EditorUtility.SetDirty(arena);
                EditorSceneManager.MarkSceneDirty(arena.gameObject.scene);
            }
            AssetDatabase.SaveAssets();
            Message("Configured " + arenas.Count + " Coliseum(s) and " + marks + " mark(s). Missing spawn points: " + missingPoints
                + ". Save with Ctrl+S and test death, respawn and standing on a warning. Backups: " + backupRoot);
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            Message("Could not finish. Check Console. Scene backups: " + backupRoot);
        }
    }
    private SpriteRenderer ConfigureMark(PrisonColiseum2D arena, Transform point, SpriteRenderer mark,
        Material fallback, ref Sprite fallbackMark, ref int count)
    {
        if (point == null) return mark;
        if (mark == null)
        {
            var marker = new GameObject("SpawnWarning");
            Undo.RegisterCreatedObjectUndo(marker, "Create Coliseum Spawn Mark");
            marker.transform.SetParent(point, false);
            marker.transform.localPosition = new Vector3(0f, .08f, 0f);
            marker.transform.localScale = new Vector3(1.4f, .14f, 1f);
            mark = Undo.AddComponent<SpriteRenderer>(marker);
        }
        Undo.RecordObject(mark, "Configure Coliseum Spawn Mark");
        if (mark.sprite == null)
        {
            if (fallbackMark == null) fallbackMark = GetFallbackSprite();
            mark.sprite = fallbackMark;
        }
        mark.sortingOrder = sortingOrder;
        if (arena.visibility != null) mark.sortingLayerID = arena.visibility.sortingLayerID;
        Material unlit = arena.visibility != null ? arena.visibility.unlitMaterial : null;
        if (unlit != null || fallback != null) mark.sharedMaterial = unlit != null ? unlit : fallback;
        Color color = markColor; color.a = idleAlpha; mark.color = color;
        // Runtime displays marks during combat; keep editor preview unambiguous.
        mark.enabled = false;
        PrefabUtility.RecordPrefabInstancePropertyModifications(mark);
        EditorUtility.SetDirty(mark);
        count++;
        return mark;
    }
    private static Material GetFallbackMaterial()
    {
        string path = Folder + "/SpawnMarksUnlit.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        var shader = Shader.Find("Sprites/Default");
        if (shader == null) return null;
        material = new Material(shader) { name = "Spawn Marks Unlit", enableInstancing = false };
        AssetDatabase.CreateAsset(material, path);
        return material;
    }
    private static Sprite GetFallbackSprite()
    {
        string path = Folder + "/SpawnMark.asset";
        foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
            if (asset is Sprite existing) return existing;
        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "Spawn Mark Texture" };
        texture.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white }); texture.Apply();
        AssetDatabase.CreateAsset(texture, path);
        var sprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), new Vector2(.5f, .5f), 2f);
        sprite.name = "Spawn Mark";
        AssetDatabase.AddObjectToAsset(sprite, texture);
        return sprite;
    }
    private static void Message(string message) { EditorUtility.DisplayDialog("Coliseum Death and Spawn Fix", message, "OK"); }
}
