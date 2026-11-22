#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed class PrisonColiseumBuilder : EditorWindow
{
    [SerializeField] private Rigidbody2D player;
    [SerializeField] private GameObject esbirro, llorona, soul;
    [SerializeField] private DoorPassage existingEntrance;
    [SerializeField] private Transform nextDestination;
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private Vector2 origin = new Vector2(1200f, 0f);
    [SerializeField] private float duration = 120f;
    [SerializeField] private int groundLayer;
    [SerializeField] private bool testHere;
    [SerializeField] private Texture2D backgroundImage, jailerImage, stoneImage;
    private Vector2 scroll;
    private Sprite background, jailer, stone, white;
    private Material material;
    private string rootPath;
    [MenuItem("Tools/Prison Coliseum/Create Survival Coliseum")]
    private static void Open() { GetWindow<PrisonColiseumBuilder>("Prison Coliseum"); }
    private void OnEnable()
    {
        minSize = new Vector2(510f, 580f);
        FindImages();
        if (groundLayer == 0 && LayerMask.NameToLayer("Ground") >= 0) groundLayer = LayerMask.NameToLayer("Ground");
        if (Selection.activeGameObject != null)
        {
            var body = Selection.activeGameObject.GetComponent<Rigidbody2D>();
            if (body != null && body.GetComponent<PlayerMovement>() != null) player = body;
        }
        if (font == null) font = TMP_Settings.defaultFontAsset;
    }
    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.LabelField("Timed prison coliseum", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Creates a NEW room in unused space in the current scene. Existing rooms and enemy prefabs are not replaced. Assign your working enemy variants and soul prefab.", MessageType.Info);
        player = (Rigidbody2D)EditorGUILayout.ObjectField("Player", player, typeof(Rigidbody2D), true);
        esbirro = (GameObject)EditorGUILayout.ObjectField("Esbirro Prefab / Template", esbirro, typeof(GameObject), true);
        llorona = (GameObject)EditorGUILayout.ObjectField("Llorona Prefab / Template", llorona, typeof(GameObject), true);
        soul = (GameObject)EditorGUILayout.ObjectField("Llorona Soul Prefab", soul, typeof(GameObject), false);
        font = (TMP_FontAsset)EditorGUILayout.ObjectField("UI Font", font, typeof(TMP_FontAsset), false);
        EditorGUILayout.Space(); EditorGUILayout.LabelField("Artwork - assign manually if needed", EditorStyles.boldLabel);
        backgroundImage = (Texture2D)EditorGUILayout.ObjectField("Background Image", backgroundImage, typeof(Texture2D), false, GUILayout.Height(22f));
        jailerImage = (Texture2D)EditorGUILayout.ObjectField("Jailer Image", jailerImage, typeof(Texture2D), false, GUILayout.Height(22f));
        stoneImage = (Texture2D)EditorGUILayout.ObjectField("Stone Image", stoneImage, typeof(Texture2D), false, GUILayout.Height(22f));
        if (GUILayout.Button("FIND IMAGES IN ASSETS")) FindImages();
        if (backgroundImage == null || jailerImage == null || stoneImage == null)
            EditorGUILayout.HelpBox("Assign Coliseum_Background.png, Prison_Jailer.png and Prison_Stone.png from Project. Any folder inside Assets is supported.", MessageType.Warning);
        origin = EditorGUILayout.Vector2Field("Room Origin", origin);
        groundLayer = EditorGUILayout.LayerField("Floor And Platform Layer", groundLayer);
        duration = EditorGUILayout.FloatField("Survival Seconds", duration);
        testHere = EditorGUILayout.Toggle("Move Player For Testing", testHere);
        EditorGUILayout.Space(); EditorGUILayout.LabelField("Door connections", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        existingEntrance = (DoorPassage)EditorGUILayout.ObjectField("Existing Entrance Door", existingEntrance, typeof(DoorPassage), true);
        if (EditorGUI.EndChangeCheck() && existingEntrance != null && nextDestination == null)
            nextDestination = new SerializedObject(existingEntrance).FindProperty("destination").objectReferenceValue as Transform;
        nextDestination = (Transform)EditorGUILayout.ObjectField("Exit Destination", nextDestination, typeof(Transform), true);
        EditorGUILayout.HelpBox("To insert BEFORE the giant: Existing Entrance Door = the current door leading to the giant. Exit Destination = the giant's EntrySpawnPoint. Leave Existing Entrance Door empty if you will connect it manually.", MessageType.None);
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            if (GUILayout.Button("CREATE COLISEUM", GUILayout.Height(44f))) Build();
        EditorGUILayout.EndScrollView();
    }
    private bool Validate()
    {
        if (player == null || player.GetComponent<Health>() == null || player.GetComponent<PlayerMovement>() == null)
        { Message("Assign your scene Player with Health and PlayerMovement."); return false; }
        foreach (var enemy in new[] { esbirro, llorona })
            if (enemy == null || enemy.GetComponent<Health>() == null || enemy.GetComponent<CapsuleCollider2D>() == null || enemy.GetComponent<Rigidbody2D>() == null)
            { Message("Both enemy roots need Health, Rigidbody2D and CapsuleCollider2D. Select the complete working prefab/scene enemy, not just Visual."); return false; }
        if (esbirro.GetComponent<EnemyPatrol>() == null || llorona.GetComponent<LloronaPatrol>() == null)
        { Message("Assign Esbirro with EnemyPatrol and Llorona with LloronaPatrol on their roots."); return false; }
        foreach (var enemy in new[] { esbirro, llorona })
            if (Physics2D.GetIgnoreLayerCollision(enemy.layer, groundLayer))
            { Message("The selected floor layer cannot collide with one of the enemy layers. Choose a compatible layer."); return false; }
        if (soul == null || soul.GetComponentInChildren<SpecialSoul>(true) == null)
        { Message("Assign the existing soul prefab with SpecialSoul. Every defeated arena Llorona will drop exactly one of this prefab."); return false; }
        if (font == null || nextDestination == null || !nextDestination.gameObject.scene.IsValid())
        { Message("Assign UI Font and a scene Exit Destination, for example the giant's EntrySpawnPoint."); return false; }
        if (existingEntrance != null && existingEntrance.gameObject.scene != player.gameObject.scene)
        { Message("Existing Entrance Door must be in the same scene as Player."); return false; }
        if (Physics2D.GetIgnoreLayerCollision(player.gameObject.layer, groundLayer))
        { Message("The selected floor layer cannot collide with Player in Physics 2D settings."); return false; }
        var move = new SerializedObject(player.GetComponent<PlayerMovement>());
        var mask = move.FindProperty("groundLayer");
        if (mask != null && (mask.intValue & (1 << groundLayer)) == 0)
        { Message("Choose a floor layer already included in PlayerMovement > Ground Layer."); return false; }
        if (player.gameObject.scene.path == "")
        { Message("Save your scene before building, then run the Tool again."); return false; }
        foreach (var room in FindObjectsByType<PrisonColiseum2D>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (Mathf.Abs(room.transform.position.y - origin.y) < 25f && origin.x < room.transform.position.x + room.roomLength && origin.x + 100f > room.transform.position.x)
            { Message("Another coliseum already occupies that space. Choose another Room Origin, or remove the previous test room with Undo."); return false; }
        return true;
    }
    private void Build()
    {
        if (!Validate()) return;
        FindImages();
        background = ImportTexture(backgroundImage, "Background Image");
        jailer = ImportTexture(jailerImage, "Jailer Image");
        var rawStone = ImportTexture(stoneImage, "Stone Image");
        if (background == null || jailer == null || rawStone == null) return;
        rootPath = "Assets/PrisonColiseumGenerated";
        if (!AssetDatabase.IsValidFolder(rootPath)) AssetDatabase.CreateFolder("Assets", "PrisonColiseumGenerated");
        if (!AssetDatabase.IsValidFolder(rootPath + "/Art")) AssetDatabase.CreateFolder(rootPath, "Art");
        EnsureAssets(rawStone);
        string scenePath = player.gameObject.scene.path;
        string backup = "Temp/restore/PrisonColiseum/" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
        Directory.CreateDirectory(backup); File.Copy(scenePath, Path.Combine(backup, Path.GetFileName(scenePath)), true);
        Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Create Prison Coliseum");
        var root = new GameObject("PrisonColiseum_Survival"); Undo.RegisterCreatedObjectUndo(root, "Create survival coliseum");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, player.gameObject.scene);
        root.transform.position = origin;
        var arena = root.AddComponent<PrisonColiseum2D>(); arena.player = player; arena.playerHealth = player.GetComponent<Health>();
        foreach (var c in player.GetComponents<Collider2D>()) if (!c.isTrigger) { arena.playerCollider = c; break; }
        arena.survivalSeconds = Mathf.Max(10f, duration);
        var lockPlayer = root.AddComponent<ColiseumPlayerLock2D>(); lockPlayer.player = player; lockPlayer.health = arena.playerHealth; lockPlayer.animator = ResolveAnimator(); arena.playerLock = lockPlayer;
        var ui = root.AddComponent<ColiseumPresentation2D>(); ui.arena = arena; ui.font = font; ui.jailerPortrait = jailer; arena.ui = ui;
        var back = Child(root.transform, "01_Background", Vector3.zero);
        Visual(back, "PrisonColiseumBackdrop", background, new Vector3(50f, 14f), new Vector2(100f, 100f * background.bounds.size.y / background.bounds.size.x), -120, new Color(.68f, .70f, .77f));
        var ground = Child(root.transform, "02_PermanentFloor", new Vector3(50f, -2.5f)); ground.gameObject.layer = groundLayer;
        var floorCollider = ground.gameObject.AddComponent<BoxCollider2D>(); floorCollider.size = new Vector2(100f, 5f);
        for (int row = 0; row < 5; row++) for (int col = 0; col < 10; col++)
            Visual(ground, "StoneBlock", stone, new Vector3(-45f + col * 10f, 1.9f - row * 1.2f), new Vector2(10f, 1.2f), 1, new Color(.59f, .56f, .58f));
        var structures = Child(root.transform, "03_PlatformsAndGates", Vector3.zero);
        // Step height is derived from THIS player's actual upward launch and gravity.
        var movement = new SerializedObject(player.GetComponent<PlayerMovement>());
        float jump = movement.FindProperty("jumpForce") != null ? movement.FindProperty("jumpForce").floatValue : 10f;
        float gravity = Mathf.Abs(Physics2D.gravity.y * player.gravityScale);
        float apex = gravity > .01f ? jump * jump / (2f * gravity) : 3f;
        float step = Mathf.Clamp(apex * .50f, .10f, 1.6f);
        Platform(structures, "LeftLowerPlatform", 34f, step, 18f);
        Platform(structures, "RightLowerPlatform", 66f, step, 18f);
        Platform(structures, "CentreUpperPlatform", 50f, step * 2f, 16f);
        arena.leftGate = Gate(structures, "LeftLockingGate", 16f, out Transform leftVisual); arena.leftGateVisual = leftVisual;
        arena.rightGate = Gate(structures, "RightLockingGate", 84f, out Transform rightVisual); arena.rightGateVisual = rightVisual;
        Wall(structures, "LeftBoundary", -.5f); Wall(structures, "RightBoundary", 100.5f);
        var npc = Child(root.transform, "04_JailerBalcony", Vector3.zero);
        Visual(npc, "Balcony", stone, new Vector3(50f, 9.3f), new Vector2(29f, .6f), -20, new Color(.53f, .48f, .49f));
        Visual(npc, "BalconyFascia", stone, new Vector3(50f, 8.8f), new Vector2(29f, .4f), -22, new Color(.25f, .23f, .28f));
        var guard = Visual(npc, "Jailer", jailer, new Vector3(50f, 11.35f), new Vector2(3.1f, 4f), -15, Color.white);
        arena.jailer = guard.transform; arena.jailerSprite = guard;
        for (int i = 0; i < 23; i++) Visual(npc, "BalconyRail", white, new Vector3(36f + i * 1.25f, 9.95f), new Vector2(.07f, 1.0f), -10, new Color(.12f, .10f, .13f));
        Visual(npc, "BalconyHandrail", white, new Vector3(50f, 10.48f), new Vector2(29f, .12f), -10, new Color(.18f, .14f, .16f));
        DoorFrame(npc, "JailerEscapeDoor", 62f, 9.6f, .7f);
        arena.jailerEscape = Child(npc, "JailerEscapePoint", new Vector3(62f, 11.35f));
        var marks = Child(root.transform, "05_Markers", Vector3.zero);
        float feet = arena.playerCollider != null ? player.transform.position.y - arena.playerCollider.bounds.min.y : 1f;
        arena.entranceSpawn = Child(marks, "EntrySpawnPoint", new Vector3(5f, feet + .08f));
        arena.exitSpawn = Child(marks, "ExitSpawnPoint", new Vector3(94f, feet + .08f));
        var templateRoot = Child(root.transform, "06_PrivateEnemyTemplates", Vector3.zero); templateRoot.gameObject.SetActive(false);
        arena.enemyContainer = Child(root.transform, "07_RuntimeEnemies", Vector3.zero);
        arena.projectileContainer = Child(root.transform, "08_RuntimeProjectiles", Vector3.zero);
        arena.soulContainer = Child(root.transform, "09_RuntimeSouls", Vector3.zero);
        var lanes = new List<PrisonColiseum2D.SpawnLane>();
        AddLane(arena, lanes, marks, templateRoot, "Ground", 24f, 76f, .04f);
        AddLane(arena, lanes, marks, templateRoot, "LeftPlatform", 26f, 42f, step + .04f);
        AddLane(arena, lanes, marks, templateRoot, "RightPlatform", 58f, 74f, step + .04f);
        AddLane(arena, lanes, marks, templateRoot, "UpperPlatform", 43f, 57f, step * 2f + .04f);
        arena.lanes = lanes.ToArray();
        var cameraObject = Child(root.transform, "10_RoomCamera", new Vector3(12f, 6.2f, -10f));
        var camera = cameraObject.gameObject.AddComponent<Camera>(); camera.orthographic = true; camera.orthographicSize = 8.5f;
        camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.015f, .019f, .029f);
        camera.depth = Camera.main != null ? Camera.main.depth + 30f : 30f; camera.enabled = false;
        var follow = root.AddComponent<ColiseumRoomCamera2D>(); follow.arena = arena; follow.roomCamera = camera;
        var doors = Child(root.transform, "11_Doors", Vector3.zero);
        DoorFrame(doors, "ArrivalDoor", 3f, 0f, 1f);
        DoorFrame(doors, "ExitDoor", 97f, 0f, 1f);
        var exit = Child(doors, "ExitInteraction", new Vector3(97f, 2f));
        var passage = exit.gameObject.AddComponent<ColiseumExitDoor2D>(); passage.arena = arena; passage.destination = nextDestination;
        var hintObject = new GameObject("ExitDoorHint", typeof(TextMeshPro)); hintObject.transform.SetParent(exit, false); hintObject.transform.localPosition = new Vector3(0f, 3.1f);
        var hint = hintObject.GetComponent<TextMeshPro>(); hint.font = font; hint.fontSize = 4f; hint.alignment = TextAlignmentOptions.Center; hint.text = "[E] ENTRAR"; hint.color = new Color(.91f, .80f, .60f); hint.rectTransform.sizeDelta = new Vector2(14f, 2f);
        hint.GetComponent<MeshRenderer>().sortingOrder = 100; var psr = lockPlayer.animator != null ? lockPlayer.animator.GetComponentInChildren<SpriteRenderer>(true) : null; if (psr != null) hint.GetComponent<MeshRenderer>().sortingLayerID = psr.sortingLayerID; passage.hint = hint; hintObject.SetActive(false);
        if (existingEntrance != null)
        {
            Undo.RecordObject(existingEntrance, "Redirect entrance through coliseum");
            var source = new SerializedObject(existingEntrance);
            source.FindProperty("destination").objectReferenceValue = arena.entranceSpawn;
            source.FindProperty("useFixedCameraAfterTravel").boolValue = false;
            source.ApplyModifiedProperties(); PrefabUtility.RecordPrefabInstancePropertyModifications(existingEntrance);
        }
        if (testHere)
        { Undo.RecordObject(player.transform, "Move Player for coliseum testing"); Undo.RecordObject(player, "Move Player body"); player.transform.position = arena.entranceSpawn.position; player.position = arena.entranceSpawn.position; }
        ColiseumRepairTool.Configure(arena);
        EditorSceneManager.MarkSceneDirty(root.scene); AssetDatabase.SaveAssets();
        Selection.activeGameObject = root; Undo.CollapseUndoOperations(group);
        Message("Created coliseum. Save Ctrl+S. Walk to the CENTRE to start dialogue. E/Enter advances. Survival is timed; no kill quota. Exit opens after the jailer escapes. Test enemy AI, souls, death/retry and door links in Play Mode.");
    }
    private void AddLane(PrisonColiseum2D arena, List<PrisonColiseum2D.SpawnLane> lanes, Transform marks, Transform templates, string name, float left, float right, float y)
    {
        var a = Child(marks, name + "LeftSpawn", new Vector3(left, y));
        var b = Child(marks, name + "RightSpawn", new Vector3(right, y));
        var lane = new PrisonColiseum2D.SpawnLane { left = a, right = b };
        lane.leftWarning = Visual(a, "SpawnWarning", white, new Vector3(0f, .08f), new Vector2(1.4f, .14f), 12, new Color(.91f, .37f, .20f)); lane.leftWarning.enabled = false;
        lane.rightWarning = Visual(b, "SpawnWarning", white, new Vector3(0f, .08f), new Vector2(1.4f, .14f), 12, new Color(.91f, .37f, .20f)); lane.rightWarning.enabled = false;
        lane.leftEsbirro = Template(esbirro, templates, arena, a, b, true, false, name + "_LeftEsbirro");
        lane.rightEsbirro = Template(esbirro, templates, arena, a, b, false, false, name + "_RightEsbirro");
        lane.leftLlorona = Template(llorona, templates, arena, a, b, true, true, name + "_LeftLlorona");
        lane.rightLlorona = Template(llorona, templates, arena, a, b, false, true, name + "_RightLlorona"); lanes.Add(lane);
    }
    private GameObject Template(GameObject source, Transform parent, PrisonColiseum2D arena, Transform left, Transform right, bool fromLeft, bool isLlorona, string name)
    {
        return CreateEnemyTemplate(source, parent, arena, left, right, fromLeft, isLlorona, name, player, groundLayer, soul);
    }
    public static GameObject CreateEnemyTemplate(GameObject source, Transform parent, PrisonColiseum2D arena, Transform left, Transform right, bool fromLeft, bool isLlorona, string name, Rigidbody2D player, int groundLayer, GameObject soul)
    {
        GameObject clone = PrefabUtility.IsPartOfPrefabAsset(source) ? (GameObject)PrefabUtility.InstantiatePrefab(source, parent) : Object.Instantiate(source, parent);
        Undo.RegisterCreatedObjectUndo(clone, "Create private enemy template");
        if (PrefabUtility.IsAnyPrefabInstanceRoot(clone)) PrefabUtility.UnpackPrefabInstance(clone, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        clone.name = name; clone.transform.localScale = source.transform.lossyScale; clone.transform.localPosition = Vector3.zero; clone.transform.localRotation = Quaternion.identity; clone.SetActive(true);
        MonoBehaviour patrol = isLlorona ? (MonoBehaviour)clone.GetComponent<LloronaPatrol>() : clone.GetComponent<EnemyPatrol>();
        var so = new SerializedObject(patrol);
        Set(so, "player", player.transform); Set(so, "patrolLeft", left); Set(so, "patrolRight", right);
        var dir = so.FindProperty("startDirection"); if (dir != null) dir.intValue = fromLeft ? 1 : -1;
        var mask = so.FindProperty("groundLayer"); if (mask != null) mask.intValue |= 1 << groundLayer;
        var detection = so.FindProperty("detectionRange"); if (detection != null) detection.floatValue = Mathf.Max(12f, detection.floatValue);
        var tolerance = so.FindProperty("verticalTolerance"); if (tolerance != null) tolerance.floatValue = Mathf.Max(5f, tolerance.floatValue);
        if (isLlorona)
        {
            var waveProperty = so.FindProperty("wavePrefab");
            var original = waveProperty != null ? waveProperty.objectReferenceValue as SonicWave : null;
            if (original != null)
            {
                var wave = Object.Instantiate(original.gameObject, parent); Undo.RegisterCreatedObjectUndo(wave, "Create private wave template"); wave.name = name + "_PrivateSonicWave"; wave.SetActive(true);
                var owned = wave.GetComponent<ColiseumOwnedProjectile2D>(); if (owned == null) owned = wave.AddComponent<ColiseumOwnedProjectile2D>(); owned.arena = arena;
                waveProperty.objectReferenceValue = wave.GetComponent<SonicWave>();
            }
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        foreach (var death in clone.GetComponentsInChildren<EnemyDeathAnimation>(true))
        { var ds = new SerializedObject(death); Set(ds, "specialSoulPrefab", null); ds.ApplyModifiedPropertiesWithoutUndo(); }
        var link = clone.GetComponent<ColiseumEnemyLink2D>(); if (link == null) link = clone.AddComponent<ColiseumEnemyLink2D>();
        link.arena = arena; link.dropsSoul = isLlorona; link.soulPrefab = isLlorona ? soul : null;
        return clone;
    }
    private static void Set(SerializedObject so, string field, Object value) { var p = so.FindProperty(field); if (p != null) p.objectReferenceValue = value; }
    private Animator ResolveAnimator()
    {
        foreach (var c in new MonoBehaviour[] { player.GetComponent<PlayerMovement>(), player.GetComponent<PlayerAttack>() })
        { if (c == null) continue; var p = new SerializedObject(c).FindProperty("animator"); if (p != null && p.objectReferenceValue is Animator a) return a; }
        foreach (var a in player.GetComponentsInChildren<Animator>(true)) if (a.runtimeAnimatorController != null) return a;
        return null;
    }
    private void FindImages()
    {
        if (backgroundImage == null) backgroundImage = FindImage("Coliseum_Background.png");
        if (jailerImage == null) jailerImage = FindImage("Prison_Jailer.png");
        if (stoneImage == null) stoneImage = FindImage("Prison_Stone.png");
    }
    private Texture2D FindImage(string name)
    {
        string script = AssetDatabase.GetAssetPath(MonoScript.FromScriptableObject(this));
        string near = (Path.GetDirectoryName(Path.GetDirectoryName(script)) + "/Art/" + name).Replace('\\', '/');
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(near);
        if (texture != null) return texture;
        Texture2D match = null;
        foreach (string guid in AssetDatabase.FindAssets(Path.GetFileNameWithoutExtension(name), new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!string.Equals(Path.GetFileName(path), name, System.StringComparison.OrdinalIgnoreCase)) continue;
            var candidate = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (candidate == null) continue;
            if (match != null) return null; // Explicit field resolves duplicate names.
            match = candidate;
        }
        return match;
    }
    private Sprite ImportTexture(Texture2D texture, string label)
    {
        if (texture == null)
        { Message("Missing " + label + ". Assign the texture from Project in this window. No room has been created."); return null; }
        string path = AssetDatabase.GetAssetPath(texture);
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti == null)
        { Message(label + " is not imported as a texture: " + path + ". Copy its corrected PNG and .meta from the ZIP, then right-click it in Project > Reimport."); return null; }
        return ConfigureTexture(ti, path);
    }
    private Sprite ConfigureTexture(TextureImporter ti, string path)
    {
        ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single; ti.spritePixelsPerUnit = 100f; ti.alphaIsTransparency = true; ti.mipmapEnabled = false;
        var settings = new TextureImporterSettings(); ti.ReadTextureSettings(settings); settings.spriteMeshType = SpriteMeshType.FullRect; settings.spriteAlignment = (int)SpriteAlignment.Center; ti.SetTextureSettings(settings); ti.SaveAndReimport();
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null) Message("Sprite import failed: " + path + ". Check Console.");
        return sprite;
    }
    private Sprite Import(string name)
    {
        string path = rootPath + "/Art/" + name;
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        return ti != null ? ConfigureTexture(ti, path) : null;
    }
    private void EnsureAssets(Sprite raw)
    {
        string materialPath = rootPath + "/Art/ColiseumUnlit.mat";
        material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null) { material = new Material(Shader.Find("Sprites/Default")); AssetDatabase.CreateAsset(material, materialPath); }
        string path = rootPath + "/Art/ColiseumStoneVisible.asset";
        stone = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (stone == null)
        { var t = raw.texture; stone = Sprite.Create(t, new Rect(28f / 2172f * t.width, 270f / 724f * t.height, 2116f / 2172f * t.width, 173f / 724f * t.height), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect); AssetDatabase.CreateAsset(stone, path); }
        string whitePath = rootPath + "/Art/ColiseumWhite.png";
        if (!File.Exists(whitePath))
        { var texture = new Texture2D(2, 2); texture.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white }); texture.Apply(); File.WriteAllBytes(whitePath, texture.EncodeToPNG()); DestroyImmediate(texture); AssetDatabase.ImportAsset(whitePath); }
        white = Import("ColiseumWhite.png");
    }
    private Transform Child(Transform parent, string name, Vector3 position)
    { var g = new GameObject(name); g.transform.SetParent(parent, false); g.transform.localPosition = position; return g.transform; }
    private SpriteRenderer Visual(Transform parent, string name, Sprite sprite, Vector3 position, Vector2 size, int order, Color color)
    {
        var g = Child(parent, name, position); var r = g.gameObject.AddComponent<SpriteRenderer>(); r.sprite = sprite; r.sharedMaterial = material; r.sortingOrder = order; r.color = color; var playerAnimator = ResolveAnimator(); if (playerAnimator != null) { var body = playerAnimator.GetComponentInChildren<SpriteRenderer>(true); if (body != null) r.sortingLayerID = body.sortingLayerID; }
        g.localScale = new Vector3(size.x / sprite.bounds.size.x, size.y / sprite.bounds.size.y, 1f); return r;
    }
    private void Platform(Transform parent, string name, float x, float y, float width)
    {
        var t = Child(parent, name, new Vector3(x, y - .12f)); t.gameObject.layer = groundLayer;
        var box = t.gameObject.AddComponent<BoxCollider2D>(); box.size = new Vector2(width, .24f); box.usedByEffector = true;
        var effector = t.gameObject.AddComponent<PlatformEffector2D>(); effector.useOneWay = true; effector.useOneWayGrouping = true; effector.surfaceArc = 160f; effector.useSideFriction = false;
        Visual(t, "StoneSlab", stone, new Vector3(0f, -.10f), new Vector2(width, .45f), 3, new Color(.68f, .62f, .61f));
        Visual(t, "BronzeLip", white, new Vector3(0f, .1f), new Vector2(width, .06f), 4, new Color(.43f, .32f, .18f));
    }
    private Collider2D Gate(Transform parent, string name, float x, out Transform visual)
    {
        var t = Child(parent, name, new Vector3(x, 7f)); t.gameObject.layer = groundLayer;
        var box = t.gameObject.AddComponent<BoxCollider2D>(); box.size = new Vector2(.65f, 14f); box.enabled = false;
        visual = Child(t, "ClosedGateVisual", Vector3.zero);
        for (int i = 0; i < 5; i++) Visual(visual, "IronBar", white, new Vector3((i - 2) * .15f, 0f), new Vector2(.07f, 14f), 12, new Color(.20f, .15f, .13f));
        for (int i = 0; i < 7; i++) Visual(visual, "IronBand", white, new Vector3(0f, -6f + i * 2f), new Vector2(.9f, .14f), 13, new Color(.35f, .23f, .14f));
        visual.gameObject.SetActive(false); return box;
    }
    private void Wall(Transform parent, string name, float x)
    { var t = Child(parent, name, new Vector3(x, 8f)); t.gameObject.layer = groundLayer; t.gameObject.AddComponent<BoxCollider2D>().size = new Vector2(1f, 20f); }
    private void DoorFrame(Transform parent, string name, float x, float y, float scale)
    {
        var t = Child(parent, name, new Vector3(x, y)); t.localScale = Vector3.one * scale;
        Visual(t, "DarkDoor", white, new Vector3(0f, 2.3f), new Vector2(3.2f, 4.6f), -5, new Color(.045f, .035f, .046f));
        Visual(t, "LeftStone", stone, new Vector3(-1.85f, 2.3f), new Vector2(.5f, 4.6f), 4, new Color(.43f, .39f, .41f));
        Visual(t, "RightStone", stone, new Vector3(1.85f, 2.3f), new Vector2(.5f, 4.6f), 4, new Color(.43f, .39f, .41f));
        Visual(t, "Lintel", stone, new Vector3(0f, 4.8f), new Vector2(4.2f, .5f), 4, new Color(.48f, .41f, .39f));
        for (int i = 0; i < 5; i++) Visual(t, "PrisonBars", white, new Vector3(-1.2f + i * .6f, 2.3f), new Vector2(.08f, 4.6f), -4, new Color(.32f, .22f, .15f));
    }
    private static void Message(string text) { EditorUtility.DisplayDialog("Prison Coliseum", text, "OK"); }
}
#endif
