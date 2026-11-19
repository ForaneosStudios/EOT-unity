#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PendulumTrapSetup
{
    private const string SpriteFolder = "Assets/PendulumTrap/Sprites/";

    [MenuItem("Tools/Dungeon Traps/Create Swinging Blade")]
    private static void Create()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Dungeon Traps", "Stop Play Mode first.", "OK");
            return;
        }
        Sprite anchorSprite = Import(SpriteFolder + "Trap_Anchor.png");
        Sprite linkSprite = Import(SpriteFolder + "Trap_ChainLink.png");
        Sprite bladeSprite = Import(SpriteFolder + "Trap_Blade.png");
        if (anchorSprite == null || linkSprite == null || bladeSprite == null)
        {
            EditorUtility.DisplayDialog("Dungeon Traps", "Missing images. Keep the package at Assets/PendulumTrap, including its Sprites folder.", "OK");
            return;
        }

        Vector3 position = SceneView.lastActiveSceneView != null
            ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
        Transform selected = Selection.activeTransform;
        if (selected != null && selected.gameObject.scene.IsValid())
            position = selected.position;
        position.z = 0f;

        Undo.IncrementCurrentGroup();
        int groupId = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Create Swinging Blade");
        GameObject root = new GameObject("PendulumTrap");
        Undo.RegisterCreatedObjectUndo(root, "Create pendulum trap");
        root.transform.position = position;

        GameObject pivot = Child("PivotPoint", root.transform);
        GameObject anchor = Child("AnchorVisual", root.transform);
        SpriteRenderer anchorRenderer = anchor.AddComponent<SpriteRenderer>();
        anchorRenderer.sprite = anchorSprite;
        anchorRenderer.sortingOrder = 20;
        float anchorScale = 0.65f / Mathf.Max(0.001f, anchorSprite.bounds.size.y);
        anchor.transform.localScale = Vector3.one * anchorScale;
        anchor.transform.localPosition = Vector3.up * 0.2f;
        GameObject chain = Child("ChainVisual", root.transform);
        GameObject blade = Child("BladeBody", root.transform);
        Rigidbody2D body = blade.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.gravityScale = 0f;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        GameObject visual = Child("BladeVisual", blade.transform);
        SpriteRenderer renderer = visual.AddComponent<SpriteRenderer>();
        renderer.sprite = bladeSprite;
        renderer.sortingOrder = 20;
        float bladeScale = 1.6f / Mathf.Max(0.001f, bladeSprite.bounds.size.y);
        visual.transform.localScale = Vector3.one * bladeScale;
        visual.transform.localPosition = Vector3.down * (bladeSprite.bounds.max.y * bladeScale);

        CircleCollider2D hitbox = blade.AddComponent<CircleCollider2D>();
        hitbox.isTrigger = true;
        hitbox.radius = Mathf.Max(0.15f, bladeSprite.bounds.size.x * bladeScale * 0.37f);
        hitbox.offset = new Vector2(0f, -bladeSprite.bounds.size.y * bladeScale * 0.57f);
        PendulumTrapDamage2D damage = blade.AddComponent<PendulumTrapDamage2D>();
        PendulumTrap2D swing = root.AddComponent<PendulumTrap2D>();
        Set(swing, "pivotPoint", pivot.transform);
        Set(swing, "chainVisual", chain.transform);
        Set(swing, "bladeBody", body);
        Set(swing, "chainLinkSprite", linkSprite);

        GameObject playerObject = GameObject.Find("Player");
        Rigidbody2D player = playerObject != null ? playerObject.GetComponent<Rigidbody2D>() : null;
        Health health = playerObject != null ? playerObject.GetComponent<Health>() : null;
        if (health == null && playerObject != null) health = playerObject.GetComponentInChildren<Health>(true);
        Set(damage, "player", player);
        Set(damage, "playerHealth", health);
        swing.RefreshPreview();
        EditorSceneManager.MarkSceneDirty(root.scene);
        Undo.CollapseUndoOperations(groupId);
        Selection.activeGameObject = root;
        EditorGUIUtility.PingObject(root);
        EditorUtility.DisplayDialog("Swinging blade created",
            "Move PendulumTrap to the ceiling position. Adjust Chain Length, Max Angle and Period. Check BladeBody's trigger collider and Player / Player Health references. Save before testing. Read LEEME_PRIMERO.html for details.", "OK");
    }

    [MenuItem("Tools/Dungeon Traps/Refresh Selected Trap Preview")]
    private static void Refresh()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        Transform selected = Selection.activeTransform;
        PendulumTrap2D trap = selected != null ? selected.GetComponentInParent<PendulumTrap2D>() : null;
        if (trap == null)
        {
            EditorUtility.DisplayDialog("Dungeon Traps", "Select PendulumTrap or one of its children in Hierarchy.", "OK");
            return;
        }
        trap.RefreshPreview();
        EditorSceneManager.MarkSceneDirty(trap.gameObject.scene);
        SceneView.RepaintAll();
    }

    private static GameObject Child(string name, Transform parent)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go;
    }

    private static void Set(Object component, string field, Object value)
    {
        SerializedObject settings = new SerializedObject(component);
        settings.FindProperty(field).objectReferenceValue = value;
        settings.ApplyModifiedProperties();
    }

    private static Sprite Import(string path)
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
