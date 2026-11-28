using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class RedPrisonBackdropTool : EditorWindow
{
    [Serializable] private sealed class Target { public string relativePath = "", spriteGuid = "", sourceRendererId = ""; }
    [Serializable] private sealed class Manifest { public string sourceSceneGuid = "", sourceScene = ""; public Target[] targets = new Target[0]; }
    private const string Folder = "Assets/Animations/RedPrisonBackdrop";
    private Transform backgroundGroup;
    private Manifest manifest;
    private Vector2 min = new Vector2(-34f, 8f), max = new Vector2(474.5f, 74f);
    private float tileWidth = 28f, overlap = 2.2f, darkFromX = 260f, brightness = 1f;
    private bool queued;
    private string status = "Load Chapter01 and assign Level/Backgrounds.";

    [MenuItem("Tools/World Upgrades/Repair Red Prison Backgrounds")]
    public static void Open() { GetWindow<RedPrisonBackdropTool>("Red Prison Backgrounds"); }
    private void OnEnable()
    {
        var file = AssetDatabase.LoadAssetAtPath<TextAsset>(Folder + "/Editor/Chapter01BackdropTargets.json");
        if (file != null) manifest = JsonUtility.FromJson<Manifest>(file.text);
        var selected = Selection.activeTransform;
        if (selected != null && selected.name == "Backgrounds") backgroundGroup = selected;
        if (backgroundGroup == null)
        {
            Scene scene = SceneManager.GetActiveScene();
            if (scene.IsValid() && scene.isLoaded) foreach (var root in scene.GetRootGameObjects())
                if (root.name == "Level") { backgroundGroup = root.transform.Find("Backgrounds"); break; }
        }
        Review(true);
    }
    private void OnGUI()
    {
        using (new EditorGUI.DisabledScope(queued))
        {
            EditorGUILayout.HelpBox("Visual repair for the supplied Chapter01. Replaces only the 31 identified red-prison background renderers with new modular walls. Original objects, colliders, platforms, traps, enemies, dialogue and cameras remain. Save the scene first.", MessageType.Info);
            EditorGUI.BeginChangeCheck();
            backgroundGroup = (Transform)EditorGUILayout.ObjectField("Background Group", backgroundGroup, typeof(Transform), true);
            if (EditorGUI.EndChangeCheck()) Review(true);
            EditorGUILayout.LabelField(status, EditorStyles.wordWrappedLabel);
            if (GUILayout.Button("ANALYZE / FIT BACKGROUND AREA")) Review(true);
            min = EditorGUILayout.Vector2Field("Area Min (World)", min);
            max = EditorGUILayout.Vector2Field("Area Max (World)", max);
            tileWidth = EditorGUILayout.Slider("Module Width", tileWidth, 22f, 34f);
            overlap = EditorGUILayout.Slider("Overlap", overlap, 1.5f, 3f);
            darkFromX = EditorGUILayout.FloatField("Dark Section Starts At X", darkFromX);
            brightness = EditorGUILayout.Slider("Background Brightness", brightness, .65f, 1.2f);
            if (GUILayout.Button("APPLY VISUAL BACKGROUND REPAIR", GUILayout.Height(42))) Queue(Apply);
            if (GUILayout.Button("REPAIR ALL DOOR VISUALS v2", GUILayout.Height(38))) Queue(() => RedPrisonDoorVisuals.RepairExisting(Existing()));
            if (GUILayout.Button("RESTORE ORIGINAL BACKGROUNDS", GUILayout.Height(32))) Queue(Restore);
        }
    }
    private void Queue(Action action)
    {
        if (queued) return;
        queued = true;
        EditorApplication.delayCall += () =>
        {
            if (this == null) return;
            try { action(); }
            catch (Exception error) { Debug.LogException(error); Message("Could not finish. Check Console. Scene backups: RedPrisonBackdropBackups."); }
            finally { queued = false; if (this != null) Repaint(); }
        };
    }
    private List<SpriteRenderer> Resolve(out List<string> missing)
    {
        missing = new List<string>(); var matches = new List<SpriteRenderer>();
        if (backgroundGroup == null || manifest == null || manifest.targets == null) return matches;
        foreach (var target in manifest.targets)
        {
            Transform child = backgroundGroup.Find(target.relativePath);
            var drawing = child != null ? child.GetComponent<SpriteRenderer>() : null;
            string guid = drawing != null && drawing.sprite != null
                ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(drawing.sprite)) : "";
            if (drawing == null || guid != target.spriteGuid) { missing.Add(target.relativePath); continue; }
            matches.Add(drawing);
        }
        return matches;
    }
    private void Review(bool fit)
    {
        List<string> missing; var targets = Resolve(out missing);
        if (manifest == null) { status = "Chapter01BackdropTargets.json is missing. Copy the full Assets folder."; return; }
        if (backgroundGroup == null) { status = "Assign Level/Backgrounds from your Chapter01 scene."; return; }
        status = targets.Count + " / " + manifest.targets.Length + " source backgrounds found. Missing or changed: " + missing.Count + ".";
        if (missing.Count > 0) status += " First: " + missing[0];
        if (!fit || targets.Count == 0) return;
        Bounds area = targets[0].bounds;
        foreach (var target in targets) area.Encapsulate(target.bounds);
        min = new Vector2(Mathf.Floor(area.min.x - .15f), Mathf.Floor(area.min.y - 3f));
        max = new Vector2(Mathf.Ceil(area.max.x + .15f), Mathf.Ceil(area.max.y + 3f));
        // Bridge the visible gap up to the existing machinery gallery, without
        // changing that gallery or extending into Watcher/boss/Coliseum scenes.
        var gallery = backgroundGroup.Find("Background_17_Entrance");
        var galleryDrawing = gallery != null ? gallery.GetComponent<SpriteRenderer>() : null;
        if (galleryDrawing != null && galleryDrawing.bounds.min.x > max.x && galleryDrawing.bounds.min.x - max.x < 40f)
            max.x = galleryDrawing.bounds.min.x + .03f;
    }
    private bool Validate()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Message("Exit Play Mode first."); return false; }
        if (backgroundGroup == null || !backgroundGroup.gameObject.scene.IsValid() || !backgroundGroup.gameObject.scene.isLoaded)
        { Message("Assign Level/Backgrounds from the open scene."); return false; }
        var scene = backgroundGroup.gameObject.scene;
        if (scene.isDirty || string.IsNullOrEmpty(scene.path)) { Message("Save the scene with Ctrl+S first."); return false; }
        if (backgroundGroup.lossyScale.x <= 0f || backgroundGroup.lossyScale.y <= 0f)
        { Message("Background Group must have a positive, nonzero scale."); return false; }
        if (backgroundGroup.rotation != Quaternion.identity)
        { Message("This repair expects the unrotated 2D background group from the supplied scene."); return false; }
        return true;
    }
    private static string Backup(Scene scene)
    {
        string path = Path.Combine("RedPrisonBackdropBackups", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"), scene.path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)); File.Copy(scene.path, path, true);
        if (File.Exists(scene.path + ".meta")) File.Copy(scene.path + ".meta", path + ".meta", true);
        return path;
    }
    private RedPrisonBackdropState Existing()
    {
        if (backgroundGroup == null) return null;
        foreach (var state in backgroundGroup.GetComponentsInChildren<RedPrisonBackdropState>(true))
            if (state.backgroundGroup == backgroundGroup) return state;
        return null;
    }
    private void Apply()
    {
        if (!Validate()) return;
        List<string> missing; var originals = Resolve(out missing);
        if (originals.Count == 0 || missing.Count > 0)
        { Message("Source backgrounds do not match the supplied scene. " + status + " No repair applied. Use ANALYZE to inspect the mismatch."); return; }
        if (max.x <= min.x || max.y <= min.y) { Message("Area Max must be above/right of Area Min."); return; }
        Shader shader = Shader.Find("Echoes/RedPrisonBackdrop");
        if (shader == null || !shader.isSupported) { Message("Backdrop shader is not ready/supported. Check Console and wait for shader import. No repair applied."); return; }
        Sprite[] art = { ImportSprite("PrisonWall_Embers.png"), ImportSprite("PrisonWall_Recesses.png"), ImportSprite("PrisonWall_Dark.png") };
        foreach (var sprite in art) if (sprite == null) { Message("Missing new wall artwork. Copy the complete ZIP Assets folder."); return; }
        var audit = new SceneAudit(backgroundGroup.gameObject.scene);
        string backup = Backup(backgroundGroup.gameObject.scene);
        Undo.IncrementCurrentGroup(); int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Repair Red Prison Backdrops");
        try
        {
        var previous = Existing(); var states = new Dictionary<SpriteRenderer, bool>();
        if (previous != null && previous.originalRenderers != null && previous.originalEnabled != null)
            for (int index = 0; index < Mathf.Min(previous.originalRenderers.Length, previous.originalEnabled.Length); index++)
                if (previous.originalRenderers[index] != null) states[previous.originalRenderers[index]] = previous.originalEnabled[index];
        if (previous != null) Undo.DestroyObjectImmediate(previous.gameObject);
        var root = new GameObject("RedPrison_Background_Repair");
        Undo.RegisterCreatedObjectUndo(root, "Create Repaired Backdrop");
        root.transform.SetParent(backgroundGroup, false);
        var state = Undo.AddComponent<RedPrisonBackdropState>(root);
        state.backgroundGroup = backgroundGroup; state.sourceSceneGuid = manifest.sourceSceneGuid;
        state.clipArea = new Vector4(min.x, min.y, max.x, max.y);
        state.originalRenderers = originals.ToArray(); state.originalEnabled = new bool[originals.Count];
        for (int index = 0; index < originals.Count; index++)
        {
            var original = originals[index];
            state.originalEnabled[index] = states.ContainsKey(original) ? states[original] : original.enabled;
            Undo.RecordObject(original, "Hide Original Background Renderer");
            original.enabled = false;
            EditorUtility.SetDirty(original); PrefabUtility.RecordPrefabInstancePropertyModifications(original);
        }
        string materialPath = GeneratedFolder() + "/Backdrop_" + Guid.NewGuid().ToString("N") + ".mat";
        var material = new Material(shader) { name = "Red Prison Backdrop" };
        material.SetVector("_ClipArea", state.clipArea);
        material.SetVector("_Feather", new Vector4(overlap / tileWidth, overlap / (tileWidth * 2f / 3f), 0f, 0f));
        AssetDatabase.CreateAsset(material, materialPath);
        int layer = originals[0].sortingLayerID;
        AddFill(root.transform, layer);
        float moduleHeight = tileWidth * art[0].bounds.size.y / art[0].bounds.size.x;
        float stepX = tileWidth - overlap, stepY = moduleHeight - overlap;
        int columns = Mathf.CeilToInt((max.x - min.x + overlap * 2f) / stepX);
        int rows = Mathf.CeilToInt((max.y - min.y + overlap * 2f) / stepY);
        for (int row = 0; row < rows; row++) for (int column = 0; column < columns; column++)
        {
            float x = min.x - overlap + column * stepX;
            float y = min.y - overlap + row * stepY;
            bool dark = x + tileWidth * .5f >= darkFromX || y + moduleHeight * .5f > 40f;
            Sprite sprite = dark ? art[2] : art[(column + row) % 3 == 1 ? 1 : 0];
            var tile = new GameObject("Wall_" + row.ToString("00") + "_" + column.ToString("00"));
            tile.transform.SetParent(root.transform, false);
            var drawing = tile.AddComponent<SpriteRenderer>(); drawing.sprite = sprite;
            drawing.sortingLayerID = layer; drawing.sortingOrder = -100; drawing.sharedMaterial = material;
            drawing.color = new Color(brightness, brightness, brightness, 1f);
            float scale = tileWidth / sprite.bounds.size.x;
            Vector3 parentScale = root.transform.lossyScale;
            tile.transform.localScale = new Vector3(scale / parentScale.x, scale / parentScale.y, 1f);
            tile.transform.position = new Vector3(x + tileWidth * .5f, y + moduleHeight * .5f, 0f);
        }
        int preservedDoors = RedPrisonDoorVisuals.Rebuild(state);
        EditorUtility.SetDirty(state); AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(root.scene); Undo.CollapseUndoOperations(undoGroup);
        string auditResult = audit.Check();
        Selection.activeGameObject = root;
        Message("Replaced " + originals.Count + " background renderers with " + columns * rows + " uniformly scaled wall modules. " + auditResult
            + " Door visual regions preserved: " + preservedDoors + ". Save Ctrl+S and inspect in Game view. Restore button returns original renderer visibility. Scene backup: " + backup);
        Review(false);
        }
        catch
        {
            Undo.RevertAllDownToGroup(undoGroup);
            throw;
        }
    }
    private void Restore()
    {
        if (!Validate()) return;
        var state = Existing();
        if (state == null) { Message("No repair group found. Original backgrounds have not been changed by this Tool."); return; }
        string backup = Backup(backgroundGroup.gameObject.scene);
        if (state.originalRenderers != null && state.originalEnabled != null)
            for (int index = 0; index < Mathf.Min(state.originalRenderers.Length, state.originalEnabled.Length); index++)
            {
                var original = state.originalRenderers[index]; if (original == null) continue;
                Undo.RecordObject(original, "Restore Original Background"); original.enabled = state.originalEnabled[index];
                EditorUtility.SetDirty(original); PrefabUtility.RecordPrefabInstancePropertyModifications(original);
            }
        Undo.DestroyObjectImmediate(state.gameObject);
        EditorSceneManager.MarkSceneDirty(backgroundGroup.gameObject.scene);
        Message("Original background visibility restored. Save Ctrl+S. Backup: " + backup);
    }
    private static string GeneratedFolder()
    {
        string path = Folder + "/Generated";
        if (!AssetDatabase.IsValidFolder(path)) AssetDatabase.CreateFolder(Folder, "Generated");
        return path;
    }
    private static Sprite ImportSprite(string name)
    {
        string path = Folder + "/Art/" + name;
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return null;
        var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
        bool changed = importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single
            || settings.spriteMeshType != SpriteMeshType.FullRect || importer.mipmapEnabled;
        if (changed)
        {
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f; importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.ReadTextureSettings(settings); settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings); importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
    private void AddFill(Transform parent, int layer)
    {
        string path = GeneratedFolder() + "/BackdropFill.asset";
        Sprite sprite = null;
        foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path)) if (asset is Sprite found) { sprite = found; break; }
        if (sprite == null)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "Backdrop Fill Texture" };
            texture.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white }); texture.Apply();
            AssetDatabase.CreateAsset(texture, path);
            sprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), new Vector2(.5f, .5f), 2f);
            sprite.name = "Backdrop Fill"; AssetDatabase.AddObjectToAsset(sprite, texture);
        }
        var fill = new GameObject("Dark_Backdrop_Fill"); fill.transform.SetParent(parent, false);
        var drawing = fill.AddComponent<SpriteRenderer>(); drawing.sprite = sprite;
        drawing.sortingLayerID = layer; drawing.sortingOrder = -101; drawing.color = new Color(.035f, .018f, .025f, 1f);
        Vector3 scale = parent.lossyScale;
        fill.transform.localScale = new Vector3((max.x - min.x) / scale.x, (max.y - min.y) / scale.y, 1f);
        fill.transform.position = new Vector3((min.x + max.x) * .5f, (min.y + max.y) * .5f, 0f);
        var shader = Shader.Find("Sprites/Default");
        if (shader != null)
        {
            string matPath = GeneratedFolder() + "/BackdropFill.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, matPath); }
            drawing.sharedMaterial = mat;
        }
    }
    private sealed class SceneAudit
    {
        private readonly Dictionary<Collider2D, string> colliderData = new Dictionary<Collider2D, string>();
        private readonly Dictionary<Transform, Matrix4x4> positions = new Dictionary<Transform, Matrix4x4>();
        public SceneAudit(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var hit in root.GetComponentsInChildren<Collider2D>(true)) colliderData[hit] = EditorJsonUtility.ToJson(hit);
                foreach (var target in root.GetComponentsInChildren<Transform>(true))
                {
                    // Previously generated background modules may be replaced.
                    if (target.GetComponentInParent<RedPrisonBackdropState>() == null) positions[target] = target.localToWorldMatrix;
                }
            }
        }
        public string Check()
        {
            int changed = 0;
            foreach (var pair in colliderData) if (pair.Key == null || EditorJsonUtility.ToJson(pair.Key) != pair.Value) changed++;
            foreach (var pair in positions) if (pair.Key == null || pair.Key.localToWorldMatrix != pair.Value) changed++;
            return changed == 0 ? "Existing colliders and object transforms verified unchanged." : "WARNING: " + changed + " existing collider/transform differences detected; use Undo or restore the scene backup and inspect.";
        }
    }
    private static void Message(string text) { EditorUtility.DisplayDialog("Red Prison Background Repair", text, "OK"); }
}

