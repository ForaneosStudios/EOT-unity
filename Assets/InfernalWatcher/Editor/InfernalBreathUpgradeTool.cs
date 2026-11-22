#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed class InfernalBreathUpgradeTool : EditorWindow
{
    private const string Root = "Assets/InfernalWatcher";
    [SerializeField] private InfernalGazeZone2D corridor;
    [SerializeField] private bool originalAppearance = true;
    [SerializeField] private Texture2D originalHeadImage;
    private float warning = 3.5f, searching = 6.5f, response = 4.5f;
    [MenuItem("Tools/Infernal Watcher/Upgrade Head And Breath Challenge")]
    private static void Open()
    {
        var w = GetWindow<InfernalBreathUpgradeTool>("Watcher Upgrade");
        if (Selection.activeGameObject != null) w.corridor = Selection.activeGameObject.GetComponentInParent<InfernalGazeZone2D>();
        w.minSize = new Vector2(440f, 320f);
    }
    private void OnEnable()
    {
        if (originalHeadImage == null) originalHeadImage = FindAsset("Watcher_Original_Bust.png", "Texture2D") as Texture2D;
    }
    private void OnGUI()
    {
        EditorGUILayout.LabelField("Original head + breath challenge", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Updates the selected existing corridor in place. Doors, floor, cover, checkpoint and events remain assigned. Exit Play Mode first.", MessageType.Info);
        corridor = (InfernalGazeZone2D)EditorGUILayout.ObjectField("Watcher Corridor", corridor, typeof(InfernalGazeZone2D), true);
        originalAppearance = EditorGUILayout.Toggle("Use Original Head", originalAppearance);
        if (originalAppearance)
        {
            originalHeadImage = (Texture2D)EditorGUILayout.ObjectField("Original Head Image", originalHeadImage, typeof(Texture2D), false);
            if (originalHeadImage == null)
                EditorGUILayout.HelpBox("Drag Watcher_Original_Bust.png from Project into Original Head Image. The upgrade needs this image to change the appearance.", MessageType.Warning);
        }
        warning = EditorGUILayout.FloatField("Eye Warning Seconds", warning);
        searching = EditorGUILayout.FloatField("Eye Open Seconds", searching);
        response = EditorGUILayout.FloatField("Pattern Time Seconds", response);
        EditorGUILayout.HelpBox("4 random A/W/S/D keys. Wrong key: restart the SAME pattern, without resetting the clock. Success: remain hidden until the eye closes. Timeout: existing crush/death sequence.", MessageType.None);
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || corridor == null))
            if (GUILayout.Button("APPLY UPGRADE", GUILayout.Height(42f))) Apply();
    }
    private void Apply()
    {
        if (corridor == null || !corridor.gameObject.scene.IsValid() || !corridor.gameObject.scene.isLoaded || EditorUtility.IsPersistent(corridor)) return;
        if (corridor.player == null || corridor.playerHealth == null || corridor.giant == null || corridor.eyeAnchor == null)
        { EditorUtility.DisplayDialog("Watcher Upgrade", "Assign Player, Player Health, Giant and Eye Anchor on the existing corridor first.", "OK"); return; }
        TMP_FontAsset font = corridor.ui != null ? corridor.ui.font : null;
        if (font == null) font = TMP_Settings.defaultFontAsset;
        if (font == null)
        { EditorUtility.DisplayDialog("Watcher Upgrade", "Assign your existing TMP font on the corridor UI first.", "OK"); return; }
        Sprite sprite = null;
        if (originalAppearance)
        {
            if (originalHeadImage == null) originalHeadImage = FindAsset("Watcher_Original_Bust.png", "Texture2D") as Texture2D;
            if (originalHeadImage == null)
            {
                EditorUtility.DisplayDialog("Watcher Upgrade", "Original head image was not found. Drag Watcher_Original_Bust.png into Original Head Image in this window. No scene changes were applied.", "OK");
                return;
            }
            string path = AssetDatabase.GetAssetPath(originalHeadImage);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) { EditorUtility.DisplayDialog("Watcher Upgrade", "The assigned image is not an editable texture asset. Assign the PNG from Project.", "OK"); return; }
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f; importer.alphaIsTransparency = true; importer.mipmapEnabled = false;
            var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect; settings.spriteAlignment = (int)SpriteAlignment.Center;
            importer.SetTextureSettings(settings); importer.SaveAndReimport();
            sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null)
            {
                EditorUtility.DisplayDialog("Watcher Upgrade", "The selected texture did not import as a Sprite. Check Console and its Texture Import Settings. No scene changes were applied.", "OK");
                return;
            }
        }
        // Restore point of the last saved scene plus the source baseline shipped
        // in the ZIP. Unsaved scene changes remain covered by Unity Undo.
        if (!string.IsNullOrEmpty(corridor.gameObject.scene.path))
        {
            string backup = "Temp/restore/WatcherBreath/" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            Directory.CreateDirectory(backup);
            File.Copy(corridor.gameObject.scene.path, Path.Combine(backup, Path.GetFileName(corridor.gameObject.scene.path)), true);
        }
        Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Upgrade Watcher Head And Breath Challenge");
        var breath = corridor.GetComponent<InfernalBreathChallenge2D>();
        if (breath == null) breath = Undo.AddComponent<InfernalBreathChallenge2D>(corridor.gameObject);
        Undo.RecordObject(breath, "Configure breath challenge"); Undo.RecordObject(corridor, "Configure gaze rhythm");
        breath.enabled = true; breath.zone = corridor; breath.font = font; breath.patternLength = 4;
        breath.responseSeconds = Mathf.Max(1f, response); breath.readySeconds = .3f;
        breath.suspenseLoop = LoadClip("Watcher_Suspense.wav"); breath.keySound = LoadClip("Watcher_Key.wav");
        breath.mistakeSound = LoadClip("Watcher_Mistake.wav"); breath.successSound = LoadClip("Watcher_Success.wav");
        corridor.breathChallenge = breath; corridor.warningSeconds = Mathf.Max(.2f, warning);
        corridor.searchSeconds = Mathf.Max(searching, breath.responseSeconds + breath.readySeconds + .8f);
        var controls = new List<MonoBehaviour>();
        if (corridor.controlsToDisable != null) controls.AddRange(corridor.controlsToDisable);
        foreach (var control in corridor.player.GetComponentsInChildren<MonoBehaviour>(true))
            if ((control is PlayerMovement || control is PlayerAttack || control is PlayerDash || control is PlayerParalysisCast) && !controls.Contains(control)) controls.Add(control);
        corridor.controlsToDisable = controls.ToArray();
        if (originalAppearance) ApplyHead(sprite);
        EditorUtility.SetDirty(breath); EditorUtility.SetDirty(corridor);
        PrefabUtility.RecordPrefabInstancePropertyModifications(breath);
        PrefabUtility.RecordPrefabInstancePropertyModifications(corridor);
        EditorSceneManager.MarkSceneDirty(corridor.gameObject.scene);
        Undo.CollapseUndoOperations(group);
        Selection.activeGameObject = corridor.gameObject;
        EditorUtility.DisplayDialog("Watcher Upgrade", "Upgrade applied in place. Save Ctrl+S, then test hidden / wrong key / timeout / exposed / death and respawn. Ctrl+Z restores scene settings. No corridor rebuild needed.", "OK");
    }
    private void ApplyHead(Sprite sprite)
    {
        foreach (var r in corridor.giant.GetComponentsInChildren<SpriteRenderer>(true))
            if (r.gameObject.name == "Cyclops_Full_Body" || r.gameObject.name == "Cyclops_Bust")
            { Undo.RecordObject(r.gameObject, "Hide old watcher visual"); r.gameObject.SetActive(false); }
        var child = corridor.giant.Find("OriginalHeadVisual");
        GameObject g;
        if (child == null)
        { g = new GameObject("OriginalHeadVisual"); Undo.RegisterCreatedObjectUndo(g, "Create original head"); Undo.SetTransformParent(g.transform, corridor.giant, "Parent head"); }
        else g = child.gameObject;
        Undo.RecordObject(g, "Show original head"); g.SetActive(true);
        Undo.RecordObject(g.transform, "Position head");
        g.transform.localPosition = Vector3.zero; g.transform.localRotation = Quaternion.identity;
        g.transform.localScale = new Vector3(18f / sprite.bounds.size.x, 14.04f / sprite.bounds.size.y, 1f);
        var renderer = g.GetComponent<SpriteRenderer>();
        if (renderer == null) renderer = Undo.AddComponent<SpriteRenderer>(g);
        Undo.RecordObject(renderer, "Configure head sprite"); renderer.sprite = sprite; renderer.enabled = true;
        renderer.color = new Color(.68f, .58f, .62f);
        if (corridor.eyeGlow != null)
        { renderer.sortingLayerID = corridor.eyeGlow.sortingLayerID; renderer.sharedMaterial = corridor.eyeGlow.sharedMaterial; }
        renderer.sortingOrder = -100;
        Undo.RecordObject(corridor.eyeAnchor, "Align original eye"); corridor.eyeAnchor.localPosition = new Vector3(0f, 2.93f, 0f);
        Resize(corridor.eyeGlow, new Vector2(.72f, .30f));
        Resize(corridor.eyeLid, new Vector2(3f, .95f));
        Resize(corridor.chargeGlow, new Vector2(3.1f, .12f));
    }
    private static void Resize(SpriteRenderer r, Vector2 size)
    {
        if (r == null || r.sprite == null) return;
        Undo.RecordObject(r.transform, "Resize original eye overlay");
        r.transform.localPosition = Vector3.zero;
        r.transform.localScale = new Vector3(size.x / r.sprite.bounds.size.x, size.y / r.sprite.bounds.size.y, 1f);
    }
    private AudioClip LoadClip(string name) { return FindAsset(name, "AudioClip") as AudioClip; }
    private Object FindAsset(string fileName, string type)
    {
        // Prefer resources next to THIS tool, supporting Assets/Animations/...
        string script = AssetDatabase.GetAssetPath(MonoScript.FromScriptableObject(this));
        string parent = Path.GetDirectoryName(Path.GetDirectoryName(script));
        string folder = type == "AudioClip" ? "Audio" : "Art";
        string near = (parent + "/" + folder + "/" + fileName).Replace('\\', '/');
        Object asset = AssetDatabase.LoadAssetAtPath<Object>(near);
        if (asset != null) return asset;
        asset = AssetDatabase.LoadAssetAtPath<Object>(Root + "/" + folder + "/" + fileName);
        if (asset != null) return asset;
        string[] guids = AssetDatabase.FindAssets(Path.GetFileNameWithoutExtension(fileName) + " t:" + type, new[] { "Assets" });
        Object match = null;
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!string.Equals(Path.GetFileName(path), fileName, System.StringComparison.OrdinalIgnoreCase)) continue;
            if (match != null) return null; // Ambiguous: use the explicit image field.
            match = AssetDatabase.LoadAssetAtPath<Object>(path);
        }
        return match;
    }
}
#endif
