#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using Echoes.GluttonyArena;

namespace Echoes.GluttonyBossCombat.Editor
{
    public sealed class GluttonyBossInstaller : EditorWindow
    {
        const string Root = "Assets/GluttonyBossCombat";
        const string Generated = Root + "/Generated";
        const string PrefabPath = Generated + "/Gluttony_Boss.prefab";
        BossArenaController2D arena;
        int maximumHealth = 60;
        float jumpHeight = 7, volume = 0.75f;
        Vector2 scroll;

        [MenuItem("Tools/Gluttony Boss/Install In Existing Arena")]
        public static void Open()
        {
            var window = GetWindow<GluttonyBossInstaller>("Gluttony Boss Combat");
            window.minSize = new Vector2(440, 370);
            window.arena = SelectedArena();
        }
        static BossArenaController2D SelectedArena() => Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<BossArenaController2D>() : null;
        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("Gluttony - Playable Boss", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Requires the working Gluttony Boss Arena V4 and your existing Health script. Select the arena in Hierarchy. This installs the boss in that arena; it does not create another stage.", MessageType.Info);
            arena = (BossArenaController2D)EditorGUILayout.ObjectField("Existing Arena", arena, typeof(BossArenaController2D), true);
            if (GUILayout.Button("Use Selected Arena")) arena = SelectedArena();
            maximumHealth = EditorGUILayout.IntSlider("Boss Maximum Health", maximumHealth, 10, 200);
            jumpHeight = EditorGUILayout.Slider("Jump Height (World Units)", jumpHeight, 3, 9);
            volume = EditorGUILayout.Slider("Boss Sound Volume", volume, 0, 1);
            EditorGUILayout.Space();
            EditorGUILayout.HelpBox("Includes claw, belly bash, hands-on-belly idle, walk, original run, high jump and aimed acid. Normal attacks deal 1 damage. Your current waves, lever, red souls, cinematics, victory screen and HUD remain connected through the existing arena.", MessageType.None);
            if (GUILayout.Button("UPDATE RUN / IDLE / SECOND MELEE (KEEP SETTINGS)", GUILayout.Height(32)))
            {
                if (arena != null) Selection.activeGameObject = arena.gameObject;
                GluttonyLocomotionBuilder.UpdateFeatures();
            }
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || arena == null))
                if (GUILayout.Button("INSTALL / UPDATE BOSS", GUILayout.Height(45))) Install();
            EditorGUILayout.EndScrollView();
        }
        void Install()
        {
            if (arena == null || EditorUtility.IsPersistent(arena)) { Fail("Choose the existing arena from Hierarchy, not a prefab asset."); return; }
            if (arena.player == null || arena.bossReturnPoint == null) { Fail("Assign Player and Boss Return Point on your arena first."); return; }
            Type healthType = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("Health", false)).FirstOrDefault(t => t != null && typeof(MonoBehaviour).IsAssignableFrom(t));
            if (healthType == null || healthType.GetMethod("TakeDamage", new[] { typeof(int) }) == null || healthType.GetProperty("CurrentHealth") == null || healthType.GetProperty("MaxHealth") == null)
            { Fail("Your existing global Health script must expose CurrentHealth, MaxHealth and TakeDamage(int). No replacement Health script is included."); return; }
            if (LayerMask.NameToLayer("Enemy") < 0 || LayerMask.GetMask("Ground") == 0) { Fail("Create / keep Enemy and Ground layers, as used by your existing enemies and arena."); return; }
            string[] required = {"Sprites/IdleBelly", "Sprites/BellyBash", "Sprites/Walk", "Sprites/Claw", "Sprites/Jump", "Sprites/Acid", "Sprites/Projectile", "Sprites/AcidImpact", "Sprites/SlamImpact", "Audio"};
            foreach (string relative in required)
                if (!Directory.Exists(Root + "/" + relative) || Directory.GetFiles(Root + "/" + relative).Length == 0)
                { Fail("Missing assets: " + Root + "/" + relative + ". Copy the entire GluttonyBossCombat folder, including Sprites and Audio."); return; }
            Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Install Gluttony Boss Combat");
            GameObject temporary = null;
            try
            {
                ImportArt(); Directory.CreateDirectory(Generated); AssetDatabase.Refresh();
                Material effects = AssetDatabase.LoadAssetAtPath<Material>(Generated + "/BossEffects.mat");
                if (effects == null)
                {
                    Shader shader = Shader.Find("Sprites/Default");
                    if (shader == null) throw new InvalidOperationException("Sprites/Default shader is unavailable.");
                    effects = new Material(shader); AssetDatabase.CreateAsset(effects, Generated + "/BossEffects.mat");
                }
                Dictionary<string, AnimationClip> clips = BuildClips();
                AnimatorController controller = BuildController(clips);
                temporary = BuildBoss(healthType, controller, effects);
                GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temporary, PrefabPath);
                DestroyImmediate(temporary); temporary = null;
                if (prefab == null) throw new InvalidOperationException("Could not save the boss prefab.");
                GameObject old = arena.bossRoot;
                Transform parent = arena.transform.Find("07_Boss");
                if (parent == null)
                {
                    var container = new GameObject("07_Boss"); Undo.RegisterCreatedObjectUndo(container, "Boss container");
                    container.transform.SetParent(arena.transform, false); parent = container.transform;
                }
                var existing = old != null ? old.GetComponent<GluttonyBoss2D>() : null;
                GameObject instance;
                if (existing != null && PrefabUtility.GetCorrespondingObjectFromSource(old) == prefab)
                {
                    // Reuse the current instance when running the installer again.
                    instance = old;
                    Undo.RecordObject(instance.transform, "Boss placement");
                    instance.transform.position = arena.bossReturnPoint.position;
                    Undo.RecordObject(existing, "Boss configuration");
                    existing.jumpHeight = jumpHeight; existing.volume = volume;
                    ConfigureHealth(existing.health, maximumHealth, existing.visual);
                }
                else
                {
                    instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
                    Undo.RegisterCreatedObjectUndo(instance, "Create playable boss"); instance.name = "Boss_Gluttony";
                    instance.transform.position = arena.bossReturnPoint.position;
                    if (old != null)
                    {
                        if (old.GetComponent<ArenaDemoHealth>() != null || old.GetComponent<GluttonyBoss2D>() != null) Undo.DestroyObjectImmediate(old);
                        else { Undo.RecordObject(old, "Disable previous boss"); old.SetActive(false); old.name = "PREVIOUS_BOSS_Backup_" + old.name; }
                    }
                }
                GluttonyBoss2D brain = instance.GetComponent<GluttonyBoss2D>();
                Undo.RecordObject(brain, "Bind boss to arena"); brain.arena = arena; brain.player = arena.player;
                brain.leftLimit = arena.transform.position.x - 18.5f; brain.rightLimit = arena.transform.position.x + 18.5f;
                Undo.RecordObject(arena, "Connect playable boss"); arena.bossRoot = instance; arena.bossHealth = brain.health;
                foreach (UnityEngine.Object changed in new UnityEngine.Object[] { brain, arena, instance.transform, brain.health })
                {
                    EditorUtility.SetDirty(changed);
                    if (PrefabUtility.IsPartOfPrefabInstance(changed)) PrefabUtility.RecordPrefabInstancePropertyModifications(changed);
                }
                instance.SetActive(true);
                EditorSceneManager.MarkSceneDirty(arena.gameObject.scene); AssetDatabase.SaveAssets(); Undo.CollapseUndoOperations(group);
                Selection.activeGameObject = instance;
                EditorUtility.DisplayDialog("Playable boss installed", "Boss connected to the existing arena. Save with Ctrl+S. Test entry, claw, high jump, aimed acid, both waves and victory. Controls, cinematics and waves use your existing arena configuration. Adjust Health / Gluttony Boss 2D on Boss_Gluttony if needed.", "OK");
            }
            catch (Exception exception)
            {
                if (temporary != null) DestroyImmediate(temporary);
                Undo.RevertAllDownToGroup(group); Debug.LogException(exception); Fail(exception.Message);
            }
        }
        static void Fail(string message) => EditorUtility.DisplayDialog("Gluttony Boss", message, "OK");
        static void ImportArt()
        {
            foreach (string path in Directory.GetFiles(Root + "/Sprites", "*.png", SearchOption.AllDirectories))
            {
                string asset = path.Replace('\\', '/');
                var importer = AssetImporter.GetAtPath(asset) as TextureImporter;
                if (importer == null) { AssetDatabase.ImportAsset(asset); importer = AssetImporter.GetAtPath(asset) as TextureImporter; }
                if (importer == null) throw new InvalidOperationException("Cannot import " + asset);
                bool body = asset.Contains("/IdleBelly/") || asset.Contains("/BellyBash/") || asset.Contains("/Idle/") || asset.Contains("/Run/") || asset.Contains("/RunHop/") || asset.Contains("/Walk/") || asset.Contains("/Claw/") || asset.Contains("/Jump/") || asset.Contains("/Acid/");
                importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
                importer.spritePixelsPerUnit = 128; importer.alphaIsTransparency = true;
                importer.filterMode = FilterMode.Bilinear; importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed; importer.maxTextureSize = 2048;
                TextureImporterSettings settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
                settings.spriteAlignment = (int)SpriteAlignment.Custom;
                settings.spritePivot = body ? new Vector2(0.5f, 0.0859375f) : asset.Contains("/SlamImpact/") ? new Vector2(0.5f, 0.1f) : new Vector2(0.5f, 0.5f);
                importer.SetTextureSettings(settings); importer.SaveAndReimport();
            }
            foreach (string path in Directory.GetFiles(Root + "/Audio", "*.wav"))
            {
                var importer = AssetImporter.GetAtPath(path.Replace('\\', '/')) as AudioImporter;
                if (importer == null) continue;
                AudioImporterSampleSettings settings = importer.defaultSampleSettings; settings.loadType = AudioClipLoadType.DecompressOnLoad;
                importer.defaultSampleSettings = settings; importer.forceToMono = true; importer.SaveAndReimport();
            }
        }
        static Sprite[] Frames(string folder) => Directory.GetFiles(Root + "/Sprites/" + folder, "*.png").OrderBy(x => x, StringComparer.Ordinal).Select(x => AssetDatabase.LoadAssetAtPath<Sprite>(x.Replace('\\', '/'))).ToArray();
        static AudioClip Audio(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/" + name + ".wav");
        GameObject BuildBoss(Type healthType, AnimatorController controller, Material effects)
        {
            var root = new GameObject("Boss_Gluttony"); root.layer = LayerMask.NameToLayer("Enemy");
            var rb = root.AddComponent<Rigidbody2D>(); rb.bodyType = RigidbodyType2D.Dynamic; rb.gravityScale = 4;
            rb.constraints = RigidbodyConstraints2D.FreezeRotation; rb.interpolation = RigidbodyInterpolation2D.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous; rb.mass = 30;
            var col = root.AddComponent<CapsuleCollider2D>(); col.size = new Vector2(2.65f, 4.7f); col.offset = new Vector2(0.1f, 2.35f);
            var visualGO = new GameObject("Visual"); visualGO.layer = root.layer; visualGO.transform.SetParent(root.transform, false); visualGO.transform.localScale = Vector3.one * GluttonyLocomotionBuilder.BodyScale;
            var sprite = visualGO.AddComponent<SpriteRenderer>(); sprite.sprite = GluttonyLocomotionBuilder.IdleFrames()[0]; sprite.sharedMaterial = effects; sprite.sortingOrder = 12;
            var animator = visualGO.AddComponent<Animator>(); animator.runtimeAnimatorController = controller; animator.cullingMode = AnimatorCullingMode.AlwaysAnimate; animator.applyRootMotion = false;
            var source = root.AddComponent<AudioSource>(); source.playOnAwake = false; source.spatialBlend = 0;
            var health = (MonoBehaviour)root.AddComponent(healthType); ConfigureHealth(health, maximumHealth, sprite);
            var brain = root.AddComponent<GluttonyBoss2D>(); brain.health = health; brain.animator = animator; brain.visual = sprite; brain.audioSource = source; brain.effectsMaterial = effects;
            brain.groundLayers = LayerMask.GetMask("Ground"); brain.jumpHeight = jumpHeight; brain.volume = volume;
            brain.acidFrames = Frames("Projectile"); brain.acidImpactFrames = Frames("AcidImpact"); brain.slamFrames = Frames("SlamImpact");
            brain.footsteps = new[] { Audio("HeavyStep_01"), Audio("HeavyStep_02") };
            brain.clawWhoosh = Audio("Claw_Swing"); brain.jumpLaunch = Audio("Jump_Launch"); brain.slamImpact = Audio("Slam_Impact");
            brain.bellyWindupSound = brain.clawWhoosh; brain.bellyImpactSound = brain.slamImpact;
            brain.acidSpit = Audio("Acid_Spit"); brain.acidImpact = Audio("Acid_Impact"); brain.hurtSound = Audio("Boss_Hurt");
            visualGO.AddComponent<GluttonyAnimationRelay>().boss = brain;
            return root;
        }
        static void ConfigureHealth(MonoBehaviour health, int maximum, SpriteRenderer renderer)
        {
            if (health == null) throw new InvalidOperationException("Health component is missing.");
            var serialized = new SerializedObject(health);
            var max = serialized.FindProperty("maxHealth");
            if (max == null) throw new InvalidOperationException("Your Health script has no serialized maxHealth field. Configure it manually or provide its current source.");
            max.intValue = maximum;
            var immunity = serialized.FindProperty("invulnerabilityDuration"); if (immunity != null) immunity.floatValue = 0.18f;
            var renderers = serialized.FindProperty("blinkRenderers");
            if (renderers != null && renderers.isArray) { renderers.arraySize = 1; renderers.GetArrayElementAtIndex(0).objectReferenceValue = renderer; }
            serialized.ApplyModifiedProperties();
        }
        static Dictionary<string, AnimationClip> BuildClips()
        {
            var clips = new Dictionary<string, AnimationClip>();
            Sprite[] walk = Frames("Walk"), claw = Frames("Claw"), jump = Frames("Jump"), acid = Frames("Acid");
            float[] walkTimes = { .07f,.06f,.08f,.07f,.06f,.06f,.05f,.04f,.05f,.04f,.05f,.05f,.07f,.06f,.08f,.07f,.06f,.06f,.05f,.04f,.05f,.04f,.05f,.05f };
            float[] clawTimes = { .1f,.1f,.1f,.12f,.12f,.06f,.06f,.06f,.1f,.1f,.1f,.3f };
            clips["Idle"] = GluttonyLocomotionBuilder.BuildIdle();
            clips["Walk"] = Clip("Walk", walk, walkTimes, true, 1.75f, Event(.01f, "BossFootstep"), Event(.69f, "BossFootstep"));
            clips["Run"] = GluttonyLocomotionBuilder.BuildRun();
            clips["BellyBash"] = GluttonyLocomotionBuilder.BuildBellyBash();
            clips["Claw"] = Clip("Claw", claw, clawTimes, false, 1.75f * 365f / 253f, Event(.54f, "BossClawOpen"), Event(.72f, "BossClawClose"), Event(1.28f, "BossActionEnd"));
            clips["Acid"] = Clip("Acid", acid, Enumerable.Repeat(1f / 12, acid.Length).ToArray(), false, 1.75f * 365f / 342f, Event(0.42f, "BossAcidRelease"), Event(.98f, "BossActionEnd"));
            float scale = 1.75f * 365f / 273f;
            clips["JumpStart"] = Clip("JumpStart", jump.Take(3).ToArray(), new[] {.12f,.12f,.12f}, false, scale, Event(.34f, "BossLaunch"));
            clips["JumpRise"] = Clip("JumpRise", jump.Skip(3).Take(3).ToArray(), new[] {.11f,.11f,.11f}, true, scale);
            clips["JumpFall"] = Clip("JumpFall", jump.Skip(6).Take(4).ToArray(), new[] {.09f,.09f,.09f,.14f}, true, scale);
            clips["Land"] = Clip("Land", jump.Skip(10).ToArray(), new[] {.10f,.14f,.12f,.12f,.10f,.15f}, false, scale, Event(.71f, "BossActionEnd"));
            return clips;
        }
        static AnimationEvent Event(float time, string method) => new AnimationEvent { time = time, functionName = method };
        internal static AnimationClip Clip(string name, Sprite[] frames, float[] durations, bool loop, float scale, params AnimationEvent[] events)
        {
            if (frames.Length == 0 || frames.Length != durations.Length || frames.Any(x => x == null)) throw new InvalidOperationException("Invalid sprite sequence: " + name);
            string path = Generated + "/" + name + ".anim";
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip == null) { clip = new AnimationClip(); AssetDatabase.CreateAsset(clip, path); }
            clip.ClearCurves(); clip.frameRate = 60; clip.name = name;
            var keys = new List<ObjectReferenceKeyframe>(); float time = 0;
            for (int i = 0; i < frames.Length; i++) { keys.Add(new ObjectReferenceKeyframe { time = time, value = frames[i] }); time += durations[i]; }
            keys.Add(new ObjectReferenceKeyframe { time = time, value = frames[frames.Length - 1] });
            AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), keys.ToArray());
            foreach (string axis in new[] {"x", "y"}) AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Transform), "m_LocalScale." + axis), AnimationCurve.Constant(0, time, scale));
            var settings = AnimationUtility.GetAnimationClipSettings(clip); settings.loopTime = loop; AnimationUtility.SetAnimationClipSettings(clip, settings);
            AnimationUtility.SetAnimationEvents(clip, events); EditorUtility.SetDirty(clip); return clip;
        }
        static AnimatorController BuildController(Dictionary<string, AnimationClip> clips)
        {
            string path = Generated + "/Gluttony_Boss.controller";
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(path);
            AnimatorStateMachine sm = controller.layers[0].stateMachine;
            foreach (ChildAnimatorState state in sm.states) sm.RemoveState(state.state);
            foreach (AnimatorStateTransition transition in sm.anyStateTransitions) sm.RemoveAnyStateTransition(transition);
            controller.parameters = new[] { new AnimatorControllerParameter { name = "Mode", type = AnimatorControllerParameterType.Int, defaultInt = 0 } };
            string[] names = {"Idle", "Walk", "Run", "Claw", "Acid", "JumpStart", "JumpRise", "JumpFall", "Land", "BellyBash"};
            for (int i = 0; i < names.Length; i++)
            {
                AnimatorState state = sm.AddState(names[i], new Vector3(300 + i % 3 * 220, 100 + i / 3 * 130)); state.motion = clips[names[i]];
                if (i == 0) sm.defaultState = state;
                AnimatorStateTransition transition = sm.AddAnyStateTransition(state); transition.canTransitionToSelf = false;
                transition.hasExitTime = false; transition.duration = 0; transition.hasFixedDuration = true;
                transition.AddCondition(AnimatorConditionMode.Equals, i, "Mode");
            }
            GluttonyLocomotionBuilder.ConfigureRunController(controller);
            EditorUtility.SetDirty(controller); EditorUtility.SetDirty(sm); return controller;
        }
    }
}
#endif
