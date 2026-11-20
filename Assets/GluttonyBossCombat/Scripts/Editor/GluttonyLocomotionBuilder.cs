#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using Echoes.GluttonyArena;

namespace Echoes.GluttonyBossCombat.Editor
{
    public static class GluttonyLocomotionBuilder
    {
        const string Root = "Assets/GluttonyBossCombat";
        public const float BodyScale = 1.75f * 365f / 342f;
        public static Sprite[] IdleFrames() => Frames("IdleBelly", 8);
        static Sprite[] Frames(string folder, int count)
        {
            string directory = Root + "/Sprites/" + folder;
            if (!Directory.Exists(directory)) throw new InvalidOperationException("Copy the entire updated folder into Assets. Missing " + directory);
            Sprite[] sprites = Directory.GetFiles(directory, "*.png").OrderBy(p => p, StringComparer.Ordinal)
                .Select(p => AssetDatabase.LoadAssetAtPath<Sprite>(p.Replace('\\', '/'))).ToArray();
            if (sprites.Length != count || sprites.Any(p => p == null)) throw new InvalidOperationException("Expected " + count + " imported sprites in " + directory);
            return sprites;
        }
        public static void ImportFrames()
        {
            foreach (string folder in new[] { "IdleBelly", "BellyBash", "Walk" })
            {
                string directory = Root + "/Sprites/" + folder;
                if (!Directory.Exists(directory)) throw new InvalidOperationException("Missing " + directory);
                foreach (string path in Directory.GetFiles(directory, "*.png"))
                {
                    string asset = path.Replace('\\', '/'); AssetDatabase.ImportAsset(asset);
                    var importer = AssetImporter.GetAtPath(asset) as TextureImporter;
                    if (importer == null) throw new InvalidOperationException("Cannot import " + asset);
                    importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
                    importer.spritePixelsPerUnit = 128; importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = false; importer.filterMode = FilterMode.Bilinear;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;
                    var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
                    settings.spriteAlignment = (int)SpriteAlignment.Custom; settings.spritePivot = new Vector2(.5f, .0859375f);
                    importer.SetTextureSettings(settings); importer.SaveAndReimport();
                }
            }
            IdleFrames(); Frames("BellyBash", 12); Frames("Walk", 24);
        }
        public static AnimationClip BuildIdle() => GluttonyBossInstaller.Clip("Idle", IdleFrames(),
            Enumerable.Repeat(.22f, 8).ToArray(), true, BodyScale);

        public static AnimationClip BuildRun()
        {
            // Restore the original run from before the experimental run/hop sheets.
            float[] walkTimes = {.07f,.06f,.08f,.07f,.06f,.06f,.05f,.04f,.05f,.04f,.05f,.05f,
                .07f,.06f,.08f,.07f,.06f,.06f,.05f,.04f,.05f,.04f,.05f,.05f};
            return GluttonyBossInstaller.Clip("Run", Frames("Walk", 24), walkTimes.Select(t => t / 1.55f).ToArray(), true, 1.75f,
                Event(.01f, "BossFootstep"), Event(.69f / 1.55f, "BossFootstep"));
        }
        public static AnimationClip BuildBellyBash() => GluttonyBossInstaller.Clip("BellyBash", Frames("BellyBash", 12),
            new[] {.1f,.1f,.1f,.1f,.1f,.06f,.08f,.08f,.08f,.1f,.12f,.18f}, false, BodyScale,
            Event(.02f, "BossBellyWindup"), Event(.56f, "BossBellyOpen"), Event(.72f, "BossBellyClose"), Event(1.18f, "BossActionEnd"));
        static AnimationEvent Event(float time, string function) => new AnimationEvent {time = time, functionName = function};

        [MenuItem("Tools/Gluttony Boss/Update Original Run Idle And Second Melee")]
        public static void UpdateFeatures() => Apply(true, true);
        [MenuItem("Tools/Gluttony Boss/Update Idle And Run In Selected Boss")]
        public static void UpdateSelected() => Apply(true, false);
        [MenuItem("Tools/Gluttony Boss/Update Run Only In Selected Boss")]
        public static void UpdateRunOnly() => Apply(false, false);

        static void Apply(bool includeIdle, bool includeAttack)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Message("Exit Play Mode first."); return; }
            GameObject selected = Selection.activeGameObject;
            var boss = selected != null ? selected.GetComponentInParent<GluttonyBoss2D>() : null;
            if (boss == null && selected != null)
            {
                var arena = selected.GetComponentInParent<BossArenaController2D>();
                if (arena != null && arena.bossRoot != null) boss = arena.bossRoot.GetComponent<GluttonyBoss2D>();
            }
            if (boss == null || EditorUtility.IsPersistent(boss)) { Message("Select Boss_Gluttony or its arena in Hierarchy."); return; }
            var controller = boss.animator != null ? boss.animator.runtimeAnimatorController as AnimatorController : null;
            if (controller == null) { Message("Select the installed boss with its generated Animator Controller."); return; }
            try
            {
                var machine = controller.layers[0].stateMachine;
                if (!controller.parameters.Any(p => p.name == "Mode" && p.type == AnimatorControllerParameterType.Int))
                    throw new InvalidOperationException("The installed controller must have an integer Mode parameter.");
                if (includeAttack && machine.anyStateTransitions.Any(t => t.destinationState != null && t.destinationState.name != "BellyBash" &&
                    t.conditions.Any(c => c.parameter == "Mode" && c.mode == AnimatorConditionMode.Equals && Mathf.Approximately(c.threshold, 9))))
                    throw new InvalidOperationException("Mode 9 is already used by another state. Keep a copy of that custom controller before adapting it.");
                ImportFrames(); Directory.CreateDirectory(Root + "/Generated"); AssetDatabase.Refresh();
                AnimationClip idle = includeIdle ? BuildIdle() : null, run = BuildRun();
                foreach (var layer in controller.layers) BindLocomotion(layer.stateMachine, idle, run);
                ConfigureRunController(controller);
                if (includeAttack)
                {
                    var state = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == "BellyBash");
                    if (state == null) state = machine.AddState("BellyBash", new Vector3(300, 490));
                    Undo.RecordObject(state, "Gluttony second melee"); state.motion = BuildBellyBash();
                    state.speed = 1; state.speedParameterActive = false;
                    var transition = machine.anyStateTransitions.FirstOrDefault(t => t.destinationState == state &&
                        t.conditions.Any(c => c.parameter == "Mode" && c.mode == AnimatorConditionMode.Equals && Mathf.Approximately(c.threshold, 9)));
                    if (transition == null)
                    {
                        transition = machine.AddAnyStateTransition(state);
                        transition.AddCondition(AnimatorConditionMode.Equals, 9, "Mode");
                    }
                    transition.canTransitionToSelf = false; transition.hasExitTime = false;
                    transition.duration = 0; transition.hasFixedDuration = true;
                    EditorUtility.SetDirty(transition); EditorUtility.SetDirty(state); EditorUtility.SetDirty(machine);
                    var relay = boss.animator.GetComponent<GluttonyAnimationRelay>();
                    if (relay == null) relay = Undo.AddComponent<GluttonyAnimationRelay>(boss.animator.gameObject);
                    Undo.RecordObject(relay, "Gluttony animation events"); relay.boss = boss;
                    Undo.RecordObject(boss, "Enable second melee"); boss.enableBellyBash = true;
                    if (boss.bellyWindupSound == null) boss.bellyWindupSound = boss.clawWhoosh;
                    if (boss.bellyImpactSound == null) boss.bellyImpactSound = boss.slamImpact;
                    Persist(relay); Persist(boss);
                }
                if (includeIdle && boss.visual != null)
                {
                    Undo.RecordObject(boss.visual, "Gluttony idle pose"); Undo.RecordObject(boss.visual.transform, "Gluttony idle scale");
                    boss.visual.sprite = IdleFrames()[0]; boss.visual.transform.localScale = new Vector3(BodyScale, BodyScale, 1);
                    Persist(boss.visual); Persist(boss.visual.transform);
                }
                EditorUtility.SetDirty(controller); AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(boss.gameObject.scene);
                Message(includeAttack ? "Original run restored, hands-on-belly Idle and second melee connected. Health, movement speeds and arena placement were preserved. Save with Ctrl+S and test both melee attacks in Play Mode."
                    : "Original run restored and requested Idle updated. Save with Ctrl+S. Use Update Original Run Idle And Second Melee to also connect the new attack.");
            }
            catch (Exception exception) { Debug.LogException(exception); Message(exception.Message); }
        }
        static void Persist(UnityEngine.Object target)
        {
            EditorUtility.SetDirty(target);
            if (PrefabUtility.IsPartOfPrefabInstance(target)) PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        }
        static void BindLocomotion(AnimatorStateMachine machine, AnimationClip idle, AnimationClip run)
        {
            foreach (var child in machine.states)
            {
                if (child.state.name != "Idle" && child.state.name != "Run") continue;
                if (child.state.name == "Idle" && idle == null) continue;
                Undo.RecordObject(child.state, "Gluttony locomotion"); child.state.motion = child.state.name == "Idle" ? idle : run;
                child.state.speed = 1; child.state.speedParameterActive = false; EditorUtility.SetDirty(child.state);
            }
            foreach (var child in machine.stateMachines) BindLocomotion(child.stateMachine, idle, run);
        }
        public static void ConfigureRunController(AnimatorController controller)
        {
            foreach (var layer in controller.layers) DisableRunSpeedParameter(layer.stateMachine);
            EditorUtility.SetDirty(controller);
        }
        static void DisableRunSpeedParameter(AnimatorStateMachine machine)
        {
            foreach (var child in machine.states)
                if (child.state.name == "Run") { child.state.speed = 1; child.state.speedParameterActive = false; EditorUtility.SetDirty(child.state); }
            foreach (var child in machine.stateMachines) DisableRunSpeedParameter(child.stateMachine);
        }
        static void Message(string message) => EditorUtility.DisplayDialog("Gluttony Boss Update", message, "OK");
    }
}
#endif
