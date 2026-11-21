#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PlayerAudioComboSetup
{
    [MenuItem("Tools/Player/Apply Audio and Combo Fix")]
    private static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { EditorUtility.DisplayDialog("Player Setup", "Exit Play Mode first.", "OK"); return; }
        GameObject selected = Selection.activeGameObject;
        PlayerAttack attack = selected != null ? selected.GetComponentInParent<PlayerAttack>() : null;
        if (attack == null && selected != null) attack = selected.GetComponentInChildren<PlayerAttack>(true);
        if (attack == null)
        { Fail("PlayerAttack was not found under the selected object. Select the Player root in Hierarchy."); return; }
        if (EditorUtility.IsPersistent(attack) || !attack.gameObject.scene.IsValid())
        { Fail("Select a Player instance in Hierarchy, not the prefab asset in Project."); return; }
        var attackData = new SerializedObject(attack);
        Animator animator = attackData.FindProperty("animator").objectReferenceValue as Animator;
        if (animator == null)
        {
            foreach (Animator candidate in attack.GetComponentsInChildren<Animator>(true))
                if (candidate.runtimeAnimatorController != null) { animator = candidate; break; }
        }
        if (animator == null)
        { Fail("No Animator was found. Assign Animator in PlayerAttack > References."); return; }
        RuntimeAnimatorController runtime = animator.runtimeAnimatorController;
        var overrides = new List<KeyValuePair<AnimationClip, AnimationClip>>();
        AnimatorOverrideController overrideController = runtime as AnimatorOverrideController;
        if (overrideController != null)
        {
            overrideController.GetOverrides(overrides);
            runtime = overrideController.runtimeAnimatorController;
        }
        AnimatorController original = runtime as AnimatorController;
        if (original == null)
        { Fail("Animator on " + animator.gameObject.name + " has no supported Controller. Assign its Animator Controller first."); return; }
        PlayerSfx sfx = animator.GetComponent<PlayerSfx>();
        var states = new List<AnimatorState>();
        foreach (var layer in original.layers) Collect(layer.stateMachine, states);
        if (!states.Exists(s => s.name == "Player_Attack1") || !states.Exists(s => s.name == "Player_Attack2"))
        { EditorUtility.DisplayDialog("Player Setup", "Expected Player_Attack1 and Player_Attack2 were not found. No changes applied.", "OK"); return; }

        if (!AssetDatabase.IsValidFolder("Assets/PlayerCombatGenerated"))
            AssetDatabase.CreateFolder("Assets", "PlayerCombatGenerated");
        string path = AssetDatabase.GenerateUniqueAssetPath("Assets/PlayerCombatGenerated/PlayerCombat.controller");
        if (!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(original), path))
        { EditorUtility.DisplayDialog("Player Setup", "Could not copy the Animator Controller. No scene changes applied.", "OK"); return; }
        AnimatorController copy = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        states.Clear();
        foreach (var layer in copy.layers) Collect(layer.stateMachine, states);
        foreach (AnimatorState state in states)
        {
            if (state.name == "Player_Attack1" || state.name == "Player_Attack2")
            {
                state.speed = state.name == "Player_Attack1" ? 1f : 1.1f;
                state.speedParameterActive = false;
            }
            foreach (AnimatorStateTransition transition in state.transitions)
            {
                if (transition.destinationState == null) continue;
                string destination = transition.destinationState.name;
                if (destination != "Player_Attack1" && destination != "Player_Attack2") continue;
                transition.duration = 0f;
                transition.offset = 0f;
                transition.hasExitTime = false;
                transition.canTransitionToSelf = false;
                EditorUtility.SetDirty(transition);
            }
            EditorUtility.SetDirty(state);
        }
        Undo.IncrementCurrentGroup();
        int undo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Apply Player Audio and Combo Fix");
        Undo.RecordObject(animator, "Assign copied controller");
        if (overrideController != null)
        {
            var copiedOverrides = new AnimatorOverrideController(copy);
            copiedOverrides.ApplyOverrides(overrides);
            string overridePath = AssetDatabase.GenerateUniqueAssetPath("Assets/PlayerCombatGenerated/PlayerCombat.overrideController");
            AssetDatabase.CreateAsset(copiedOverrides, overridePath);
            animator.runtimeAnimatorController = copiedOverrides;
        }
        else animator.runtimeAnimatorController = copy;
        SetReference(attack, "animator", animator);
        if (sfx == null) sfx = Undo.AddComponent<PlayerSfx>(animator.gameObject);
        AudioSource effects = Channel(sfx.transform, "PlayerSfxChannel");
        SetReference(sfx, "source", effects);
        Health health = attack.GetComponent<Health>();
        if (health != null)
        {
            var healthData = new SerializedObject(health);
            var damageSource = healthData.FindProperty("damageAudioSource");
            if (damageSource != null && damageSource.objectReferenceValue == null)
                SetReference(health, "damageAudioSource", Channel(attack.transform, "PlayerDamageChannel"));
        }
        var settings = new SerializedObject(attack);
        settings.FindProperty("cooldown").floatValue = 0.12f;
        settings.FindProperty("attackInputBuffer").floatValue = 0.20f;
        settings.FindProperty("comboTransitionTime").floatValue = 0.60f;
        settings.FindProperty("comboInputLimit").floatValue = 0.90f;
        settings.ApplyModifiedProperties();
        PlayerMovement movement = attack.GetComponent<PlayerMovement>();
        if (movement != null) SetReference(movement, "playerAttack", attack);
        PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
        EditorUtility.SetDirty(copy);
        EditorSceneManager.MarkSceneDirty(attack.gameObject.scene);
        AssetDatabase.SaveAssets();
        Undo.CollapseUndoOperations(undo);
        EditorUtility.DisplayDialog("Player Setup", "Applied to selected Player. Original controller and clips are unchanged. Save the scene with Ctrl+S, then test in Play Mode. Scene changes can be undone with Ctrl+Z.", "OK");
    }

    private static void Fail(string reason)
    {
        EditorUtility.DisplayDialog("Player Setup", reason + "\nNo changes applied.", "OK");
    }

    private static void Collect(AnimatorStateMachine machine, List<AnimatorState> result)
    {
        foreach (var child in machine.states) result.Add(child.state);
        foreach (var child in machine.stateMachines) Collect(child.stateMachine, result);
    }

    private static AudioSource Channel(Transform parent, string name)
    {
        Transform existing = parent.Find(name);
        GameObject go;
        if (existing == null)
        {
            go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, "Create player audio channel");
            go.transform.SetParent(parent, false);
        }
        else go = existing.gameObject;
        AudioSource source = go.GetComponent<AudioSource>();
        if (source == null) source = Undo.AddComponent<AudioSource>(go);
        Undo.RecordObject(source, "Configure player audio channel");
        source.enabled = true;
        source.playOnAwake = false;
        source.loop = false;
        source.mute = false;
        source.volume = 1f;
        source.pitch = 1f;
        source.spatialBlend = 0f;
        source.priority = 64;
        PrefabUtility.RecordPrefabInstancePropertyModifications(source);
        return source;
    }

    private static void SetReference(Object target, string property, Object value)
    {
        var data = new SerializedObject(target);
        data.FindProperty(property).objectReferenceValue = value;
        data.ApplyModifiedProperties();
        PrefabUtility.RecordPrefabInstancePropertyModifications(target);
    }
}
#endif
