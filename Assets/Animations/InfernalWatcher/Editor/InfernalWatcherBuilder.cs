#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using TMPro;

public sealed class InfernalWatcherBuilder : EditorWindow
{
    private const string Root = "Assets/InfernalWatcher";
    private Rigidbody2D player;
    private Vector2 origin = new Vector2(1200f, 0f);
    private float length = 190f;
    private float coverSpacing = 12f;
    private InfernalGazeZone2D replaceTarget;
    private TMP_FontAsset uiFont;
    private int floorLayer;
    private bool movePlayer;
    private bool roomCamera;
    private bool checkpoint = true;
    private Sprite background, floor, rock, giant, fist, candles, npc;
    private Material unlit;
    private Sprite white, circle;
    private int sortLayer, sortOrder;

    [MenuItem("Tools/Infernal Watcher/Create Stealth Corridor")]
    private static void Open() { GetWindow<InfernalWatcherBuilder>("Infernal Watcher"); }
    private void OnEnable()
    {
        floorLayer = LayerMask.NameToLayer("Ground");
        if (floorLayer < 0) floorLayer = 0;
        if (Selection.activeGameObject != null)
            player = Selection.activeGameObject.GetComponentInParent<Rigidbody2D>();
        if (Selection.activeGameObject != null)
        {
            replaceTarget = Selection.activeGameObject.GetComponentInParent<InfernalGazeZone2D>();
            if (replaceTarget != null) { player = replaceTarget.player; origin = replaceTarget.transform.position; checkpoint = replaceTarget.saveEntranceCheckpoint; roomCamera = replaceTarget.GetComponent<InfernalRoomCamera2D>() != null; }
        }
        uiFont = TMP_Settings.defaultFontAsset;
        LoadArt();
    }
    private void LoadArt()
    {
        background = Import("Prison_Background.png"); floor = Import("Prison_Floor.png");
        rock = Import("Cover_Rock.png"); giant = Import("Infernal_Watcher_FullBody.png"); npc = Import("Timid_Demon.png");
        fist = Import("Watcher_Fist.png"); candles = Import("Candles.png");
    }
    private static Sprite Import(string file)
    {
        string path = Root + "/Art/" + file;
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return null;
        var currentSettings = new TextureImporterSettings();
        importer.ReadTextureSettings(currentSettings);
        if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single
            || importer.spritePixelsPerUnit != 100f || currentSettings.spriteMeshType != SpriteMeshType.FullRect)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            importer.SetTextureSettings(settings);
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 4096;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
    private void OnGUI()
    {
        EditorGUILayout.LabelField("Infernal Watcher — Prison Stealth", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Creates a NEW corridor group. Origin is the left edge of the floor. V3: trimmed stone floor, noise and dialogue fixes. Use Repair Selected Corridor to fix an existing layout in place. Assign the old corridor to Replace Existing Corridor to rebuild it without leaving two watchers.", MessageType.Info);
        player = (Rigidbody2D)EditorGUILayout.ObjectField("Player", player, typeof(Rigidbody2D), true);
        origin = EditorGUILayout.Vector2Field("Room Origin", origin);
        length = EditorGUILayout.Slider("Length", length, 160f, 280f);
        coverSpacing = EditorGUILayout.Slider("Cover Spacing", coverSpacing, 10f, 18f);
        replaceTarget = (InfernalGazeZone2D)EditorGUILayout.ObjectField("Replace Existing Corridor", replaceTarget, typeof(InfernalGazeZone2D), true);
        uiFont = (TMP_FontAsset)EditorGUILayout.ObjectField("UI Font", uiFont, typeof(TMP_FontAsset), false);
        floorLayer = EditorGUILayout.LayerField("Floor Layer", floorLayer);
        if (GUILayout.Button("Use Selected Object Position") && Selection.activeTransform != null) origin = Selection.activeTransform.position;
        if (GUILayout.Button("Suggest Unused Space"))
        {
            float edge = 0f;
            foreach (SpriteRenderer s in Object.FindObjectsByType<SpriteRenderer>(FindObjectsSortMode.None)) edge = Mathf.Max(edge, s.bounds.max.x);
            origin = new Vector2(edge + 35f, 0f);
        }
        movePlayer = EditorGUILayout.Toggle("Move Player For Testing", movePlayer);
        checkpoint = EditorGUILayout.Toggle("Save Entry Checkpoint", checkpoint);
        roomCamera = EditorGUILayout.Toggle("Use Room Camera", roomCamera);
        EditorGUILayout.LabelField("Existing camera is used unless Room Camera is enabled.", EditorStyles.wordWrappedMiniLabel);
        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || player == null))
            if (GUILayout.Button("CREATE STEALTH CORRIDOR", GUILayout.Height(42))) Build();
    }
    private void Build()
    {
        Health health = player.GetComponent<Health>();
        Collider2D body = null;
        foreach (var c in player.GetComponents<Collider2D>()) if (!c.isTrigger) { body = c; break; }
        if (health == null || body == null || EditorUtility.IsPersistent(player))
        { EditorUtility.DisplayDialog("Infernal Watcher", "Assign the scene Player with Health and a physical Collider2D.", "OK"); return; }
        var movement = player.GetComponent<PlayerMovement>();
        if (movement != null)
        {
            int mask = new SerializedObject(movement).FindProperty("groundLayer").intValue;
            if ((mask & (1 << floorLayer)) == 0)
            { EditorUtility.DisplayDialog("Infernal Watcher", "Floor Layer must be included in PlayerMovement > Ground Layer. Choose that layer before building.", "OK"); return; }
        }
        if (Physics2D.GetIgnoreLayerCollision(player.gameObject.layer, floorLayer))
        { EditorUtility.DisplayDialog("Infernal Watcher", "The selected Floor Layer cannot collide with the Player layer. Choose a compatible layer.", "OK"); return; }
        if (background == null || floor == null || rock == null || giant == null || fist == null || npc == null) LoadArt();
        if (background == null || floor == null || rock == null || giant == null || fist == null || npc == null)
        { EditorUtility.DisplayDialog("Infernal Watcher", "Art assets are missing. Copy the complete Assets/InfernalWatcher folder.", "OK"); return; }
        if (uiFont == null) uiFont = TMP_Settings.defaultFontAsset;
        if (uiFont == null)
            foreach (string guid in AssetDatabase.FindAssets("t:TMP_FontAsset"))
            { uiFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guid)); if (uiFont != null) break; }
        if (uiFont == null)
        { EditorUtility.DisplayDialog("Infernal Watcher", "Assign your existing TMP font to UI Font, or import TMP Essential Resources first.", "OK"); return; }
        EnsureSharedArt();
        floor = TrimmedFloorAsset();
        SpriteRenderer reference = player.GetComponentInChildren<Animator>()?.GetComponent<SpriteRenderer>();
        sortLayer = reference != null ? reference.sortingLayerID : 0;
        sortOrder = reference != null ? reference.sortingOrder : 0;
        Undo.IncrementCurrentGroup(); int undo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Create Infernal Watcher Corridor");
        GameObject root;
        Transform retainedEntry = null, retainedExit = null;
        if (replaceTarget != null)
        {
            root = replaceTarget.gameObject;
            Undo.RegisterFullObjectHierarchyUndo(root, "Rebuild watcher corridor");
            retainedEntry = replaceTarget.entranceSpawn;
            if (retainedEntry != null && !retainedEntry.IsChildOf(root.transform)) retainedEntry = null;
            retainedExit = root.transform.Find("07_Markers/ExitPoint");
            if (retainedEntry != null) Undo.SetTransformParent(retainedEntry, root.transform, "Preserve entrance marker");
            if (retainedExit != null) Undo.SetTransformParent(retainedExit, root.transform, "Preserve exit marker");
            var oldChildren = new List<GameObject>();
            foreach (Transform child in root.transform)
                if (child != retainedEntry && child != retainedExit) oldChildren.Add(child.gameObject);
            foreach (GameObject child in oldChildren) Undo.DestroyObjectImmediate(child);
        }
        else
        {
            root = new GameObject("InfernalWatcher_Corridor_V2");
            Undo.RegisterCreatedObjectUndo(root, "Create stealth corridor");
        }
        root.name = "InfernalWatcher_Corridor_V2";
        root.transform.position = origin;
        var backgrounds = Child(root.transform, "01_Distant_Prison", Vector3.zero);
        var architecture = Child(root.transform, "02_Permanent_Ground", Vector3.zero);
        var coverGroup = Child(root.transform, "03_Foreground_Cover", Vector3.zero);
        var props = Child(root.transform, "04_Decoration", Vector3.zero);
        var watcher = Child(root.transform, "05_Infernal_Watcher", new Vector3(30f, 6.9f));
        var fx = Child(root.transform, "06_Warning_And_Crush", Vector3.zero);
        var markers = Child(root.transform, "07_Markers", Vector3.zero);
        for (float x = 0f; x < length; x += 26f)
        {
            float width = Mathf.Min(26.1f, length - x + 0.1f);
            Visual(backgrounds, "Prison_Section", background, new Vector3(x + width * 0.5f, 8.7f), new Vector2(width, 18f), -150, new Color(0.40f, 0.34f, 0.39f));
        }
        for (float x = 0f; x < length; x += 8f)
        {
            float width = Mathf.Min(8.05f, length - x + .05f);
            Visual(architecture, "Stone_Floor", floor, new Vector3(x + width * .5f, -.5f), new Vector2(width, 1f), -10, new Color(.90f, .85f, .88f));
        }
        var ground = Child(architecture, "Solid_Floor_Collider", new Vector3(length * .5f, -.5f));
        ground.gameObject.layer = floorLayer;
        ground.gameObject.AddComponent<BoxCollider2D>().size = new Vector2(length, 1f);
        float stepRise = 1.2f;
        if (movement != null)
        {
            float jump = new SerializedObject(movement).FindProperty("jumpForce").floatValue;
            float gravity = Mathf.Abs(Physics2D.gravity.y * player.gravityScale);
            if (gravity > .01f) stepRise = Mathf.Clamp(jump * jump / (2f * gravity) * .65f, .35f, 1.2f);
        }
        var terrain = new List<TerrainSpan>();
        AddStairRoute(terrain, Mathf.Round(length * .23f / 6f) * 6f, stepRise);
        AddStairRoute(terrain, Mathf.Round(length * .62f / 6f) * 6f, stepRise);
        foreach (var span in terrain)
        {
            var block = Child(architecture, "Raised_Masonry", new Vector3((span.left + span.right) * .5f, span.top * .5f));
            block.gameObject.layer = floorLayer;
            block.gameObject.AddComponent<BoxCollider2D>().size = new Vector2(span.right - span.left, span.top);
            for (float y = 0f; y < span.top; y += .8f)
            {
                float height = Mathf.Min(.8f, span.top - y);
                Visual(architecture, "Masonry_Face", floor, new Vector3((span.left + span.right) * .5f, y + height * .5f), new Vector2(span.right - span.left, height), -8, new Color(.78f, .74f, .76f));
            }
        }
        var covers = new List<InfernalCover2D>();
        int i = 0;
        for (float x = 28f; x < length - 7f; x += coverSpacing)
        {
            float baseY = SurfaceAt(terrain, x);
            float height = 4.4f + (i % 3) * .25f;
            var cover = Child(coverGroup, "Cover_" + (++i).ToString("00"), new Vector3(x, baseY));
            var area = cover.gameObject.AddComponent<BoxCollider2D>();
            area.isTrigger = true; area.size = new Vector2(4.1f, height + .4f); area.offset = new Vector2(0f, height * .5f - .3f);
            var shelter = cover.gameObject.AddComponent<InfernalCover2D>(); shelter.safeArea = area; covers.Add(shelter);
            var drawing = Visual(cover, "Rock_Visual", rock, new Vector3(0f, height * .5f), new Vector2(6.1f, height), 25, new Color(.70f, .65f, .70f));
            drawing.flipX = i % 2 == 0;
            Visual(cover, "Safe_Floor_Mark", circle, new Vector3(0f, .06f), new Vector2(3.8f, .12f), 26, new Color(.28f, .52f, .44f, .45f));
            if (candles != null && i % 3 == 1) Visual(props, "Dying_Candles", candles, new Vector3(x - 3.25f, baseY + .65f), new Vector2(.7f, 1.3f), 5, new Color(.5f, .28f, .16f));
        }
        for (float x = 2f; x < length; x += 13f)
        {
            Visual(backgrounds, "Iron_Bar", white, new Vector3(x, 8f), new Vector2(.18f, 16f), -60, new Color(.025f, .023f, .03f, .9f));
            for (int j = 0; j < 3; j++) Visual(backgrounds, "Chain_Link", circle, new Vector3(x + 1f, 13f - j * .7f), new Vector2(.20f, .55f), -70, new Color(.12f, .10f, .12f, .7f));
        }
        for (float x = 0f; x < length; x += 16f)
        {
            var mist = Visual(props, "Low_Mist", circle, new Vector3(x + 5f, .6f), new Vector2(14f, 1.6f), 30, new Color(.20f, .17f, .23f, .10f));
            mist.gameObject.AddComponent<InfernalFogDrift2D>().phase = x;
        }
        var fullBody = Visual(watcher, "Cyclops_Full_Body", giant, Vector3.zero, new Vector2(9f, 13.5f), -100, new Color(.68f, .58f, .62f));
        fullBody.gameObject.AddComponent<InfernalGiantPuppet2D>();
        var eye = Child(watcher, "Eye_Anchor", new Vector3(0f, 5.2f));
        var pupil = Visual(eye, "Moving_Eye_Light", circle, Vector3.zero, new Vector2(.20f, .28f), -90, Color.red);
        var closedLid = Visual(eye, "Closed_Eyelid", PrimitiveEllipse(), Vector3.zero, new Vector2(1.20f, .45f), -88, new Color(.10f, .075f, .083f));
        var charging = Visual(eye, "Charging_Eye_Rim", circle, new Vector3(0f, 0f), new Vector2(1.40f, .12f), -87, new Color(1f, .55f, .15f, .65f));
        var hand = Visual(fx, "Crushing_Fist", fist, new Vector3(14f, 26f), new Vector2(13f, 14f), 60, Color.white); hand.enabled = false;
        var flash = Visual(fx, "Impact_Flash", circle, Vector3.zero, new Vector2(9f, 3f), 70, new Color(.65f, .32f, .16f, .7f)); flash.enabled = false;
        var spot = Visual(fx, "Gaze_Ground_Light", circle, Vector3.zero, new Vector2(2.2f, .25f), 35, Color.red); spot.enabled = false;
        var entry = retainedEntry != null ? retainedEntry : Child(markers, "EntrySpawnPoint", new Vector3(2f, 1.8f));
        if (retainedEntry != null) { Undo.SetTransformParent(entry, markers, "Restore entrance marker"); entry.localPosition = new Vector3(2f, 1.8f); }
        var exit = retainedExit != null ? retainedExit : Child(markers, "ExitPoint", new Vector3(length - 2f, 1.8f));
        if (retainedExit != null) { Undo.SetTransformParent(exit, markers, "Restore exit marker"); exit.localPosition = new Vector3(length - 2f, 1.8f); }
        var zone = root.GetComponent<InfernalGazeZone2D>();
        if (zone == null) zone = root.AddComponent<InfernalGazeZone2D>();
        zone.restSeconds = 4f; zone.warningSeconds = 3f; zone.searchSeconds = 2.5f; zone.gazeHalfWidth = 1.1f;
        zone.player = player; zone.playerHealth = health; zone.playerCollider = body;
        ConfigureNoise(zone);
        zone.safeEntranceLength = 22f; zone.length = length; zone.covers = covers.ToArray(); zone.giant = watcher;
        zone.eyeAnchor = eye; zone.eyeGlow = pupil; zone.eyeLid = closedLid; zone.chargeGlow = charging; zone.fist = hand; zone.impactFlash = flash; zone.groundSpot = spot;
        zone.entranceSpawn = entry; zone.saveEntranceCheckpoint = checkpoint;
        if (zone.audioSource == null) zone.audioSource = root.GetComponent<AudioSource>();
        if (zone.audioSource == null) zone.audioSource = root.AddComponent<AudioSource>(); zone.audioSource.playOnAwake = false; zone.audioSource.spatialBlend = 0f;
        var controls = new List<MonoBehaviour>();
        foreach (var control in player.GetComponentsInChildren<MonoBehaviour>(true))
            if (control is PlayerMovement || control is PlayerAttack || control is PlayerDash || control is PlayerParalysisCast) controls.Add(control);
        zone.controlsToDisable = controls.ToArray();
        var presentation = root.GetComponent<InfernalStealthUI2D>();
        if (presentation == null) presentation = root.AddComponent<InfernalStealthUI2D>();
        presentation.zone = zone; presentation.font = uiFont; presentation.portrait = npc; zone.ui = presentation;
        var refuge = Child(root.transform, "00_Safe_Prisoner_Refuge", Vector3.zero);
        for (int cell = 0; cell < 3; cell++)
        {
            float cx = 4f + cell * 6f;
            Visual(refuge, "Broken_Cell_Lintel", floor, new Vector3(cx, 5.7f), new Vector2(4.8f, .5f), -40, new Color(.22f, .18f, .21f));
            for (int bar = 0; bar < 4; bar++)
                Visual(refuge, "Rusty_Prison_Bar", white, new Vector3(cx - 1.5f + bar, 4.2f), new Vector2(.12f, 3f + (bar % 2) * .4f), -35, new Color(.055f, .04f, .05f));
            Visual(refuge, "Old_Blood_Stain", circle, new Vector3(cx + 1f, .04f), new Vector2(3.2f, .16f), -5, new Color(.22f, .025f, .035f, .6f));
            if (candles != null) Visual(refuge, "Refuge_Candles", candles, new Vector3(cx - 2f, .7f), new Vector2(.8f, 1.4f), 4, new Color(.78f, .42f, .21f));
        }
        var prisoner = Child(refuge, "Timid_Demon_Prisoner", new Vector3(10f, .05f));
        var prisonerArt = Visual(prisoner, "Prisoner_Visual", npc, new Vector3(0f, .95f), new Vector2(1.45f, 1.9f), 8, Color.white);
        var talk = prisoner.gameObject.AddComponent<InfernalTimidNpc2D>();
        talk.player = player; talk.health = health; talk.ui = presentation; talk.visual = prisonerArt.transform; talk.controls = controls.ToArray(); talk.playerAnimator = ResolvePlayerAnimator(player);
        if (roomCamera)
        {
            var cameraObject = Child(root.transform, "Optional_Room_Camera", new Vector3(12f, 5f, -10f));
            var camera = cameraObject.gameObject.AddComponent<Camera>();
            camera.orthographic = true; camera.orthographicSize = 8.5f;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.018f, .014f, .024f);
            camera.depth = Camera.main != null ? Camera.main.depth + 20f : 20f;
            camera.enabled = false;
            var follow = root.GetComponent<InfernalRoomCamera2D>();
            if (follow == null) follow = root.AddComponent<InfernalRoomCamera2D>(); follow.player = player; follow.roomCamera = camera; follow.roomLength = length; follow.height = 6f;
        }
        if (!roomCamera && root.GetComponent<InfernalRoomCamera2D>() != null) Undo.DestroyObjectImmediate(root.GetComponent<InfernalRoomCamera2D>());
        if (movePlayer)
        {
            Undo.RecordObject(player.transform, "Move Player to stealth entry");
            Undo.RecordObject(player, "Move Player body");
            Vector3 destination = entry.position;
            destination.y = root.transform.position.y + .08f + (player.transform.position.y - body.bounds.min.y);
            destination.z = player.transform.position.z;
            player.transform.position = destination; player.position = destination;
            entry.position = new Vector3(destination.x, destination.y, 0f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(player.transform);
        }
        else
        {
            float feetOffset = player.transform.position.y - body.bounds.min.y;
            entry.localPosition = new Vector3(2f, .08f + feetOffset);
        }
        replaceTarget = zone;
        Selection.activeGameObject = root;
        EditorUtility.SetDirty(zone);
        EditorSceneManager.MarkSceneDirty(root.scene);
        Undo.CollapseUndoOperations(undo);
        SceneView.lastActiveSceneView?.Frame(new Bounds(origin + new Vector2(14f, 6f), new Vector3(30f, 20f, 1f)), false);
        EditorUtility.DisplayDialog("Infernal Watcher", "Created V2: safe NPC refuge, noise and elevated paths. Save Ctrl+S. Connect its entrance/exit to your level. Select the root to tune search timing. Ctrl+Z removes the created group.", "OK");
    }
    [MenuItem("Tools/Infernal Watcher/Repair Selected Corridor")]
    private static void RepairSelected()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { EditorUtility.DisplayDialog("Infernal Watcher", "Exit Play Mode first.", "OK"); return; }
        var selected = Selection.activeGameObject;
        var zone = selected != null ? selected.GetComponentInParent<InfernalGazeZone2D>() : null;
        if (zone == null || zone.player == null || EditorUtility.IsPersistent(zone))
        { EditorUtility.DisplayDialog("Infernal Watcher", "Select the existing InfernalWatcher corridor in Hierarchy.", "OK"); return; }
        Sprite trimmed = TrimmedFloorAsset();
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/Prison_Floor.png");
        Undo.IncrementCurrentGroup(); int undo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Repair watcher floor, noise and dialogue");
        int repaired = 0;
        foreach (var r in zone.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (r.sprite == null || r.sprite.texture != texture) continue;
            Undo.RecordObject(r, "Repair stone sprite"); Undo.RecordObject(r.transform, "Preserve stone geometry size");
            Vector2 size = new Vector2(r.sprite.bounds.size.x * r.transform.localScale.x, r.sprite.bounds.size.y * r.transform.localScale.y);
            r.sprite = trimmed;
            r.transform.localScale = new Vector3(size.x / trimmed.bounds.size.x, size.y / trimmed.bounds.size.y, r.transform.localScale.z);
            if (r.name.StartsWith("Stone_Floor")) r.color = new Color(.90f, .85f, .88f);
            if (r.name.StartsWith("Masonry_Face")) r.color = new Color(.78f, .74f, .76f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            PrefabUtility.RecordPrefabInstancePropertyModifications(r.transform);
            repaired++;
        }
        Undo.RecordObject(zone, "Configure reliable running noise");
        ConfigureNoise(zone);
        foreach (var npc in zone.GetComponentsInChildren<InfernalTimidNpc2D>(true))
        {
            Undo.RecordObject(npc, "Connect NPC idle animator");
            npc.playerAnimator = zone.playerAnimator;
            npc.talkIdleState = "Base Layer.MVP_Idle";
            PrefabUtility.RecordPrefabInstancePropertyModifications(npc);
        }
        var ui = zone.GetComponent<InfernalStealthUI2D>();
        if (ui != null)
        { Undo.RecordObject(ui, "Dock noise HUD at bottom right"); ui.hudBottomRightMargin = new Vector2(24f, 24f); }
        EditorUtility.SetDirty(zone);
        PrefabUtility.RecordPrefabInstancePropertyModifications(zone);
        EditorSceneManager.MarkSceneDirty(zone.gameObject.scene);
        AssetDatabase.SaveAssets(); Undo.CollapseUndoOperations(undo);
        EditorUtility.DisplayDialog("Infernal Watcher", "Repaired " + repaired + " stone sprites in place. HUD is now bottom right; NPC enters Idle; noise counts in the safe area without waking the giant. Save Ctrl+S and test. No corridor rebuild required.", "OK");
    }
    private static Animator ResolvePlayerAnimator(Rigidbody2D target)
    {
        if (target == null) return null;
        var move = target.GetComponent<PlayerMovement>();
        if (move != null)
        {
            var field = new SerializedObject(move).FindProperty("animator");
            if (field != null && field.objectReferenceValue is Animator assigned) return assigned;
        }
        return target.GetComponentInChildren<Animator>(true);
    }
    private static void ConfigureNoise(InfernalGazeZone2D zone)
    {
        zone.playerAnimator = ResolvePlayerAnimator(zone.player);
        var move = zone.player != null ? zone.player.GetComponent<PlayerMovement>() : null;
        if (move == null) { zone.noiseGroundLayers = LayerMask.GetMask("Ground"); return; }
        var data = new SerializedObject(move);
        zone.noiseGroundLayers = data.FindProperty("groundLayer").intValue;
        float walk = data.FindProperty("moveSpeed").floatValue;
        float run = data.FindProperty("runSpeed").floatValue;
        zone.runningSpeedThreshold = run > walk + .2f ? (walk + run) * .5f : Mathf.Max(.5f, run * 1.1f);
    }
    private static Sprite TrimmedFloorAsset()
    {
        const string targetPath = Root + "/Art/Prison_Floor_Visible.asset";
        var cached = AssetDatabase.LoadAssetAtPath<Sprite>(targetPath);
        if (cached != null) return cached;
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/Prison_Floor.png");
        if (texture == null) throw new System.InvalidOperationException("Missing Prison_Floor.png. Copy the complete kit.");
        // Verified opaque stone band in the supplied 2172x724 PNG: x=28, y=270
        // from Unity's bottom-left origin, width=2116, height=173. Scaling by
        // texture size also supports importer downsampling. Original PNG is unchanged.
        var rect = new Rect(texture.width * (28f / 2172f), texture.height * (270f / 724f),
            texture.width * (2116f / 2172f), texture.height * (173f / 724f));
        var sprite = Sprite.Create(texture, rect, new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);
        sprite.name = "Prison_Floor_Visible";
        AssetDatabase.CreateAsset(sprite, targetPath);
        return sprite;
    }
    private struct TerrainSpan { public float left, right, top; }
    private static void AddStairRoute(List<TerrainSpan> spans, float start, float rise)
    {
        for (int i = 0; i < 3; i++) spans.Add(new TerrainSpan { left = start + i * 6f, right = start + (i + 1) * 6f, top = rise * (i + 1) });
        spans.Add(new TerrainSpan { left = start + 18f, right = start + 36f, top = rise * 4f });
        for (int i = 0; i < 3; i++) spans.Add(new TerrainSpan { left = start + 36f + i * 6f, right = start + 42f + i * 6f, top = rise * (3 - i) });
    }
    private static float SurfaceAt(List<TerrainSpan> terrain, float x)
    {
        float height = 0f;
        foreach (var span in terrain) if (x >= span.left && x <= span.right) height = Mathf.Max(height, span.top);
        return height;
    }
    private static Sprite PrimitiveEllipse()
    {
        string path = Root + "/Art/Watcher_Eyelid.png";
        if (!System.IO.File.Exists(path))
        {
            var t = new Texture2D(128, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++) for (int x = 0; x < 128; x++)
            {
                float distance = new Vector2((x + .5f - 64f) / 64f, (y + .5f - 32f) / 32f).magnitude;
                t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01((1f - distance) * 32f)));
            }
            t.Apply(); System.IO.File.WriteAllBytes(path, t.EncodeToPNG()); DestroyImmediate(t); AssetDatabase.ImportAsset(path);
        }
        return Import("Watcher_Eyelid.png");
    }
    private static Transform Child(Transform parent, string name, Vector3 position)
    { var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = position; return go.transform; }
    private SpriteRenderer Visual(Transform parent, string name, Sprite sprite, Vector3 position, Vector2 size, int order, Color color)
    {
        var t = Child(parent, name, position);
        var r = t.gameObject.AddComponent<SpriteRenderer>(); r.sprite = sprite; r.sharedMaterial = unlit;
        r.sortingLayerID = sortLayer; r.sortingOrder = Mathf.Clamp(sortOrder + order, -32768, 32767); r.color = color;
        t.localScale = new Vector3(size.x / sprite.bounds.size.x, size.y / sprite.bounds.size.y, 1f);
        return r;
    }
    private void EnsureSharedArt()
    {
        string materialPath = Root + "/Art/Watcher_Unlit.mat";
        unlit = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (unlit == null)
        { unlit = new Material(Shader.Find("Sprites/Default")); AssetDatabase.CreateAsset(unlit, materialPath); }
        white = Primitive("Watcher_White", false); circle = Primitive("Watcher_Soft_Circle", true);
    }
    private static Sprite Primitive(string name, bool soft)
    {
        string path = Root + "/Art/" + name + ".png";
        if (!System.IO.File.Exists(path))
        {
            var texture = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
            {
                float radius = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(32f, 32f)) / 32f;
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, soft ? Mathf.Pow(Mathf.Clamp01(1f - radius), 1.5f) : 1f));
            }
            texture.Apply(); System.IO.File.WriteAllBytes(path, texture.EncodeToPNG()); DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
        }
        return Import(name + ".png");
    }
}
#endif
