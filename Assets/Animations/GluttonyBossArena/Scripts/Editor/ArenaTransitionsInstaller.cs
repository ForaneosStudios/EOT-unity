#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using TMPro;
namespace Echoes.GluttonyArena.Editor
{
    public static class ArenaTransitionsInstaller
    {
        [MenuItem("Tools/Gluttony Boss Arena/Configure Transitions And Entrance")]
        public static void ConfigureSelected()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Message("Exit Play Mode first."); return; }
            var selected = Selection.activeGameObject;
            var arena = selected != null ? selected.GetComponentInParent<BossArenaController2D>() : null;
            if (arena == null && selected != null)
            { var portal = selected.GetComponent<ArenaEntrancePortal2D>(); if (portal != null) arena = portal.arena; }
            if (arena == null || EditorUtility.IsPersistent(arena)) { Message("Select GluttonyBossArena, its boss, or its entrance in Hierarchy."); return; }
            if (arena.player == null || arena.bossRoot == null || arena.bossReturnPoint == null)
            { Message("Assign Player, Boss Root and Boss Return Point on the existing arena first."); return; }
            Undo.RecordObject(arena, "Arena transition setup");
            var motion = arena.GetComponent<ArenaBossTransition2D>();
            if (motion == null) motion = Undo.AddComponent<ArenaBossTransition2D>(arena.gameObject);
            Undo.RecordObject(motion, "Boss departure and arrival"); motion.arena = arena;
            arena.bossTransition = motion; arena.animateFirstArrival = true; Persist(motion); Persist(arena);
            var inputLock = arena.player.GetComponent<ArenaPlayerTransitionLock>();
            if (inputLock == null) inputLock = Undo.AddComponent<ArenaPlayerTransitionLock>(arena.player.gameObject);
            Undo.RecordObject(inputLock, "Player cinematic lock"); inputLock.player = arena.player;
            if (string.IsNullOrEmpty(inputLock.neutralState))
            {
                var animator = arena.player.GetComponentInChildren<Animator>(true);
                var controller = animator != null ? animator.runtimeAnimatorController as AnimatorController : null;
                if (controller != null) inputLock.neutralState = FindIdle(controller.layers[0].stateMachine, controller.layers[0].name + ".");
            }
            Persist(inputLock);
            int portals = 0, themed = 0, conflicts = 0;
            var theme = ReadMenuTheme();
            foreach (var portal in UnityEngine.Object.FindObjectsByType<ArenaEntrancePortal2D>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (portal.arena != arena) continue;
                Undo.RecordObject(portal, "Arena entrance loading and lock"); portal.player = arena.player;
                portal.transitionLock = inputLock; portal.showLoadingScreen = true;
                if (portal.destination == null)
                    portal.destination = arena.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "ArenaSpawnPoint");
                var trigger = portal.GetComponent<BoxCollider2D>();
                if (trigger != null) { Undo.RecordObject(trigger, "Arena entrance trigger"); trigger.isTrigger = true; Persist(trigger); }
                bool copied = CopyTheme(theme, portal);
                if (copied || portal.loadingBackground != null || portal.loadingBarFrameSprite != null) themed++;
                // A legacy DoorPassage on the same door must not also react to E.
                foreach (var behaviour in portal.GetComponents<MonoBehaviour>())
                    if (behaviour != null && behaviour.GetType().Name == "DoorPassage" && behaviour.enabled)
                    { Undo.RecordObject(behaviour, "Disable duplicate entrance handler"); behaviour.enabled = false; Persist(behaviour); conflicts++; }
                // Builder-created triggers are separate GameObjects centered on the original door.
                foreach (var behaviour in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                    if (behaviour == null || !behaviour.enabled || behaviour.GetType().Name != "DoorPassage" || behaviour.gameObject == portal.gameObject) continue;
                    var collider = behaviour.GetComponent<Collider2D>();
                    if (collider != null && trigger != null && Vector2.Distance(collider.bounds.center, trigger.bounds.center) < .5f)
                    { Undo.RecordObject(behaviour, "Disable duplicate door passage"); behaviour.enabled = false; Persist(behaviour); conflicts++; }
                }
                if (portal.destination == null) Debug.LogWarning("Assign ArenaSpawnPoint as Destination on " + portal.name, portal);
                Persist(portal); EditorSceneManager.MarkSceneDirty(portal.gameObject.scene); portals++;
            }
            var brain = ArenaReflection.Named(arena.bossRoot, "GluttonyBoss2D");
            if (!(brain is IArenaBossPresentation)) Debug.LogWarning("Import the updated GluttonyBossCombat package too: the current boss does not implement IArenaBossPresentation.", arena);
            if (string.IsNullOrEmpty(inputLock.neutralState)) Debug.LogWarning("Player Idle was not found automatically. Set Neutral State on Arena Player Transition Lock to its full Animator path.", inputLock);
            EditorSceneManager.MarkSceneDirty(arena.gameObject.scene); EditorSceneManager.MarkSceneDirty(arena.player.gameObject.scene);
            AssetDatabase.SaveAssets(); Selection.activeGameObject = arena.gameObject;
            Message("Configured departure, falling return and initial entrance. Updated " + portals + " portal(s); menu artwork copied to " + themed + "; duplicate DoorPassage handlers disabled: " + conflicts + ". Save with Ctrl+S. " +
                (portals == 0 ? "Assign the existing portal's Arena field to this arena, then run again. " : "") +
                (themed == 0 ? "If the loading artwork is missing, assign Loading Background / Font / Fill / Bar Frame on the portal; a black/red fallback works meanwhile. " : "") +
                "Test entry, held attack buttons, both waves, death and respawn in Play Mode.");
        }
        static string FindIdle(AnimatorStateMachine machine, string prefix)
        {
            var idle = machine.states.OrderBy(s => s.state.name.Length).FirstOrDefault(s => s.state.name.IndexOf("idle", StringComparison.OrdinalIgnoreCase) >= 0);
            if (idle.state != null) return prefix + idle.state.name;
            foreach (var child in machine.stateMachines)
            { string path = FindIdle(child.stateMachine, prefix + child.stateMachine.name + "."); if (!string.IsNullOrEmpty(path)) return path; }
            return null;
        }
        sealed class Theme { public UnityEngine.Object background, font, fill, frame; }
        static Theme ReadMenuTheme()
        {
            foreach (var b in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (b != null && b.GetType().Name == "CinematicIntroController")
                {
                    var so = new SerializedObject(b);
                    return new Theme {background = so.FindProperty("loadingBackground")?.objectReferenceValue,
                        font = so.FindProperty("loadingFont")?.objectReferenceValue, fill = so.FindProperty("loadingFillSprite")?.objectReferenceValue,
                        frame = so.FindProperty("loadingBarFrameSprite")?.objectReferenceValue};
                }
            // Inspect serialized scene data only. Do not open or run the menu scene.
            string scriptGuid = null;
            foreach (string guid in AssetDatabase.FindAssets("CinematicIntroController t:MonoScript", new[] {"Assets"}))
            {
                var script = AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(guid));
                if (script != null && script.GetClass() != null && script.GetClass().Name == "CinematicIntroController") { scriptGuid = guid; break; }
            }
            if (scriptGuid == null) return null;
            foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] {"Assets"}))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!File.Exists(path)) continue;
                string text = File.ReadAllText(path);
                foreach (string block in Regex.Split(text, @"(?m)^--- "))
                    if (Regex.IsMatch(block, @"m_Script:.*guid:\s*" + Regex.Escape(scriptGuid)))
                    {
                        var theme = new Theme {background = Reference(block, "loadingBackground"), font = Reference(block, "loadingFont"),
                            fill = Reference(block, "loadingFillSprite"), frame = Reference(block, "loadingBarFrameSprite")};
                        if (theme.background != null || theme.frame != null || theme.font != null) return theme;
                    }
            }
            return null;
        }
        static UnityEngine.Object Reference(string block, string field)
        {
            var match = Regex.Match(block, @"(?m)^\s{2}" + Regex.Escape(field) + @":\s*\{fileID:\s*(-?\d+),\s*guid:\s*([a-fA-F0-9]+)");
            if (!match.Success || !long.TryParse(match.Groups[1].Value, out long target)) return null;
            string path = AssetDatabase.GUIDToAssetPath(match.Groups[2].Value);
            if (string.IsNullOrEmpty(path)) return null;
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
                if (asset != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string _, out long identifier) && identifier == target) return asset;
            return null;
        }
        static bool CopyTheme(Theme theme, ArenaEntrancePortal2D portal)
        {
            if (theme == null) return false;
            bool copied = false;
            if (portal.loadingBackground == null && theme.background is Sprite background) { portal.loadingBackground = background; copied = true; }
            if (portal.loadingFont == null && theme.font is TMP_FontAsset font) { portal.loadingFont = font; copied = true; }
            if (portal.loadingFillSprite == null && theme.fill is Sprite fill) { portal.loadingFillSprite = fill; copied = true; }
            if (portal.loadingBarFrameSprite == null && theme.frame is Sprite frame) { portal.loadingBarFrameSprite = frame; copied = true; }
            return copied;
        }
        static void Persist(UnityEngine.Object obj) { EditorUtility.SetDirty(obj); if (PrefabUtility.IsPartOfPrefabInstance(obj)) PrefabUtility.RecordPrefabInstancePropertyModifications(obj); }
        static void Message(string text) => EditorUtility.DisplayDialog("Arena Transitions", text, "OK");
    }
}
#endif
