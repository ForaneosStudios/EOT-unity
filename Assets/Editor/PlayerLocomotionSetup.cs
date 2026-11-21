#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PlayerLocomotionSetup
{
    private const string Folder = "Assets/PlayerLocomotionGenerated";

    [MenuItem("Tools/Player/Fix Walk and Run Continuity")]
    private static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { Fail("Exit Play Mode first."); return; }
        GameObject selected = Selection.activeGameObject;
        PlayerAttack attack = selected != null ? selected.GetComponentInParent<PlayerAttack>() : null;
        if (attack == null && selected != null) attack = selected.GetComponentInChildren<PlayerAttack>(true);
        if (attack == null || EditorUtility.IsPersistent(attack) || !attack.gameObject.scene.IsValid())
        { Fail("Select your Player instance in Hierarchy. PlayerAttack must be present."); return; }
        var attackData = new SerializedObject(attack);
        var animatorField = attackData.FindProperty("animator");
        Animator animator = animatorField != null ? animatorField.objectReferenceValue as Animator : null;
        if (animator == null)
            foreach (Animator candidate in attack.GetComponentsInChildren<Animator>(true))
                if (candidate.runtimeAnimatorController != null) { animator = candidate; break; }
        if (animator == null) { Fail("Assign Animator in PlayerAttack > References."); return; }
        RuntimeAnimatorController runtime = animator.runtimeAnimatorController;
        AnimatorOverrideController overrides = runtime as AnimatorOverrideController;
        var replacements = new List<KeyValuePair<AnimationClip, AnimationClip>>();
        if (overrides != null)
        {
            overrides.GetOverrides(replacements);
            runtime = overrides.runtimeAnimatorController;
        }
        AnimatorController original = runtime as AnimatorController;
        if (original == null) { Fail("Animator needs an AnimatorController or a single AnimatorOverrideController."); return; }
        if (!HasBool(original, "Walking") || !HasBool(original, "MVP_Running"))
        { Fail("Controller needs the bool parameters Walking and MVP_Running."); return; }
        var states = new List<AnimatorState>();
        Collect(original.layers[0].stateMachine, states);
        AnimatorState idle = Find(states, "MVP_Idle");
        AnimatorState walk = Find(states, "Walking");
        AnimatorState run = Find(states, "MVP_Running");
        if (idle == null || walk == null || run == null)
        { Fail("Base layer needs exactly one MVP_Idle, Walking and MVP_Running state."); return; }
        if (walk.motion == null || run.motion == null)
        { Fail("Walking and MVP_Running must have animation motions assigned."); return; }

        if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "PlayerLocomotionGenerated");
        string path = AssetDatabase.GenerateUniqueAssetPath(Folder + "/PlayerLocomotion.controller");
        if (!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(original), path))
        { Fail("Could not copy the current controller."); return; }
        AnimatorController copy = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        states.Clear();
        Collect(copy.layers[0].stateMachine, states);
        idle = Find(states, "MVP_Idle"); walk = Find(states, "Walking"); run = Find(states, "MVP_Running");
        var locomotion = new HashSet<AnimatorState> { idle, walk, run };
        foreach (AnimatorState state in locomotion)
            foreach (AnimatorStateTransition transition in state.transitions)
                if (locomotion.Contains(transition.destinationState)) state.RemoveTransition(transition);
        RemoveAnyStateLocomotion(copy.layers[0].stateMachine, locomotion);

        // All conditions are exclusive, avoiding an intermediate walk when starting to run.
        Add(idle, walk, true, false);
        Add(idle, run, true, true);
        Add(walk, idle, false, null);
        Add(walk, run, true, true);
        Add(run, idle, false, null);
        Add(run, walk, true, false);
        EditorUtility.SetDirty(copy);
        foreach (AnimatorState state in locomotion) EditorUtility.SetDirty(state);

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Fix Player Walk and Run Continuity");
        Undo.RecordObject(animator, "Assign locomotion controller copy");
        if (overrides != null)
        {
            var updated = new AnimatorOverrideController(copy);
            updated.ApplyOverrides(replacements);
            AssetDatabase.CreateAsset(updated, AssetDatabase.GenerateUniqueAssetPath(Folder + "/PlayerLocomotion.overrideController"));
            animator.runtimeAnimatorController = updated;
        }
        else animator.runtimeAnimatorController = copy;
        if (animator.GetComponent<PlayerLocomotionContinuity>() == null)
            Undo.AddComponent<PlayerLocomotionContinuity>(animator.gameObject);
        PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
        EditorUtility.SetDirty(animator);
        EditorSceneManager.MarkSceneDirty(attack.gameObject.scene);
        AssetDatabase.SaveAssets();
        Undo.CollapseUndoOperations(group);
        EditorUtility.DisplayDialog("Player Locomotion", "Applied. Save the scene with Ctrl+S and test. The previous controller and animation clips are unchanged. Ctrl+Z undoes the scene changes.", "OK");
    }

    private static void Add(AnimatorState from, AnimatorState to, bool moving, bool? running)
    {
        AnimatorStateTransition transition = from.AddTransition(to);
        transition.hasExitTime = false;
        transition.hasFixedDuration = true;
        transition.duration = 0f;
        transition.offset = 0f;
        transition.canTransitionToSelf = false;
        transition.AddCondition(moving ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, "Walking");
        if (running.HasValue)
            transition.AddCondition(running.Value ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, "MVP_Running");
        EditorUtility.SetDirty(transition);
    }

    private static void RemoveAnyStateLocomotion(AnimatorStateMachine machine, HashSet<AnimatorState> locomotion)
    {
        foreach (AnimatorStateTransition transition in machine.anyStateTransitions)
            if (locomotion.Contains(transition.destinationState)) machine.RemoveAnyStateTransition(transition);
        foreach (var child in machine.stateMachines) RemoveAnyStateLocomotion(child.stateMachine, locomotion);
    }

    private static bool HasBool(AnimatorController controller, string name)
    {
        foreach (var parameter in controller.parameters)
            if (parameter.name == name && parameter.type == AnimatorControllerParameterType.Bool) return true;
        return false;
    }
    private static AnimatorState Find(List<AnimatorState> states, string name)
    {
        AnimatorState found = null;
        foreach (AnimatorState state in states)
            if (state.name == name) { if (found != null) return null; found = state; }
        return found;
    }
    private static void Collect(AnimatorStateMachine machine, List<AnimatorState> states)
    {
        foreach (var state in machine.states) states.Add(state.state);
        foreach (var child in machine.stateMachines) Collect(child.stateMachine, states);
    }
    private static void Fail(string message)
    { EditorUtility.DisplayDialog("Player Locomotion", message + "\nNo scene changes applied.", "OK"); }
}
#endif
