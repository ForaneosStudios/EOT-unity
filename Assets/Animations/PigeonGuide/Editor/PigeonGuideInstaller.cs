using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed class PigeonGuideInstaller : EditorWindow
{
    Rigidbody2D player;
    Transform exitReference;
    float horizontalOffset = 3f;
    [SerializeField] LayerMask groundLayers;
    const string Folder = "Assets/Animations/PigeonGuide";

    [MenuItem("Tools/Pigeon Guide/Create Welcome NPC")]
    public static void Open() => GetWindow<PigeonGuideInstaller>("Pigeon Guide");

    void OnEnable()
    {
        var movement = FindFirstObjectByType<PlayerMovement>();
        if (movement != null)
        {
            player = movement.GetComponent<Rigidbody2D>();
            var data = new SerializedObject(movement);
            var mask = data.FindProperty("groundLayer");
            if (mask != null) groundLayers = mask.intValue;
        }
        if (Selection.activeTransform != null && (player == null || Selection.activeTransform != player.transform))
            exitReference = Selection.activeTransform;
    }

    void OnGUI()
    {
        EditorGUILayout.LabelField("Palomino · Welcome and tutorial", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Open your gameplay scene outside Play Mode. Assign the Player and the spawn point OUTSIDE the entrance door. Positive X offset places the pigeon to the right; negative places it to the left. Existing rooms and doors stay in place.", MessageType.Info);
        player = (Rigidbody2D)EditorGUILayout.ObjectField("Player", player, typeof(Rigidbody2D), true);
        exitReference = (Transform)EditorGUILayout.ObjectField("Door Exit / Spawn Point", exitReference, typeof(Transform), true);
        horizontalOffset = EditorGUILayout.FloatField("Horizontal Offset", horizontalOffset);
        // Serialized LayerMask field without remapping layer indices.
        var serialized = new SerializedObject(this);
        EditorGUILayout.PropertyField(serialized.FindProperty("groundLayers"), new GUIContent("Ground Layers"));
        serialized.ApplyModifiedProperties();
        if (GUILayout.Button("CREATE WELCOME PIGEON", GUILayout.Height(48))) Install();
    }

    void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Message("Exit Play Mode first."); return; }
        if (player == null || exitReference == null || !player.gameObject.scene.IsValid() ||
            player.gameObject.scene != exitReference.gameObject.scene)
        { Message("Assign Player and the door's exit spawn Transform from the same gameplay scene."); return; }
        if (player.GetComponent<PlayerMovement>() == null || player.GetComponent<Health>() == null)
        { Message("Player must be the protagonist object with Rigidbody2D, PlayerMovement and Health."); return; }
        var scene = player.gameObject.scene;
        if (string.IsNullOrEmpty(scene.path) || scene.isDirty)
        { Message("Save the gameplay scene with Ctrl+S first so the backup includes your current work."); return; }
        foreach (var guide in FindObjectsByType<PigeonGuide2D>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (guide.gameObject.scene == scene)
            {
                Undo.RecordObjects(new UnityEngine.Object[] { guide, guide.gameObject }, "Rename Welcome Pigeon");
                guide.UpdateLegacyName(); EditorUtility.SetDirty(guide);
                EditorSceneManager.MarkSceneDirty(scene);
                Selection.activeGameObject = guide.gameObject;
                Message("Updated the existing guide to Palomino. Save with Ctrl+S. No duplicate created."); return;
            }
        string backup = Path.Combine("PigeonGuideBackups", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"), scene.path);
        Directory.CreateDirectory(Path.GetDirectoryName(backup)); File.Copy(scene.path, backup, true);
        if (File.Exists(scene.path + ".meta")) File.Copy(scene.path + ".meta", backup + ".meta", true);
        Sprite[] frames;
        try { frames = PrepareSprites(); }
        catch (Exception ex) { Message("Could not prepare the pigeon sprites: " + ex.Message + ". Scene unchanged."); return; }
        var heading = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Fonts/Cinzel-Regular SDF.asset");
        var bodyFont = TMP_Settings.defaultFontAsset;
        if (bodyFont == null) bodyFont = heading;
        if (bodyFont == null) { Message("Assign/import your TMP font essentials first. Scene unchanged."); return; }
        var shader = Shader.Find("Sprites/Default");
        if (shader == null) { Message("Sprites/Default shader was not found. Scene unchanged."); return; }
        Material material = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Generated/PigeonUnlit.mat");
        if (material == null)
        {
            material = new Material(shader) { name = "Pigeon Unlit", enableInstancing = false };
            AssetDatabase.CreateAsset(material, Folder + "/Generated/PigeonUnlit.mat");
        }
        Vector3 position = exitReference.position + Vector3.right * horizontalOffset;
        if (groundLayers.value != 0)
        {
            var hit = Physics2D.Raycast((Vector2)position + Vector2.up, Vector2.down, 6f, groundLayers);
            if (hit.collider != null && !hit.collider.isTrigger) position.y = hit.point.y + .12f;
        }
        SpriteRenderer body = null;
        var absorption = player.GetComponentInChildren<PlayerSoulAbsorption>(true);
        if (absorption != null) body = absorption.GetComponent<SpriteRenderer>();
        if (body == null) body = player.GetComponentInChildren<SpriteRenderer>();
        position.z = body != null ? body.transform.position.z : 0f;
        var go = new GameObject("PigeonGuide_Palomino"); go.transform.position = position;
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
        var visualObject = new GameObject("Visual"); visualObject.transform.SetParent(go.transform, false);
        var drawing = visualObject.AddComponent<SpriteRenderer>(); drawing.sprite = frames[0]; drawing.sharedMaterial = material;
        if (body != null) { drawing.sortingLayerID = body.sortingLayerID; drawing.sortingOrder = Mathf.Min(32767, body.sortingOrder + 2); }
        var component = go.AddComponent<PigeonGuide2D>();
        component.player = player; component.visual = drawing; component.idleFrames = frames; component.spriteMaterial = material;
        component.headingFont = heading != null ? heading : bodyFont; component.bodyFont = bodyFont;
        component.dialogueFrame = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Dialogue/DialogueFrame.png");
        if (component.dialogueFrame == null)
            component.dialogueFrame = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Controls/ControlsBackground.png");
        component.characterHeight = body != null ? Mathf.Clamp(body.bounds.size.y * .23f, .5f, .95f) : .75f;
        float scale = component.characterHeight / Mathf.Max(.01f, frames[0].bounds.size.y);
        visualObject.transform.localScale = Vector3.one * scale;
        Undo.RegisterCreatedObjectUndo(go, "Create Welcome Pigeon");
        AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = go;
        Message("Palomino is ready. Save with Ctrl+S and test walking out of the door. Automatic welcome once, E to talk again, E/Enter to advance, Esc to close. Edit Dialogue on PigeonGuide_Palomino. Scene backup: " + backup);
    }

    static Sprite[] PrepareSprites()
    {
        string path = Folder + "/Art/PigeonGuide_IdleAtlas.png";
        if (!File.Exists(path)) throw new FileNotFoundException("Copy the complete Art folder from the ZIP.");
        if (!AssetDatabase.IsValidFolder(Folder + "/Generated")) AssetDatabase.CreateFolder(Folder, "Generated");
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "/Generated/PigeonTexture.asset");
        if (texture == null)
        {
            texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(path), false))
                throw new InvalidOperationException("PNG could not be decoded.");
            texture.name = "Pigeon Guide Atlas"; texture.filterMode = FilterMode.Bilinear; texture.wrapMode = TextureWrapMode.Clamp;
            AssetDatabase.CreateAsset(texture, Folder + "/Generated/PigeonTexture.asset");
        }
        // The same alpha-bounds union is used for every cell, keeping scale and baseline stable.
        Color32[] pixels = texture.GetPixels32();
        int cellWidth = texture.width / 2, cellHeight = texture.height / 2;
        int minX = cellWidth, minY = cellHeight, maxX = -1, maxY = -1;
        for (int cell = 0; cell < 4; cell++)
        {
            int ox = (cell % 2) * cellWidth, oy = (1 - cell / 2) * cellHeight;
            for (int y = 0; y < cellHeight; y++) for (int x = 0; x < cellWidth; x++)
                if (pixels[(oy + y) * texture.width + ox + x].a > 24)
                { minX = Mathf.Min(minX, x); minY = Mathf.Min(minY, y); maxX = Mathf.Max(maxX, x); maxY = Mathf.Max(maxY, y); }
        }
        if (maxX < minX || maxY < minY) throw new InvalidOperationException("The image has no visible pixels.");
        minX = Mathf.Max(0, minX - 2); minY = Mathf.Max(0, minY - 2);
        maxX = Mathf.Min(cellWidth - 1, maxX + 2); maxY = Mathf.Min(cellHeight - 1, maxY + 2);
        var frames = new Sprite[4];
        for (int cell = 0; cell < 4; cell++)
        {
            string assetPath = Folder + "/Generated/PigeonIdle_" + cell + ".asset";
            frames[cell] = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (frames[cell] != null) continue;
            Rect rect = new Rect((cell % 2) * cellWidth + minX, (1 - cell / 2) * cellHeight + minY, maxX - minX + 1, maxY - minY + 1);
            frames[cell] = Sprite.Create(texture, rect, new Vector2(.5f, 0f), 100f, 0, SpriteMeshType.FullRect);
            frames[cell].name = "Pigeon Idle " + cell;
            AssetDatabase.CreateAsset(frames[cell], assetPath);
        }
        return frames;
    }

    static void Message(string text) => EditorUtility.DisplayDialog("Pigeon Guide", text, "OK");
}
