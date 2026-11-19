#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Video;

namespace Echoes.GluttonyArena.Editor
{
    public sealed class GluttonyArenaBuilder : EditorWindow
    {
        Rigidbody2D player;
        GameObject boss, enemy, redSoul, llorona;
        VideoClip defeatMovie;
        SceneAsset menuScene;
        Vector2 scroll;
        GameObject entranceDoor;
        VideoClip intro;
        Vector2 origin = new Vector2(700, 0);
        float platformStep = 1.2f;
        bool testBoss = true, teleportForTest;
        string kit, generated;
        Material material;
        readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

        [MenuItem("Tools/Gluttony Boss Arena/Create Arena")]
        public static void Open() { GetWindow<GluttonyArenaBuilder>("Gluttony Boss Arena"); }
        void OnEnable()
        {
            GameObject p = GameObject.Find("Player");
            if (p != null) player = p.GetComponent<Rigidbody2D>();
            string[] found = AssetDatabase.FindAssets("Enemy_Esbirro t:Prefab");
            if (found.Length > 0) enemy = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(found[0]));
            redSoul = ArenaSceneUpgrade.FindRedSoulPrefab();
            llorona = ArenaSceneUpgradeV3.FindLloronaPrefab();
            string menuPath = ArenaSceneUpgradeV3.FindEnabledMenuScene();
            if (!string.IsNullOrEmpty(menuPath)) menuScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(menuPath);
            minSize = new Vector2(470, 560);
        }
        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("Gluttony Boss Arena V4", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Creates a NEW arena group in the current scene. Existing objects remain in place. The origin is the center of the permanent floor; choose unused space.", MessageType.Info);
            player = (Rigidbody2D)EditorGUILayout.ObjectField("Player", player, typeof(Rigidbody2D), true);
            boss = (GameObject)EditorGUILayout.ObjectField("Boss prefab / scene template", boss, typeof(GameObject), true);
            enemy = (GameObject)EditorGUILayout.ObjectField("Enemy prefab", enemy, typeof(GameObject), false);
            redSoul = (GameObject)EditorGUILayout.ObjectField("Red Soul prefab", redSoul, typeof(GameObject), false);
            llorona = (GameObject)EditorGUILayout.ObjectField("Extra Llorona prefab", llorona, typeof(GameObject), false);
            if (boss == null) testBoss = EditorGUILayout.Toggle("Create visual TEST boss", testBoss);
            EditorGUILayout.Space();
            origin = EditorGUILayout.Vector2Field("Arena Origin", origin);
            platformStep = EditorGUILayout.Slider("Platform Step Height", platformStep, 1.2f, 3);
            if (player != null)
            {
                foreach (MonoBehaviour component in player.GetComponents<MonoBehaviour>())
                {
                    if (component == null || component.GetType().Name != "PlayerMovement") continue;
                    SerializedProperty jump = new SerializedObject(component).FindProperty("jumpForce");
                    float gravity = Mathf.Abs(Physics2D.gravity.y * player.gravityScale);
                    if (jump != null && gravity > 0)
                    {
                        float rise = jump.floatValue * jump.floatValue / (2 * gravity);
                        if (rise < platformStep + 0.3f) EditorGUILayout.HelpBox("Platform step is close to your ideal jump rise (" + rise.ToString("0.00") + " units). Lower Platform Step Height and test in Play Mode.", MessageType.Warning);
                    }
                }
            }
            if (GUILayout.Button("Use selected object's position"))
                if (Selection.activeTransform != null) origin = Selection.activeTransform.position;
            teleportForTest = EditorGUILayout.Toggle("Move Player here for testing", teleportForTest);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Optional Entrance + Cinematic", EditorStyles.boldLabel);
            entranceDoor = (GameObject)EditorGUILayout.ObjectField("Existing door in Hierarchy", entranceDoor, typeof(GameObject), true);
            intro = (VideoClip)EditorGUILayout.ObjectField("Intro Video Clip", intro, typeof(VideoClip), false);
            defeatMovie = (VideoClip)EditorGUILayout.ObjectField("Defeat Video Clip", defeatMovie, typeof(VideoClip), false);
            menuScene = (SceneAsset)EditorGUILayout.ObjectField("Menu Scene", menuScene, typeof(SceneAsset), false);
            EditorGUILayout.HelpBox("If a door is selected, a NEW independent E-entry trigger is added next to it. Disable the old DoorPassage on that entrance to avoid two E handlers. With no door, use the generated ArenaSpawnPoint as your existing DoorPassage Destination.", MessageType.None);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("V4: ground spawns, enemy descent, aimed Llorona, 4 kills or 30s per wave; E lever; victory movie/menu.", EditorStyles.wordWrappedLabel);
            if (enemy == null) EditorGUILayout.HelpBox("No enemy prefab: visual/phase test only; no enemies will spawn until you assign Enemy Prefabs on ArenaController.", MessageType.Warning);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || player == null || (boss == null && !testBoss)))
                if (GUILayout.Button("CREATE ARENA", GUILayout.Height(40))) CreateArena();
            EditorGUILayout.EndScrollView();
        }
        void CreateArena()
        {
            string script = AssetDatabase.GetAssetPath(MonoScript.FromScriptableObject(this));
            kit = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(script))).Replace('\\', '/');
            if (!File.Exists(kit + "/Art/Backgrounds/Gluttony_Arena_Background.png"))
            { EditorUtility.DisplayDialog("Missing art", "Keep the Art and Scripts folders together inside GluttonyBossArena.", "OK"); return; }
            generated = AssetDatabase.GenerateUniqueAssetPath(kit + "/GeneratedArena");
            Directory.CreateDirectory(generated); AssetDatabase.Refresh(); sprites.Clear();
            Shader shader = Shader.Find("Echoes/GluttonyArena/UnlitSprite");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader == null) { Debug.LogError("Arena: sprite shader missing."); return; }
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, generated + "/ArenaUnlit.mat");
            string[] files = { "Backgrounds/Gluttony_Arena_Background", "Sprites/Arena_Floor", "Sprites/Arena_Platform", "Sprites/Lever_Off", "Sprites/Lever_On", "Sprites/Candle_Cluster", "Sprites/Candle_Flame", "Sprites/Boss_Visual_Reference", "Sprites/Boss_Health_Frame" };
            foreach (string f in files) if (Load(f) == null) return;
            Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Create Gluttony Boss Arena");
            try
            {
                Transform root = Make("GluttonyBossArena", null, origin).transform;
                var controller = root.gameObject.AddComponent<BossArenaController2D>();
                controller.player = player;
                Transform decor = Make("01_Background_And_Candles", root, Vector2.zero).transform;
                Transform geometry = Make("02_Permanent_Ground", root, Vector2.zero).transform;
                Transform markers = Make("03_Markers", root, Vector2.zero).transform;
                Transform temporary = Make("04_Temporary_Platforms", root, Vector2.zero).transform;
                Transform mechanisms = Make("05_Lever", root, Vector2.zero).transform;
                controller.enemyContainer = Make("06_Spawned_Enemies", root, Vector2.zero).transform;
                Transform bossContainer = Make("07_Boss", root, Vector2.zero).transform;
                var background = Visual("Arena_Background", decor, new Vector2(0, 11.375f), sprites[files[0]], 44, 24.75f, -100);
                background.transform.localPosition = new Vector3(0, 11.375f, 5);
                int groundLayer = EnsureGroundLayer();
                // Independent collider stays enabled throughout all phases.
                GameObject deck = Make("PermanentFloor_Collider", geometry, new Vector2(0, -0.5f)); deck.layer = groundLayer;
                var floor = deck.AddComponent<BoxCollider2D>(); floor.size = new Vector2(44, 1);
                for (int i = 0; i < 4; i++)
                    Visual("Floor_" + (i + 1), geometry, new Vector2(-16.5f + i * 11f, -0.46f), sprites[files[1]], 11.05f, 0.92f, 0);
                MakeBoundary("LeftBoundary", geometry, new Vector2(-22.4f, 7), groundLayer);
                MakeBoundary("RightBoundary", geometry, new Vector2(22.4f, 7), groundLayer);
                Transform spawn = Make("ArenaSpawnPoint", markers, new Vector2(-15, 0.2f)).transform;
                controller.bossReturnPoint = Make("BossReturnPoint", markers, new Vector2(14, 0.15f)).transform;
                controller.patrolLeft = Make("PatrolLeft", markers, new Vector2(-19, 0)).transform;
                controller.patrolRight = Make("PatrolRight", markers, new Vector2(19, 0)).transform;
                controller.leftGroundSpawn = Make("Spawn_Left_Ground", markers, new Vector2(-19, 0.2f)).transform;
                controller.rightGroundSpawn = Make("Spawn_Right_Ground", markers, new Vector2(19, 0.2f)).transform;
                var upper = new List<Transform>();
                foreach (float x in new[] { -8f, 8f })
                {
                    Transform point = Make(x < 0 ? "Spawn_Left_Upper" : "Spawn_Right_Upper", markers, new Vector2(x, platformStep * 2 + 0.2f)).transform;
                    Make("PatrolLeft", point, new Vector2(-1.7f, -0.2f)); Make("PatrolRight", point, new Vector2(1.7f, -0.2f)); upper.Add(point);
                }
                controller.upperSpawns = upper.ToArray();
                var platforms = root.gameObject.AddComponent<TemporaryPlatformSet2D>();
                var platformList = new List<Transform>();
                Vector2[] layout = { new Vector2(-13, platformStep), new Vector2(-8, platformStep * 2), new Vector2(-3, platformStep * 3), new Vector2(3, platformStep * 3), new Vector2(8, platformStep * 2), new Vector2(13, platformStep) };
                for (int i = 0; i < layout.Length; i++)
                {
                    GameObject platform = Make("TemporaryPlatform_" + (i + 1), temporary, layout[i]); platform.layer = groundLayer;
                    var collider = platform.AddComponent<BoxCollider2D>(); collider.size = new Vector2(4.8f, 0.22f); collider.offset = new Vector2(0, -0.11f); collider.usedByEffector = true;
                    var effector = platform.AddComponent<PlatformEffector2D>(); effector.useOneWay = true; effector.useOneWayGrouping = true; effector.surfaceArc = 160;
                    Visual("Visual", platform.transform, new Vector2(0, -0.36f), sprites[files[2]], 5, 0.72f, 1);
                    platformList.Add(platform.transform);
                }
                platforms.platforms = platformList.ToArray(); controller.platformSet = platforms;
                var leverGO = Make("Lever", mechanisms, new Vector2(0, 0.75f));
                var leverVisual = Visual("Lever_Visual", leverGO.transform, Vector2.zero, sprites[files[3]], 1.5f, 1.5f, 3);
                var lever = leverGO.AddComponent<ArenaLever2D>();
                lever.arena = controller; lever.platformSet = platforms; lever.player = player; lever.visual = leverVisual;
                lever.offSprite = sprites[files[3]]; lever.onSprite = sprites[files[4]]; controller.lever = lever;
                var camGO = Make("ArenaCamera", root, new Vector2(0, 10.75f)); camGO.transform.localPosition = new Vector3(0, 10.75f, -15);
                var camera = camGO.AddComponent<Camera>(); camera.orthographic = true; camera.orthographicSize = 12.375f;
                camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(0.035f, 0.03f, 0.027f); camera.enabled = false;
                var cameraControl = camGO.AddComponent<ArenaCamera2D>(); cameraControl.arenaCamera = camera; cameraControl.previousCamera = Camera.main;
                controller.arenaCamera = cameraControl; lever.worldCamera = camera;
                var entry = Make("ArenaEntryTrigger", root, new Vector2(-15, 2));
                var zone = entry.AddComponent<BoxCollider2D>(); zone.isTrigger = true; zone.size = new Vector2(6, 5);
                var entryScript = entry.AddComponent<ArenaEntryTrigger2D>(); entryScript.arena = controller;
                GameObject gate = Make("EntranceGate_Collider", geometry, new Vector2(-21.3f, 4)); gate.layer = groundLayer;
                var gateBox = gate.AddComponent<BoxCollider2D>(); gateBox.size = new Vector2(0.7f, 8); gateBox.enabled = false;
                controller.gates = new Collider2D[] { gateBox };
                if (boss != null)
                {
                    GameObject clone = PrefabUtility.IsPartOfPrefabAsset(boss) ? (GameObject)PrefabUtility.InstantiatePrefab(boss, bossContainer) : Instantiate(boss, bossContainer);
                    Undo.RegisterCreatedObjectUndo(clone, "Create arena boss"); clone.name = "Boss_Gluttony"; clone.transform.position = controller.bossReturnPoint.position;
                    controller.bossRoot = clone; controller.bossHealth = ArenaHealthReader.Find(clone);
                    foreach (MonoBehaviour b in clone.GetComponentsInChildren<MonoBehaviour>(true))
                        if (b != null)
                        {
                            Undo.RecordObject(b, "Assign boss scene targets");
                            BossArenaController2D.SetTransform(b, "player", player.transform);
                            BossArenaController2D.SetTransform(b, "patrolLeft", controller.patrolLeft);
                            BossArenaController2D.SetTransform(b, "patrolRight", controller.patrolRight);
                            EditorUtility.SetDirty(b);
                            if (PrefabUtility.IsPartOfPrefabInstance(b)) PrefabUtility.RecordPrefabInstancePropertyModifications(b);
                        }
                    if (PrefabUtility.IsPartOfPrefabInstance(clone.transform)) PrefabUtility.RecordPrefabInstancePropertyModifications(clone.transform);
                    // The root scale and all original combat components are deliberately preserved.
                }
                else
                {
                    var preview = Make("TEST_BOSS_VisualOnly_NoAI", bossContainer, new Vector2(14, 0));
                    Visual("Visual", preview.transform, new Vector2(0, 3.2f), sprites[files[7]], 6.6f, 6.4f, 2);
                    controller.bossRoot = preview; controller.bossHealth = preview.AddComponent<ArenaDemoHealth>();
                }
                controller.enemyPrefabs = enemy != null ? new[] { enemy } : new GameObject[0];
                foreach (float x in new[] { -19.5f, -17f, -5.6f, 5.6f, 17f, 19.5f }) CandleCluster(decor, new Vector2(x, 0.05f));
                // V2 keeps only the floor candles.
                var hud = root.gameObject.AddComponent<ArenaHUD>(); hud.arena = controller; hud.lever = lever; hud.platforms = platforms;
                ArenaSceneUpgrade.Apply(controller, kit, redSoul, sprites["Sprites/Boss_Health_Frame"]);
                ArenaSceneUpgradeV3.Apply(controller, kit, llorona, defeatMovie, menuScene);
                ArenaSceneUpgradeV4.Apply(controller, kit);
                if (entranceDoor != null && entranceDoor.scene.IsValid())
                {
                    GameObject portal = Make("BossArenaEntrance_" + entranceDoor.name, null, entranceDoor.transform.position);
                    var trigger = portal.AddComponent<BoxCollider2D>(); trigger.isTrigger = true; trigger.size = new Vector2(2.8f, 4);
                    SpriteRenderer doorVisual = entranceDoor.GetComponent<SpriteRenderer>();
                    if (doorVisual != null) { portal.transform.position = doorVisual.bounds.center; trigger.size = new Vector2(Mathf.Max(2, doorVisual.bounds.size.x), Mathf.Max(3, doorVisual.bounds.size.y)); }
                    var passage = portal.AddComponent<ArenaEntrancePortal2D>(); passage.player = player; passage.arena = controller; passage.destination = spawn; passage.introVideo = intro;
                }
                if (teleportForTest) { Undo.RecordObject(player.transform, "Place Player at arena spawn"); player.transform.position = spawn.position; }
                EditorUtility.SetDirty(controller); EditorUtility.SetDirty(platforms); EditorUtility.SetDirty(lever);
                Selection.activeGameObject = root.gameObject;
                SceneView.lastActiveSceneView?.Frame(new Bounds(root.position + Vector3.up * 10, new Vector3(46, 26, 1)), false);
                EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
                AssetDatabase.SaveAssets();
                EditorUtility.DisplayDialog("Arena created", "Arena created. Save your scene. Read LEEME_PRIMERO.html. Check your Boss Health, Enemy Prefabs, player Ground Layer and the boss return height. For a quick test use the TEST boss's damage button in Play Mode. The test boss has NO combat AI.", "OK");
            }
            catch (Exception e) { Debug.LogException(e); EditorUtility.DisplayDialog("Arena setup error", "See Console. The creation can be undone with Ctrl+Z.", "OK"); }
            finally { Undo.CollapseUndoOperations(group); }
        }
        Sprite Load(string relative)
        {
            string path = kit + "/Art/" + relative + ".png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) { Debug.LogError("Missing arena image: " + path); return null; }
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.isReadable = true; importer.alphaIsTransparency = true; importer.mipmapEnabled = false;
            importer.maxTextureSize = 4096; importer.textureCompression = TextureImporterCompression.Uncompressed; importer.SaveAndReimport();
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            Rect rect = new Rect(0, 0, tex.width, tex.height);
            if (!relative.StartsWith("Backgrounds/"))
            {
                Color32[] pixels = tex.GetPixels32(); int minX = tex.width, minY = tex.height, maxX = -1, maxY = -1;
                for (int y = 0; y < tex.height; y++) for (int x = 0; x < tex.width; x++) if (pixels[y * tex.width + x].a >= 128)
                { minX = Mathf.Min(minX, x); minY = Mathf.Min(minY, y); maxX = Mathf.Max(maxX, x); maxY = Mathf.Max(maxY, y); }
                if (maxX >= minX) rect = new Rect(minX, minY, maxX - minX + 1, maxY - minY + 1);
            }
            Sprite sprite = Sprite.Create(tex, rect, new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect);
            sprite.name = Path.GetFileName(relative);
            AssetDatabase.CreateAsset(sprite, generated + "/" + sprite.name + ".asset");
            sprites[relative] = sprite; return sprite;
        }
        SpriteRenderer Visual(string name, Transform parent, Vector2 position, Sprite sprite, float width, float height, int order)
        {
            GameObject obj = Make(name, parent, position);
            var sr = obj.AddComponent<SpriteRenderer>(); sr.sprite = sprite; sr.sharedMaterial = material; sr.sortingOrder = order;
            obj.transform.localScale = new Vector3(width / sprite.bounds.size.x, height / sprite.bounds.size.y, 1);
            return sr;
        }
        void CandleCluster(Transform parent, Vector2 at)
        {
            Transform root = Make("Candles_Animated", parent, at).transform;
            if (at.y > 1) Visual("Wall_Ledge_Decoration", root, new Vector2(0, -0.12f), sprites["Sprites/Arena_Platform"], 1.9f, 0.28f, -6);
            Sprite candle = sprites["Sprites/Candle_Cluster"];
            float height = 1.5f, width = height * candle.bounds.size.x / candle.bounds.size.y;
            Visual("Wax", root, new Vector2(0, height * 0.5f), candle, width, height, -5);
            Vector2[] wicks = { new Vector2(0.24f, 0.70f), new Vector2(0.525f, 0.974f), new Vector2(0.738f, 0.493f) };
            foreach (Vector2 wick in wicks)
            {
                Transform pivot = Make("FlamePivot", root, new Vector2((wick.x - 0.5f) * width, wick.y * height)).transform;
                var fire = Visual("Flame", pivot, new Vector2(0, 0.18f), sprites["Sprites/Candle_Flame"], 0.16f, 0.38f, -4);
                var animation = pivot.gameObject.AddComponent<ArenaFlame2D>(); animation.flame = fire; animation.speed = UnityEngine.Random.Range(5, 9);
            }
        }
        static GameObject Make(string name, Transform parent, Vector2 local)
        {
            var go = new GameObject(name); Undo.RegisterCreatedObjectUndo(go, "Create arena object");
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(local.x, local.y, 0); return go;
        }
        static void MakeBoundary(string name, Transform parent, Vector2 at, int layer)
        {
            GameObject wall = Make(name, parent, at); wall.layer = layer;
            wall.AddComponent<BoxCollider2D>().size = new Vector2(0.8f, 30);
        }
        static int EnsureGroundLayer()
        {
            int existing = LayerMask.NameToLayer("Ground"); if (existing >= 0) return existing;
            var manager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty layers = manager.FindProperty("layers");
            for (int i = 8; i < 32; i++) if (string.IsNullOrEmpty(layers.GetArrayElementAtIndex(i).stringValue))
            { layers.GetArrayElementAtIndex(i).stringValue = "Ground"; manager.ApplyModifiedProperties(); return i; }
            Debug.LogWarning("No free user layer for Ground. Set floor/platform layers manually."); return 0;
        }
    }
}
#endif
