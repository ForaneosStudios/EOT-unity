#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class LiftMechanismSetup
{
    private const string SpriteFolder = "Assets/LiftMechanism/Sprites/";

    [MenuItem("Tools/Lift Mechanism/Set Up Selected Platform")]
    private static void Create()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Lift Mechanism", "Stop Play Mode first.", "OK");
            return;
        }
        GameObject platform = Selection.activeGameObject;
        if (platform == null || !platform.scene.IsValid() || platform.GetComponent<SpriteRenderer>() == null)
        {
            EditorUtility.DisplayDialog("Lift Mechanism", "Select Lift_Platform in Hierarchy (the object with Sprite Renderer).", "OK");
            return;
        }
        if (platform.GetComponent<MechanismLift2D>() != null)
        {
            EditorUtility.DisplayDialog("Lift Mechanism", "This platform is already configured. Adjust its existing LiftMechanism group.", "OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("Set Up Lift", "Creates a lift group in the current scene, using the selected platform. It adds lift components and a provisional deck collider. You must adjust the stops, lever position and collider before testing. Existing movement scripts on the platform must be disabled manually.", "Create", "Cancel"))
            return;

        Sprite off = ImportSprite(SpriteFolder + "Lever_Off.png");
        Sprite on = ImportSprite(SpriteFolder + "Lever_On.png");
        if (off == null || on == null)
        {
            EditorUtility.DisplayDialog("Missing sprites", "Copy the package's Assets/LiftMechanism folder into your project's Assets folder without renaming it.", "OK");
            return;
        }
        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Create Lift Mechanism");
        SpriteRenderer platformRenderer = platform.GetComponent<SpriteRenderer>();
        Vector3 origin = platform.transform.position;
        GameObject group = Make("LiftMechanism", null, origin);
        Undo.SetTransformParent(platform.transform, group.transform, "Group lift platform");
        Rigidbody2D body = platform.GetComponent<Rigidbody2D>();
        if (body == null) body = Undo.AddComponent<Rigidbody2D>(platform);
        Undo.RecordObject(body, "Configure lift body");
        body.bodyType = RigidbodyType2D.Kinematic;
        body.gravityScale = 0f;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        body.constraints = RigidbodyConstraints2D.FreezeRotation;
        int ground = LayerMask.NameToLayer("Ground");
        if (ground >= 0)
        {
            Undo.RecordObject(platform, "Set platform Ground layer");
            platform.layer = ground;
        }

        BoxCollider2D deck = platform.GetComponent<BoxCollider2D>();
        if (deck == null)
        {
            deck = Undo.AddComponent<BoxCollider2D>(platform);
            Bounds local = platformRenderer.sprite != null
                ? platformRenderer.sprite.bounds : new Bounds(Vector3.zero, Vector3.one);
            Vector3 scale = platform.transform.lossyScale;
            float localHeight = 0.18f / Mathf.Max(0.001f, Mathf.Abs(scale.y));
            deck.size = new Vector2(local.size.x * 0.78f, localHeight);
            deck.offset = new Vector2(local.center.x, local.min.y + local.size.y * 0.22f);
        }
        Undo.RecordObject(deck, "Configure lift deck");
        deck.isTrigger = false;
        MechanismLift2D motor = Undo.AddComponent<MechanismLift2D>(platform);
        LiftControlLock2D controlLock = Undo.AddComponent<LiftControlLock2D>(group);

        Transform bottom = Make("LiftBottomPoint", group.transform, origin).transform;
        Transform top = Make("LiftTopPoint", group.transform, origin + Vector3.up * 8f).transform;
        Bounds world = platformRenderer.bounds;
        float floorY = deck.bounds.max.y;
        Vector3 leverBase = new Vector3(world.min.x - 1.2f, floorY, origin.z);
        GameObject lever = Make("LeverVisual", group.transform, leverBase);
        SpriteRenderer leverRenderer = Undo.AddComponent<SpriteRenderer>(lever);
        leverRenderer.sprite = off;
        leverRenderer.sortingLayerID = platformRenderer.sortingLayerID;
        leverRenderer.sortingOrder = platformRenderer.sortingOrder + 1;
        float leverScale = 1.2f / Mathf.Max(0.01f, off.bounds.size.y);
        lever.transform.localScale = Vector3.one * leverScale;
        lever.transform.position += Vector3.up * (-off.bounds.min.y * leverScale);

        Transform leverPoint = Make("LeverInteractionPoint", group.transform,
            leverBase + Vector3.up * 0.85f).transform;
        Transform bottomCall = Make("LiftBottomCallPoint", group.transform,
            new Vector3(world.max.x + 0.8f, floorY + 0.85f, origin.z)).transform;
        Transform topCall = Make("LiftTopCallPoint", group.transform,
            bottomCall.position + Vector3.up * 8f).transform;
        GameObject controller = Make("LeverController", group.transform, leverPoint.position);
        LiftLeverMinigame minigame = Undo.AddComponent<LiftLeverMinigame>(controller);

        // Scene-specific Player reference cannot be stored in the source prefab.
        GameObject playerObject = GameObject.Find("Player");
        Rigidbody2D player = playerObject != null ? playerObject.GetComponent<Rigidbody2D>() : null;
        Collider2D playerCollider = null;
        Animator animator = null;
        List<MonoBehaviour> controls = new List<MonoBehaviour>();
        if (player != null)
        {
            foreach (Collider2D candidate in player.GetComponentsInChildren<Collider2D>(true))
                if (candidate.enabled && !candidate.isTrigger && candidate.attachedRigidbody == player)
                { playerCollider = candidate; break; }
            animator = player.GetComponentInChildren<Animator>(true);
            foreach (MonoBehaviour component in player.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (component == null) continue;
                string name = component.GetType().Name;
                if (name == "PlayerMovement" || name == "PlayerAttack" || name == "PlayerDash" ||
                    name == "PlayerSoulAbsorption" || name == "PlayerParalysisWave" || name == "PlayerSpecialAttack")
                    controls.Add(component);
            }
        }
        Set(controlLock, "player", player);
        Set(controlLock, "playerAnimator", animator);
        SerializedObject lockSettings = new SerializedObject(controlLock);
        SerializedProperty list = lockSettings.FindProperty("controlsToDisable");
        list.arraySize = controls.Count;
        for (int i = 0; i < controls.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = controls[i];
        lockSettings.ApplyModifiedProperties();

        Set(motor, "deckCollider", deck);
        Set(motor, "bottomPoint", bottom);
        Set(motor, "topPoint", top);
        Set(motor, "player", player);
        Set(motor, "playerCollider", playerCollider);
        Set(motor, "controlLock", controlLock);
        Set(minigame, "lift", motor);
        Set(minigame, "controlLock", controlLock);
        Set(minigame, "player", player);
        Set(minigame, "playerCollider", playerCollider);
        Set(minigame, "leverPoint", leverPoint);
        Set(minigame, "bottomCallPoint", bottomCall);
        Set(minigame, "topCallPoint", topCall);
        Set(minigame, "leverRenderer", leverRenderer);
        Set(minigame, "offSprite", off);
        Set(minigame, "onSprite", on);
        if (ground >= 0)
        {
            SerializedObject settings = new SerializedObject(minigame);
            settings.FindProperty("groundLayers").intValue = 1 << ground;
            settings.ApplyModifiedProperties();
        }

        EditorSceneManager.MarkSceneDirty(platform.scene);
        Undo.CollapseUndoOperations(undoGroup);
        Selection.activeGameObject = group;
        EditorGUIUtility.PingObject(group);
        EditorUtility.DisplayDialog("Lift created", "Read LEEME_PRIMERO.html. Adjust Deck Collider, both stops, lever and call points. Check Player references and Controls To Disable. The upper stop is only a provisional +8 units, not your measured landing. Save before Play.", "OK");
    }

    private static GameObject Make(string name, Transform parent, Vector3 position)
    {
        GameObject go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        if (parent != null) go.transform.SetParent(parent, true);
        go.transform.position = position;
        return go;
    }

    private static void Set(Object target, string property, Object value)
    {
        SerializedObject settings = new SerializedObject(target);
        settings.FindProperty(property).objectReferenceValue = value;
        settings.ApplyModifiedProperties();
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
        importer.filterMode = FilterMode.Bilinear;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
#endif
