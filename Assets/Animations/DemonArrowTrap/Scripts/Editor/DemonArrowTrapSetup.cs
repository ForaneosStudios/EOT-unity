#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class DemonArrowTrapSetup
{
    [MenuItem("Tools/Dungeon Traps/Create Downward Demon Arrows")]
    private static void Create()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Demon Arrow Trap", "Stop Play Mode first.", "OK");
            return;
        }
        Sprite launcherSprite = FindSprite("DemonArrow_Launcher");
        Sprite arrowSprite = FindSprite("DemonArrow_Projectile");
        if (launcherSprite == null || arrowSprite == null) return;

        Vector3 position = SceneView.lastActiveSceneView != null
            ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
        Transform selected = Selection.activeTransform;
        if (selected != null && selected.gameObject.scene.IsValid()) position = selected.position;
        position.z = 0f;
        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Create Downward Demon Arrows");
        GameObject root = new GameObject("DemonArrowTrap");
        Undo.RegisterCreatedObjectUndo(root, "Create demon arrow trap");
        root.transform.position = position;

        GameObject visual = Child("LauncherVisual", root.transform);
        SpriteRenderer renderer = visual.AddComponent<SpriteRenderer>();
        renderer.sprite = launcherSprite;
        renderer.sortingOrder = 20;
        float launcherScale = 1.2f / Mathf.Max(0.001f, launcherSprite.bounds.size.x);
        visual.transform.localScale = Vector3.one * launcherScale;

        GameObject spawn = Child("ArrowSpawnPoint", root.transform);
        spawn.transform.localPosition = new Vector3(0,
            launcherSprite.bounds.min.y * launcherScale - 0.06f, 0);

        GameObject template = Child("ProjectileTemplate_KEEP_INACTIVE", root.transform);
        template.SetActive(false);
        Rigidbody2D body = template.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.gravityScale = 0f;
        body.constraints = RigidbodyConstraints2D.FreezeRotation;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        GameObject arrowVisual = Child("ArrowVisual", template.transform);
        SpriteRenderer arrowRenderer = arrowVisual.AddComponent<SpriteRenderer>();
        arrowRenderer.sprite = arrowSprite;
        arrowRenderer.sortingOrder = 21;
        float arrowScale = 0.95f / Mathf.Max(0.001f, arrowSprite.bounds.size.y);
        arrowVisual.transform.localScale = Vector3.one * arrowScale;
        arrowVisual.transform.localPosition = Vector3.down * (arrowSprite.bounds.max.y * arrowScale);
        BoxCollider2D hitbox = template.AddComponent<BoxCollider2D>();
        hitbox.isTrigger = true;
        hitbox.size = new Vector2(Mathf.Max(0.06f, arrowSprite.bounds.size.x * arrowScale * 0.65f), 0.8f);
        hitbox.offset = new Vector2(0, -0.5f);
        DemonArrowProjectile2D projectile = template.AddComponent<DemonArrowProjectile2D>();

        DemonArrowTrap2D trap = root.AddComponent<DemonArrowTrap2D>();
        GameObject playerObject = GameObject.Find("Player");
        Rigidbody2D player = playerObject != null ? playerObject.GetComponent<Rigidbody2D>() : null;
        Health health = playerObject != null ? playerObject.GetComponent<Health>() : null;
        if (health == null && playerObject != null) health = playerObject.GetComponentInChildren<Health>(true);
        SerializedObject settings = new SerializedObject(trap);
        settings.FindProperty("spawnPoint").objectReferenceValue = spawn.transform;
        settings.FindProperty("projectileTemplate").objectReferenceValue = projectile;
        settings.FindProperty("player").objectReferenceValue = player;
        settings.FindProperty("playerHealth").objectReferenceValue = health;
        settings.FindProperty("launcherRenderer").objectReferenceValue = renderer;
        settings.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(root.scene);
        Undo.CollapseUndoOperations(undoGroup);
        Selection.activeGameObject = root;
        EditorGUIUtility.PingObject(root);
        EditorUtility.DisplayDialog("Demon arrow trap created",
            "Move DemonArrowTrap to the ceiling. Arrows fire straight down in bursts. Check Player / Player Health and Collision Layers. Keep ProjectileTemplate inactive. Save and test first with Damage Enabled off.", "OK");
    }

    private static GameObject Child(string name, Transform parent)
    {
        GameObject child = new GameObject(name);
        child.transform.SetParent(parent, false);
        return child;
    }

    // Resolve images relative to THIS script, with a unique-name fallback.
    // This avoids relying on one fixed Assets folder path.
    private static Sprite FindSprite(string exactName)
    {
        List<string> candidates = new List<string>();
        foreach (string guid in AssetDatabase.FindAssets("DemonArrowTrapSetup t:MonoScript"))
        {
            string scriptPath = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileNameWithoutExtension(scriptPath) != "DemonArrowTrapSetup") continue;
            string packageRoot = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(scriptPath)));
            string localPath = (packageRoot + "/Sprites/" + exactName + ".png").Replace('\\', '/');
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(localPath) != null)
                return ImportSprite(localPath);
        }
        foreach (string guid in AssetDatabase.FindAssets(exactName + " t:Texture2D"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileNameWithoutExtension(path) == exactName) candidates.Add(path);
        }
        if (candidates.Count == 1) return ImportSprite(candidates[0]);
        EditorUtility.DisplayDialog("Demon Arrow Trap — images",
            candidates.Count == 0
                ? "Missing image: " + exactName + ".png. Import both PNG files from the ZIP. They may be in any Assets folder; keep their names."
                : "Multiple images named " + exactName + ".png were found. Keep the intended pair in the Sprites folder alongside this package's Scripts folder.", "OK");
        return null;
    }

    private static Sprite ImportSprite(string path)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return null;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 256f;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
#endif
