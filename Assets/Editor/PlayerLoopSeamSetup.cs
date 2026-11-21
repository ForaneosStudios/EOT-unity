#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;

public static class PlayerLoopSeamSetup
{
    [MenuItem("Tools/Player/Fix Walk and Run Clip Loops")]
    private static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Fail("Exit Play Mode first."); return; }
        GameObject selected = Selection.activeGameObject;
        PlayerAttack attack = selected != null ? selected.GetComponentInParent<PlayerAttack>() : null;
        if (attack == null && selected != null) attack = selected.GetComponentInChildren<PlayerAttack>(true);
        if (attack == null || EditorUtility.IsPersistent(attack)) { Fail("Select Player in Hierarchy."); return; }
        var data = new SerializedObject(attack);
        Animator animator = data.FindProperty("animator").objectReferenceValue as Animator;
        if (animator == null)
            foreach (Animator candidate in attack.GetComponentsInChildren<Animator>(true))
                if (candidate.runtimeAnimatorController != null) { animator = candidate; break; }
        if (animator == null) { Fail("Assign Animator in PlayerAttack."); return; }
        var oldOverride = animator.runtimeAnimatorController as AnimatorOverrideController;
        var controller = (oldOverride != null ? oldOverride.runtimeAnimatorController : animator.runtimeAnimatorController) as AnimatorController;
        if (controller == null) { Fail("Expected an AnimatorController or a single AnimatorOverrideController."); return; }
        var states = new List<AnimatorState>();
        Collect(controller.layers[0].stateMachine, states);
        AnimationClip walkKey = null, runKey = null;
        foreach (var state in states)
        {
            if (state.name == "Walking") walkKey = state.motion as AnimationClip;
            if (state.name == "MVP_Running") runKey = state.motion as AnimationClip;
        }
        if (walkKey == null || runKey == null || walkKey == runKey)
        { Fail("Expected separate sprite clips on Walking and MVP_Running."); return; }
        AnimationClip walk = Effective(oldOverride, walkKey);
        AnimationClip run = Effective(oldOverride, runKey);
        // This repair is intentionally limited to the exact exported 56-frame sequences.
        if (!Matches(walk, "MVP_walk_right", 56) || !Matches(run, "MVP_Run1_right", 56))
        { Fail("These clips do not match the original exported 56-frame walk/run sheets. No changes applied. Send the updated clips for review."); return; }
        const string folder = "Assets/PlayerLoopSeamGenerated";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "PlayerLoopSeamGenerated");
        AnimationClip newWalk = Trim(walk, 26, folder + "/Walk_Loop.anim");
        AnimationClip newRun = Trim(run, 45, folder + "/Run_Loop.anim");
        var updated = new AnimatorOverrideController(controller);
        if (oldOverride != null)
        {
            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            oldOverride.GetOverrides(pairs);
            updated.ApplyOverrides(pairs);
        }
        updated[walkKey] = newWalk;
        updated[runKey] = newRun;
        AssetDatabase.CreateAsset(updated, AssetDatabase.GenerateUniqueAssetPath(folder + "/PlayerLoopSeam.overrideController"));
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Repair Player sprite loop seams");
        Undo.RecordObject(animator, "Assign loop repair controller");
        animator.runtimeAnimatorController = updated;
        // The prior phase-transfer component did not solve the reported issue.
        foreach (MonoBehaviour component in animator.GetComponents<MonoBehaviour>())
            if (component != null && component.GetType().Name == "PlayerLocomotionContinuity")
                Undo.DestroyObjectImmediate(component);
        PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
        EditorSceneManager.MarkSceneDirty(attack.gameObject.scene);
        AssetDatabase.SaveAssets();
        Undo.CollapseUndoOperations(group);
        EditorUtility.DisplayDialog("Player Loop Repair", "Applied: walk frames 0-25, run frames 0-44. Original clips are unchanged. Save Ctrl+S and test continuous movement. Ctrl+Z reverts scene changes.", "OK");
    }

    private static AnimationClip Effective(AnimatorOverrideController controller, AnimationClip key)
    { return controller != null && controller[key] != null ? controller[key] : key; }

    private static bool Matches(AnimationClip clip, string sheetName, int count)
    {
        var bindings = AnimationUtility.GetObjectReferenceCurveBindings(clip);
        if (bindings.Length != 1 || bindings[0].propertyName != "m_Sprite"
            || AnimationUtility.GetCurveBindings(clip).Length != 0) return false;
        var keys = AnimationUtility.GetObjectReferenceCurve(clip, bindings[0]);
        if (keys.Length != count || Mathf.Abs(clip.frameRate - 12f) > 0.01f) return false;
        for (int i = 0; i < keys.Length; i++)
        {
            var sprite = keys[i].value as Sprite;
            if (sprite == null || sprite.name != "AutoSpriteAnim_" + i.ToString("000")
                || System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(sprite)) != sheetName
                || Mathf.Abs(keys[i].time - i / 12f) > 0.002f) return false;
        }
        return true;
    }

    private static AnimationClip Trim(AnimationClip source, int count, string path)
    {
        AnimationClip copy = Object.Instantiate(source);
        copy.name = System.IO.Path.GetFileNameWithoutExtension(path);
        var binding = AnimationUtility.GetObjectReferenceCurveBindings(copy)[0];
        var oldKeys = AnimationUtility.GetObjectReferenceCurve(copy, binding);
        float duration = count / source.frameRate;
        var keys = new ObjectReferenceKeyframe[count + 1];
        for (int i = 0; i < count; i++) keys[i] = oldKeys[i];
        // Exact first pose at the seam; original intermediate sprites are retained.
        keys[count] = new ObjectReferenceKeyframe { time = duration, value = oldKeys[0].value };
        AnimationUtility.SetObjectReferenceCurve(copy, binding, keys);
        var events = new List<AnimationEvent>();
        foreach (var e in AnimationUtility.GetAnimationEvents(copy))
            if (e.time < duration - 0.001f) events.Add(e);
        AnimationUtility.SetAnimationEvents(copy, events.ToArray());
        var settings = AnimationUtility.GetAnimationClipSettings(copy);
        settings.startTime = 0f;
        settings.stopTime = duration;
        settings.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(copy, settings);
        AssetDatabase.CreateAsset(copy, AssetDatabase.GenerateUniqueAssetPath(path));
        return copy;
    }

    private static void Collect(AnimatorStateMachine machine, List<AnimatorState> states)
    {
        foreach (var state in machine.states) states.Add(state.state);
        foreach (var child in machine.stateMachines) Collect(child.stateMachine, states);
    }
    private static void Fail(string message) { EditorUtility.DisplayDialog("Player Loop Repair", message, "OK"); }
}
#endif
