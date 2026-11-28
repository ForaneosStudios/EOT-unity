using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class JailEntranceSoulFixTool : EditorWindow
{
    private const string Folder = "Assets/Animations/JailEntranceSoulFix";
    private PlayerSoulAbsorption absorption;
    private Transform exitPoint;
    private bool queued;
    [MenuItem("Tools/World Upgrades/Jail Entrance and Soul Fix")]
    [MenuItem("Tools/World Upgrades/Restore Red-Zone Doors")]
    public static void Open() { GetWindow<JailEntranceSoulFixTool>("Jail and Soul Fix v2"); }
    private void OnEnable()
    {
        foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (absorption == null) absorption = root.GetComponentInChildren<PlayerSoulAbsorption>(true);
            if (root.name == "SpawnAfterDoor") exitPoint = root.transform;
        }
    }
    private void OnGUI()
    {
        using (new EditorGUI.DisabledScope(queued))
        {
            EditorGUILayout.HelpBox("Exit Play Mode and save the scene. Adds a VISUAL jail exit at the existing arrival point. Fixes absorption state paths without changing duration, rewards, sound or the controller asset.", MessageType.Info);
            absorption = (PlayerSoulAbsorption)EditorGUILayout.ObjectField("Player Soul Absorption", absorption, typeof(PlayerSoulAbsorption), true);
            exitPoint = (Transform)EditorGUILayout.ObjectField("Jail Exit Point", exitPoint, typeof(Transform), true);
            EditorGUILayout.HelpBox("V2: the first button repairs ALL missing red-zone door visuals, including GalleryEntranceZone on the upper platform and SpawnAfterDoor. It does not change soul settings or travel connections.", MessageType.Info);
            if (GUILayout.Button("RESTORE ALL RED-ZONE DOORS", GUILayout.Height(45))) Queue(RestoreRedZoneDoors);
            EditorGUILayout.Space();
            if (GUILayout.Button("FIX SOUL REFERENCES + INITIAL EXIT", GUILayout.Height(32))) Queue(Apply);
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
            catch (Exception error) { Debug.LogException(error); Message("Could not finish. Check Console. Backups are in JailSoulFixBackups."); }
            finally { queued = false; if (this != null) Repaint(); }
        };
    }
    private void RestoreRedZoneDoors()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Message("Exit Play Mode first."); return; }
        Scene scene = exitPoint != null ? exitPoint.gameObject.scene : SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(scene.path) || scene.isDirty)
        { Message("Open Chapter01 and save with Ctrl+S first."); return; }
        Transform backgrounds = null;
        var passages = new List<DoorPassage>();
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root.name == "Level") backgrounds = root.transform.Find("Backgrounds");
            if (exitPoint == null && root.name == "SpawnAfterDoor") exitPoint = root.transform;
            passages.AddRange(root.GetComponentsInChildren<DoorPassage>(true));
        }
        if (exitPoint == null || exitPoint.gameObject.scene != scene)
        { Message("Assign SpawnAfterDoor from the same scene."); return; }
        var selected = new List<DoorPassage>();
        Vector4 area = new Vector4(-35f, 7f, 474.6f, 73f);
        foreach (var passage in passages)
        {
            if (passage == null) continue;
            var box = passage.GetComponent<Collider2D>();
            Vector3 center = box != null && box.enabled ? box.bounds.center : passage.transform.position;
            if (center.x >= area.x && center.x <= area.z && center.y >= area.y && center.y <= area.w) selected.Add(passage);
        }
        if (selected.Count == 0)
        { Message("No red-zone DoorPassage found. Expected GalleryEntranceZone on the upper platform. No changes applied."); return; }
        Sprite sprite = ImportDoor();
        if (sprite == null) { Message("Copy the full Assets folder: JailExit.png is missing."); return; }
        var originalPassages = new Dictionary<DoorPassage, string>();
        var originalColliders = new Dictionary<Collider2D, string>();
        var destinations = new Dictionary<Transform, Matrix4x4>();
        foreach (var passage in passages)
        {
            originalPassages[passage] = EditorJsonUtility.ToJson(passage);
            var target = new SerializedObject(passage).FindProperty("destination").objectReferenceValue as Transform;
            if (target != null) destinations[target] = target.localToWorldMatrix;
        }
        foreach (var root in scene.GetRootGameObjects())
            foreach (var hit in root.GetComponentsInChildren<Collider2D>(true)) originalColliders[hit] = EditorJsonUtility.ToJson(hit);
        string backup = Path.Combine("JailSoulFixBackups", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"), scene.path);
        Directory.CreateDirectory(Path.GetDirectoryName(backup)); File.Copy(scene.path, backup, true);
        if (File.Exists(scene.path + ".meta")) File.Copy(scene.path + ".meta", backup + ".meta", true);
        Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Restore Red Zone Door Visuals");
        try
        {
            Material material = GetDoorMaterial();
            int layer = 0;
            if (absorption != null)
            {
                var drawing = absorption.GetComponent<SpriteRenderer>();
                if (drawing != null) layer = drawing.sortingLayerID;
            }
            PlaceVisual(backgrounds, "JailExit_Visual", exitPoint.position, sprite, material, layer, scene);
            string names = "SpawnAfterDoor";
            foreach (var passage in selected)
            {
                var data = new SerializedObject(passage);
                var anchorProperty = data.FindProperty("hintAnchor");
                var anchor = anchorProperty != null ? anchorProperty.objectReferenceValue as Transform : null;
                var box = passage.GetComponent<Collider2D>();
                Vector3 center = box != null && box.enabled ? box.bounds.center : passage.transform.position;
                // Existing hint anchor identifies where the painted doorway was,
                // even when the interaction trigger has a large collider offset.
                Vector3 point = anchor != null ? anchor.position : center;
                point.z = passage.transform.position.z;
                PlaceVisual(passage.transform, "DoorTransition_Visual", point, sprite, material, layer, scene);
                names += ", " + passage.name;
            }
            foreach (var pair in originalPassages)
                if (pair.Key == null || EditorJsonUtility.ToJson(pair.Key) != pair.Value)
                    throw new InvalidOperationException("A DoorPassage setting changed unexpectedly; reverting.");
            foreach (var pair in originalColliders)
                if (pair.Key == null || EditorJsonUtility.ToJson(pair.Key) != pair.Value)
                    throw new InvalidOperationException("A collider changed unexpectedly; reverting.");
            foreach (var pair in destinations)
                if (pair.Key == null || pair.Key.localToWorldMatrix != pair.Value)
                    throw new InvalidOperationException("A destination moved unexpectedly; reverting.");
            AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene);
            Undo.CollapseUndoOperations(group);
            Message("Restored " + (selected.Count + 1) + " doorway visuals: " + names
                + ". Existing triggers, travel settings, destinations and colliders verified unchanged. Soul settings were not touched. Save Ctrl+S. Backups: " + backup);
        }
        catch { Undo.RevertAllDownToGroup(group); throw; }
    }
    private static void PlaceVisual(Transform parent, string name, Vector3 point, Sprite sprite, Material material, int layer, Scene scene)
    {
        Transform door = parent != null ? parent.Find(name) : null;
        if (door == null && parent == null)
            foreach (var root in scene.GetRootGameObjects()) if (root.name == name && root.GetComponent<SpriteRenderer>() != null) { door = root.transform; break; }
        if (door == null)
        {
            var created = new GameObject(name); Undo.RegisterCreatedObjectUndo(created, "Create Doorway Visual");
            if (parent != null) created.transform.SetParent(parent, false);
            else SceneManager.MoveGameObjectToScene(created, scene);
            door = created.transform;
        }
        Undo.RecordObject(door, "Place Doorway Visual");
        Vector3 inherited = parent != null ? parent.lossyScale : Vector3.one;
        if (inherited.x <= 0f || inherited.y <= 0f) throw new InvalidOperationException("Door parent must have positive scale.");
        float scale = 4.2f / sprite.bounds.size.y;
        door.rotation = Quaternion.identity;
        door.localScale = new Vector3(scale / inherited.x, scale / inherited.y, 1f);
        Physics2D.SyncTransforms();
        bool foundFloor = false;
        // Cast from the existing hint/interaction center DOWN. This avoids
        // choosing a higher landing above the doorway's actual platform.
        foreach (var hit in Physics2D.RaycastAll(point, Vector2.down, 22f))
        {
            if (hit.collider == null || hit.collider.isTrigger || hit.collider.GetComponentInParent<Health>() != null) continue;
            if (hit.collider.attachedRigidbody != null && hit.collider.attachedRigidbody.bodyType != RigidbodyType2D.Static) continue;
            point.y = hit.point.y; foundFloor = true; break;
        }
        if (!foundFloor) throw new InvalidOperationException("No supporting floor below doorway. No repair was kept; check the existing hint anchor.");
        var renderer = door.GetComponent<SpriteRenderer>();
        if (renderer == null) renderer = Undo.AddComponent<SpriteRenderer>(door.gameObject);
        Undo.RecordObject(renderer, "Doorway Artwork");
        renderer.sprite = sprite; renderer.sortingLayerID = layer; renderer.sortingOrder = -30;
        renderer.sharedMaterial = material; renderer.color = Color.white; renderer.enabled = true;
        door.position = point - Vector3.up * (sprite.bounds.min.y * scale);
        EditorUtility.SetDirty(renderer);
    }
    private void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Message("Exit Play Mode first."); return; }
        if (absorption == null || exitPoint == null) { Message("Assign Player Soul Absorption and SpawnAfterDoor."); return; }
        Scene scene = absorption.gameObject.scene;
        if (!scene.IsValid() || scene != exitPoint.gameObject.scene || string.IsNullOrEmpty(scene.path) || scene.isDirty)
        { Message("Use scene objects from the same saved scene. Press Ctrl+S first."); return; }
        var animator = absorption.GetComponent<Animator>();
        if (animator == null) { Message("PlayerSoulAbsorption requires the Animator on the same GameObject."); return; }
        RuntimeAnimatorController runtime = animator.runtimeAnimatorController;
        while (runtime is AnimatorOverrideController overrides) runtime = overrides.runtimeAnimatorController;
        var controller = runtime as AnimatorController;
        if (controller == null || controller.layers.Length == 0) { Message("Assign the Player Animator Controller first."); return; }
        var machine = controller.layers[0].stateMachine;
        var success = new List<string>(); var failure = new List<string>();
        Collect(machine, machine.name, success, failure);
        if (success.Count != 1 || failure.Count != 1)
        { Message("Expected one Player_AbsorbSoul and one Player_AbsorbSoul_Failed on layer 0. Found " + success.Count + " / " + failure.Count + ". No changes applied."); return; }
        var health = absorption.GetComponentInParent<Health>();
        if (health == null) { Message("Health was not found on this Player."); return; }
        Sprite doorSprite = ImportDoor();
        if (doorSprite == null) { Message("Copy the full ZIP Assets folder; JailExit.png is missing."); return; }
        string backup = Path.Combine("JailSoulFixBackups", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"), scene.path);
        Directory.CreateDirectory(Path.GetDirectoryName(backup)); File.Copy(scene.path, backup, true);
        if (File.Exists(scene.path + ".meta")) File.Copy(scene.path + ".meta", backup + ".meta", true);
        Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup();
        try
        {
            var data = new SerializedObject(absorption);
            float duration = data.FindProperty("absorptionDuration").floatValue;
            Undo.RecordObject(absorption, "Fix Absorption References");
            data.FindProperty("playerHealth").objectReferenceValue = health;
            data.FindProperty("absorbState").stringValue = success[0];
            data.FindProperty("failedAbsorbState").stringValue = failure[0];
            data.ApplyModifiedProperties();
            if (new SerializedObject(absorption).FindProperty("absorptionDuration").floatValue != duration)
                throw new InvalidOperationException("Absorption duration changed unexpectedly.");
            Transform parent = null;
            foreach (var root in scene.GetRootGameObjects()) if (root.name == "Level") parent = root.transform.Find("Backgrounds");
            Transform door = parent != null ? parent.Find("JailExit_Visual") : null;
            if (door == null)
            {
                var created = new GameObject("JailExit_Visual");
                Undo.RegisterCreatedObjectUndo(created, "Add Jail Exit Visual");
                if (parent != null) created.transform.SetParent(parent, false);
                else SceneManager.MoveGameObjectToScene(created, scene);
                door = created.transform;
            }
            Undo.RecordObject(door, "Place Jail Exit");
            door.rotation = Quaternion.identity;
            float scale = 4.2f / doorSprite.bounds.size.y;
            Vector3 inherited = door.parent != null ? door.parent.lossyScale : Vector3.one;
            door.localScale = new Vector3(scale / Mathf.Max(.001f, inherited.x), scale / Mathf.Max(.001f, inherited.y), 1f);
            var drawing = door.GetComponent<SpriteRenderer>();
            if (drawing == null) drawing = Undo.AddComponent<SpriteRenderer>(door.gameObject);
            Undo.RecordObject(drawing, "Configure Jail Exit Art");
            drawing.sprite = doorSprite;
            var playerDrawing = animator.GetComponent<SpriteRenderer>();
            drawing.sortingLayerID = playerDrawing != null ? playerDrawing.sortingLayerID : 0;
            drawing.sortingOrder = -30; drawing.sharedMaterial = GetDoorMaterial();
            Vector3 basePoint = exitPoint.position;
            Physics2D.SyncTransforms();
            foreach (var hit in Physics2D.RaycastAll(basePoint + Vector3.up * 6f, Vector2.down, 30f))
            {
                if (hit.collider == null || hit.collider.isTrigger || hit.collider.GetComponentInParent<Health>() != null) continue;
                if (hit.collider.attachedRigidbody != null && hit.collider.attachedRigidbody.bodyType != RigidbodyType2D.Static) continue;
                basePoint.y = hit.point.y; break;
            }
            door.position = basePoint + Vector3.up * (-doorSprite.bounds.min.y * scale);
            EditorUtility.SetDirty(absorption); EditorUtility.SetDirty(drawing);
            PrefabUtility.RecordPrefabInstancePropertyModifications(absorption);
            EditorSceneManager.MarkSceneDirty(scene); AssetDatabase.SaveAssets();
            Undo.CollapseUndoOperations(group);
            Message("Jail exit restored visually. State paths: " + success[0] + " / " + failure[0]
                + ". Duration preserved: " + duration + " seconds. Save Ctrl+S, then test the blue soul. Backups: " + backup);
        }
        catch { Undo.RevertAllDownToGroup(group); throw; }
    }
    private static void Collect(AnimatorStateMachine machine, string prefix, List<string> success, List<string> failure)
    {
        foreach (var state in machine.states)
        {
            if (state.state.name == "Player_AbsorbSoul") success.Add(prefix + "." + state.state.name);
            if (state.state.name == "Player_AbsorbSoul_Failed") failure.Add(prefix + "." + state.state.name);
        }
        foreach (var child in machine.stateMachines) Collect(child.stateMachine, prefix + "." + child.stateMachine.name, success, failure);
    }
    private static Sprite ImportDoor()
    {
        string path = Folder + "/Art/JailExit.png";
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return null;
        if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single)
        {
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f; importer.alphaIsTransparency = true; importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed; importer.SaveAndReimport();
        }
        string spritePath = Folder + "/Art/JailExit_Cropped.asset";
        var existing = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
        if (existing != null) return existing;
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (texture == null) return null;
        // Sprite rectangle trims the generated transparent border; image pixels stay unchanged.
        var sprite = Sprite.Create(texture, new Rect(95f, 120f, 834f, 1280f), new Vector2(.5f, 0f), 100f, 0, SpriteMeshType.FullRect);
        sprite.name = "Jail Exit"; AssetDatabase.CreateAsset(sprite, spritePath);
        return sprite;
    }
    private static Material GetDoorMaterial()
    {
        string dir = Folder + "/Generated";
        if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(Folder, "Generated");
        string path = dir + "/JailExitUnlit.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path); if (material != null) return material;
        var shader = Shader.Find("Sprites/Default"); if (shader == null) return null;
        material = new Material(shader); AssetDatabase.CreateAsset(material, path); return material;
    }
    private static void Message(string text) { EditorUtility.DisplayDialog("Jail Entrance and Soul Fix", text, "OK"); }
}
