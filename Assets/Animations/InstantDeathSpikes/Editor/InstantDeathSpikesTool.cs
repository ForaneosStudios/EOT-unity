using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class InstantDeathSpikesTool : EditorWindow
{
    private const string Folder = "Assets/Animations/InstantDeathSpikes";
    private Sprite sprite;
    private Health player;
    private InstantDeathSpikes2D existing;
    private Vector2 position;
    private float width = 6f, height = 1.15f, tileWidth = 3.8f;
    private int sortingOrder = 30, layer;
    private bool queued;
    [MenuItem("Tools/Dungeon Traps/Instant Death Spikes")]
    public static void Open() { GetWindow<InstantDeathSpikesTool>("Instant Death Spikes"); }
    private void OnEnable()
    {
        ImportArt();
        var selected = Selection.activeGameObject;
        if (selected != null && selected.scene.IsValid())
        { position = selected.transform.position; existing = selected.GetComponent<InstantDeathSpikes2D>(); }
        var players = new List<PlayerRespawn>();
        for (int index = 0; index < SceneManager.sceneCount; index++)
        {
            Scene scene = SceneManager.GetSceneAt(index);
            if (!scene.isLoaded || EditorSceneManager.IsPreviewScene(scene)) continue;
            foreach (var root in scene.GetRootGameObjects()) players.AddRange(root.GetComponentsInChildren<PlayerRespawn>(true));
        }
        if (players.Count == 1) player = players[0].GetComponent<Health>();
    }
    private void ImportArt()
    {
        string path = Folder + "/Art/IronSpikes.png";
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return;
        if (importer.textureType != TextureImporterType.Sprite || !importer.isReadable || importer.spriteImportMode != SpriteImportMode.Single || importer.maxTextureSize < 4096)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 256f; importer.maxTextureSize = 4096;
            importer.isReadable = true; importer.alphaIsTransparency = true; importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }
        sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
    private void OnGUI()
    {
        using (new EditorGUI.DisabledScope(queued))
        {
            EditorGUILayout.HelpBox("Save your scene and exit Play Mode. Place the left end at floor height. Uses a transparent iron-spike sprite and a contour-shaped lethal trigger. Only kills Player; existing enemies and floor are kept.", MessageType.Info);
            player = (Health)EditorGUILayout.ObjectField("Player Health", player, typeof(Health), true);
            existing = (InstantDeathSpikes2D)EditorGUILayout.ObjectField("Optional Existing Row", existing, typeof(InstantDeathSpikes2D), true);
            position = EditorGUILayout.Vector2Field("Left End / Floor Height", position);
            if (GUILayout.Button("USE SELECTED OBJECT POSITION") && Selection.activeTransform != null) position = Selection.activeTransform.position;
            width = EditorGUILayout.Slider("Total Width", width, 1f, 30f);
            height = EditorGUILayout.Slider("Spike Height", height, .4f, 2f);
            tileWidth = EditorGUILayout.Slider("Width Per 7-Spike Tile", tileWidth, 2f, 7f);
            layer = EditorGUILayout.LayerField("Trap Layer", layer);
            sortingOrder = EditorGUILayout.IntField("Sorting Order", sortingOrder);
            if (GUILayout.Button("CREATE / UPDATE INSTANT DEATH SPIKES", GUILayout.Height(44)))
            {
                queued = true;
                EditorApplication.delayCall += () =>
                {
                    if (this == null) return;
                    try { Apply(); }
                    catch (Exception error) { Debug.LogException(error); Message("Could not finish. Check Console. Scene backups are in InstantSpikeBackups."); }
                    finally { queued = false; if (this != null) Repaint(); }
                };
            }
        }
    }
    private void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Message("Exit Play Mode first."); return; }
        Scene scene = existing != null ? existing.gameObject.scene : player != null ? player.gameObject.scene : SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || EditorSceneManager.IsPreviewScene(scene)) { Message("Open your gameplay scene first."); return; }
        if (scene.isDirty || string.IsNullOrEmpty(scene.path)) { Message("Save this scene with Ctrl+S first."); return; }
        if (player == null || player.GetComponent<PlayerRespawn>() == null || player.gameObject.scene != scene)
        { Message("Assign Health from your scene Player (the object with PlayerRespawn)."); return; }
        var playerCollider = player.GetComponent<Collider2D>();
        if (playerCollider != null && Physics2D.GetIgnoreLayerCollision(playerCollider.gameObject.layer, layer))
        { Message("Player and Trap Layer cannot collide. Choose a trap layer enabled for Player in the Physics 2D collision matrix."); return; }
        if (sprite == null) ImportArt();
        if (sprite == null) { Message("IronSpikes.png is missing. Copy this ZIP's full Assets folder."); return; }
        Rect visible; Vector2[] contour;
        if (!BuildContour(sprite, out visible, out contour)) { Message("The spike texture must be readable and contain opaque pixels."); return; }
        string backup = Path.Combine("InstantSpikeBackups", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"), scene.path);
        Directory.CreateDirectory(Path.GetDirectoryName(backup)); File.Copy(scene.path, backup, true);
        if (File.Exists(scene.path + ".meta")) File.Copy(scene.path + ".meta", backup + ".meta", true);
        Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Create Instant Death Spikes");
        if (existing == null)
        {
            var root = new GameObject("InstantDeathSpikes");
            SceneManager.MoveGameObjectToScene(root, scene);
            Undo.RegisterCreatedObjectUndo(root, "Create Spike Row");
            existing = Undo.AddComponent<InstantDeathSpikes2D>(root);
        }
        Undo.RecordObject(existing, "Configure Spike Row");
        Undo.RecordObject(existing.transform, "Place Spike Row");
        existing.transform.position = new Vector3(position.x, position.y, existing.transform.position.z);
        existing.transform.rotation = Quaternion.identity; existing.transform.localScale = Vector3.one;
        existing.gameObject.layer = layer; existing.playerHealth = player;
        var body = existing.GetComponent<Rigidbody2D>(); Undo.RecordObject(body, "Configure Spike Body");
        body.bodyType = RigidbodyType2D.Static; body.gravityScale = 0f; body.simulated = true;
        if (existing.segments != null) foreach (var segment in existing.segments)
            if (segment != null) Undo.DestroyObjectImmediate(segment.gameObject);
        int count = Mathf.Clamp(Mathf.CeilToInt(width / Mathf.Max(.1f, tileWidth)), 1, 32);
        float tileWorldWidth = width / count;
        float scaleX = tileWorldWidth / visible.width, scaleY = height / visible.height;
        Material material = GetMaterial();
        var reference = player.GetComponentInChildren<SpriteRenderer>(true);
        var segments = new SpriteRenderer[count];
        for (int index = 0; index < count; index++)
        {
            var tile = new GameObject("SpikeTile_" + (index + 1).ToString("00"));
            Undo.RegisterCreatedObjectUndo(tile, "Create Spike Tile");
            tile.transform.SetParent(existing.transform, false); tile.layer = layer;
            tile.transform.localPosition = new Vector3(index * tileWorldWidth - visible.xMin * scaleX, -visible.yMin * scaleY, 0f);
            tile.transform.localScale = new Vector3(scaleX, scaleY, 1f);
            var renderer = Undo.AddComponent<SpriteRenderer>(tile); renderer.sprite = sprite;
            renderer.sortingLayerID = reference != null ? reference.sortingLayerID : 0;
            renderer.sortingOrder = sortingOrder;
            if (material != null) renderer.sharedMaterial = material;
            var hit = Undo.AddComponent<PolygonCollider2D>(tile);
            hit.isTrigger = true; hit.pathCount = 1; hit.SetPath(0, contour);
            segments[index] = renderer;
        }
        existing.segments = segments; EditorUtility.SetDirty(existing);
        PrefabUtility.RecordPrefabInstancePropertyModifications(existing);
        EditorSceneManager.MarkSceneDirty(scene); Undo.CollapseUndoOperations(group);
        Selection.activeGameObject = existing.gameObject;
        AssetDatabase.SaveAssets();
        Message("Created/updated " + count + " spike tile(s). Save with Ctrl+S. Touching the visible spike contour kills Player instantly, including damage-invulnerability periods. Test jumping, dash, death menu and respawn. Backups: " + backup);
    }
    private static bool BuildContour(Sprite drawing, out Rect visible, out Vector2[] contour)
    {
        visible = new Rect(); contour = null;
        Texture2D texture = drawing.texture;
        if (!texture.isReadable) return false;
        Color32[] pixels = texture.GetPixels32();
        Rect rect = drawing.rect;
        int minX = (int)rect.xMax, maxX = (int)rect.xMin, minY = (int)rect.yMax, maxY = (int)rect.yMin;
        for (int y = (int)rect.yMin; y < (int)rect.yMax; y++)
            for (int x = (int)rect.xMin; x < (int)rect.xMax; x++)
                if (pixels[y * texture.width + x].a >= 40)
                { minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x); minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y); }
        if (maxX <= minX || maxY <= minY) return false;
        Vector2 pivot = drawing.pivot + rect.position;
        float ppu = drawing.pixelsPerUnit;
        visible = new Rect((minX - pivot.x) / ppu, (minY - pivot.y) / ppu, (maxX - minX + 1f) / ppu, (maxY - minY + 1f) / ppu);
        var path = new List<Vector2>();
        path.Add(new Vector2((minX - pivot.x) / ppu, (minY - pivot.y) / ppu));
        path.Add(new Vector2((maxX + 1f - pivot.x) / ppu, (minY - pivot.y) / ppu));
        const int samples = 160;
        for (int index = samples; index >= 0; index--)
        {
            int x = minX + Mathf.RoundToInt((maxX - minX) * (float)index / samples);
            int top = minY;
            for (int y = maxY; y >= minY; y--) if (pixels[y * texture.width + x].a >= 40) { top = y; break; }
            path.Add(new Vector2((x + .5f - pivot.x) / ppu, (top + .5f - pivot.y) / ppu));
        }
        contour = path.ToArray(); return true;
    }
    private static Material GetMaterial()
    {
        string folder = Folder + "/Generated";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(Folder, "Generated");
        string path = folder + "/IronSpikesUnlit.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path); if (material != null) return material;
        var shader = Shader.Find("Sprites/Default"); if (shader == null) return null;
        material = new Material(shader) { name = "Iron Spikes Unlit", enableInstancing = false };
        AssetDatabase.CreateAsset(material, path); return material;
    }
    private static void Message(string text) { EditorUtility.DisplayDialog("Instant Death Spikes", text, "OK"); }
}
