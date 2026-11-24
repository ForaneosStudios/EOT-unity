using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed class WorldPolishTool : EditorWindow
{
    float saveVolume = .6f, arrowHeight = 1.5f, launcherWidth = 1.8f, spacing = 2.4f;
    bool includePrefabs = true;
    AudioClip saveClip;
    Material unlit;
    string backupRoot;
    readonly HashSet<string> backups = new HashSet<string>();
    int altars, traps, platforms;
    const string Folder = "Assets/Animations/CombatPolish";
    [MenuItem("Tools/Combat Polish/Altars and Traps")]
    public static void Open() => GetWindow<WorldPolishTool>("Altars and Traps");
    void OnEnable() { saveClip = AssetDatabase.LoadAssetAtPath<AudioClip>(Folder + "/Resources/CombatPolish/AltarSave.wav"); }
    void OnGUI()
    {
        EditorGUILayout.HelpBox("Save open scenes and exit Play Mode. Adds successful-save audio, improves downward arrow visibility, and configures 3 ceiling launchers on Coliseum platforms. Keeps your absorption timing and combat settings. Creates backups.", MessageType.Info);
        saveClip = (AudioClip)EditorGUILayout.ObjectField("Altar Save Sound", saveClip, typeof(AudioClip), false);
        saveVolume = EditorGUILayout.Slider("Save Volume", saveVolume, 0f, 1f);
        arrowHeight = EditorGUILayout.Slider("Arrow Visual Height", arrowHeight, .8f, 2.5f);
        launcherWidth = EditorGUILayout.Slider("Arrow Launcher Width", launcherWidth, 1f, 3f);
        spacing = EditorGUILayout.Slider("Ceiling Launcher Spacing", spacing, 1.6f, 4f);
        includePrefabs = EditorGUILayout.Toggle("Include Project Prefabs", includePrefabs);
        if (GUILayout.Button("APPLY ALTAR AND TRAP UPGRADES", GUILayout.Height(48))) Apply();
    }
    void Backup(string path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path) || !backups.Add(path)) return;
        string target = Path.Combine(backupRoot, path); Directory.CreateDirectory(Path.GetDirectoryName(target));
        File.Copy(path, target, true);
        if (File.Exists(path + ".meta")) File.Copy(path + ".meta", target + ".meta", true);
    }
    void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Message("Exit Play Mode first."); return; }
        for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
            if (!scene.isLoaded || EditorSceneManager.IsPreviewScene(scene)) continue;
            if (scene.isDirty || string.IsNullOrEmpty(scene.path)) { Message("Save every open scene with Ctrl+S first."); return; }
        }
        var shader = Shader.Find("Sprites/Default");
        if (shader == null) { Message("Sprites/Default shader was not found. No upgrades applied."); return; }
        backupRoot = Path.Combine("WorldPolishBackups", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
        backups.Clear(); altars = traps = platforms = 0;
        try
        {
            if (!AssetDatabase.IsValidFolder(Folder + "/Generated")) AssetDatabase.CreateFolder(Folder, "Generated");
            unlit = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Generated/TrapUnlit.mat");
            if (unlit == null)
            {
                unlit = new Material(shader) { name = "Trap Unlit", enableInstancing = false };
                AssetDatabase.CreateAsset(unlit, Folder + "/Generated/TrapUnlit.mat");
            }
            if (includePrefabs)
            {
                string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" });
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (asset == null || PrefabUtility.GetPrefabAssetType(asset) == PrefabAssetType.Model || !Relevant(asset)) continue;
                    EditorUtility.DisplayProgressBar("Altars and Traps", path, (float)i / Mathf.Max(1, guids.Length));
                    Backup(path);
                    var contents = PrefabUtility.LoadPrefabContents(path);
                    try { Configure(contents, false); PrefabUtility.SaveAsPrefabAsset(contents, path); }
                    finally { PrefabUtility.UnloadPrefabContents(contents); }
                }
            }
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                if (!scene.isLoaded || EditorSceneManager.IsPreviewScene(scene)) continue;
                bool changed = false;
                foreach (var root in scene.GetRootGameObjects())
                    if (Relevant(root)) { Backup(scene.path); Configure(root, true); changed = true; }
                if (changed) EditorSceneManager.MarkSceneDirty(scene);
            }
            AssetDatabase.SaveAssets();
            Message("Configured: " + altars + " altar(s), " + traps + " arrow trap(s), " + platforms + " Coliseum platform(s), including scene/prefab instances. Save with Ctrl+S and test. Backups: " + backupRoot);
        }
        catch (Exception ex) { Message("Stopped: " + ex.Message + ". Some upgrades may already be applied. Backups: " + backupRoot); }
        finally { EditorUtility.ClearProgressBar(); }
    }
    static bool Relevant(GameObject root) => root.GetComponentInChildren<SaveAltar>(true) != null ||
        root.GetComponentInChildren<DemonArrowTrap2D>(true) != null || root.GetComponentInChildren<TemporaryEscapePlatform2D>(true) != null;
    static void Record(UnityEngine.Object obj, bool sceneEdit) { if (sceneEdit) Undo.RecordObject(obj, "Upgrade Altars and Traps"); }
    void Configure(GameObject root, bool sceneEdit)
    {
        foreach (var altar in root.GetComponentsInChildren<SaveAltar>(true))
        {
            Record(altar, sceneEdit); var data = new SerializedObject(altar);
            data.FindProperty("saveSound").objectReferenceValue = saveClip;
            data.FindProperty("saveSoundVolume").floatValue = saveVolume;
            data.ApplyModifiedProperties(); altars++;
        }
        foreach (var trap in root.GetComponentsInChildren<DemonArrowTrap2D>(true))
        {
            Record(trap, sceneEdit); var data = new SerializedObject(trap);
            data.FindProperty("arrowVisualHeight").floatValue = arrowHeight;
            data.FindProperty("arrowUnlitMaterial").objectReferenceValue = unlit;
            data.FindProperty("arrowTint").colorValue = new Color(1f, .85f, .66f, 1f);
            var renderer = data.FindProperty("launcherRenderer").objectReferenceValue as SpriteRenderer;
            if (renderer != null && renderer.sprite != null)
            {
                Record(renderer, sceneEdit); Record(renderer.transform, sceneEdit);
                float width = renderer.sprite.bounds.size.x * Mathf.Abs(renderer.transform.lossyScale.x);
                if (width > .001f) renderer.transform.localScale *= launcherWidth / width;
                renderer.sharedMaterial = unlit; renderer.sortingOrder = Mathf.Max(renderer.sortingOrder, 30);
                var spawn = data.FindProperty("spawnPoint").objectReferenceValue as Transform;
                if (spawn != null)
                {
                    Record(spawn, sceneEdit);
                    float bottomY = renderer.transform.TransformPoint(new Vector3(renderer.sprite.bounds.center.x, renderer.sprite.bounds.min.y, 0f)).y;
                    spawn.position = new Vector3(spawn.position.x, bottomY - .06f, spawn.position.z);
                }
            }
            var template = data.FindProperty("projectileTemplate").objectReferenceValue as DemonArrowProjectile2D;
            if (template != null)
            {
                var image = template.GetComponentInChildren<SpriteRenderer>(true);
                if (image != null && image.sprite != null)
                {
                    Record(image, sceneEdit); Record(image.transform, sceneEdit);
                    float height = image.sprite.bounds.size.y * Mathf.Abs(image.transform.lossyScale.y);
                    if (height > .001f) image.transform.localScale *= arrowHeight / height;
                    float topY = image.transform.TransformPoint(new Vector3(image.sprite.bounds.center.x, image.sprite.bounds.max.y, 0f)).y;
                    image.transform.position += Vector3.up * (template.transform.position.y - topY);
                    image.sharedMaterial = unlit; image.color = new Color(1f, .85f, .66f, 1f); image.sortingOrder = Mathf.Max(image.sortingOrder, 30);
                }
            }
            data.ApplyModifiedProperties(); traps++;
        }
        foreach (var platform in root.GetComponentsInChildren<TemporaryEscapePlatform2D>(true))
        {
            Record(platform, sceneEdit); var data = new SerializedObject(platform);
            data.FindProperty("launcherCount").intValue = 3;
            data.FindProperty("launcherSpacing").floatValue = spacing;
            data.FindProperty("launcherWidth").floatValue = 2.2f;
            data.ApplyModifiedProperties(); platforms++;
        }
    }
    static void Message(string text) => EditorUtility.DisplayDialog("Altars and Traps", text, "OK");
}
