using System;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SoulAbsorptionUpgradeTool
{
    [MenuItem("Tools/Player/Upgrade Soul Absorption On Selected Player")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        GameObject selected = Selection.activeGameObject;
        PlayerSoulAbsorption absorption = selected != null
            ? selected.GetComponentInChildren<PlayerSoulAbsorption>(true) : null;
        if (absorption == null && selected != null)
        {
            Health health = selected.GetComponentInParent<Health>();
            if (health != null) absorption = health.GetComponentInChildren<PlayerSoulAbsorption>(true);
        }
        if (absorption == null)
        {
            EditorUtility.DisplayDialog("Soul Absorption", "Select your Player in the scene first.", "OK");
            return;
        }
        Animator animator = absorption.GetComponent<Animator>();
        RuntimeAnimatorController runtime = animator.runtimeAnimatorController;
        while (runtime is AnimatorOverrideController overrides)
            runtime = overrides.runtimeAnimatorController;
        AnimatorController controller = runtime as AnimatorController;
        if (controller == null)
        {
            EditorUtility.DisplayDialog("Soul Absorption", "The Player needs an Animator Controller.", "OK");
            return;
        }
        SerializedObject data = new SerializedObject(absorption);
        if (data.FindProperty("absorptionDuration") == null ||
            data.FindProperty("failedAbsorptionUseLoss") == null)
        {
            EditorUtility.DisplayDialog("Soul Absorption", "Replace Assets/Scripts/PlayerSoulAbsorption.cs from this ZIP first, then wait for Unity to compile. No changes applied.", "OK");
            return;
        }
        string success = data.FindProperty("absorbState").stringValue;
        string failure = data.FindProperty("failedAbsorbState").stringValue;
        var available = new System.Collections.Generic.List<StateEntry>();
        // Runtime PlayerSoulAbsorption plays on layer zero.
        if (controller.layers.Length > 0)
            CollectStates(controller.layers[0].stateMachine, controller.layers[0].stateMachine.name, available);
        StateEntry successEntry = ResolveState(available, success, "Player_AbsorbSoul");
        StateEntry failureEntry = ResolveState(available, failure, "Player_AbsorbSoul_Failed");
        if (successEntry == null || failureEntry == null || successEntry.state == failureEntry.state)
        {
            string details = "Controller: " + AssetDatabase.GetAssetPath(controller) + "\n" +
                "Absorb State: '" + success + "'\nFailed Absorb State: '" + failure + "'\nStates on layer 0:\n";
            foreach (StateEntry entry in available)
                details += entry.path + " | Motion: " + (entry.state.motion != null ? entry.state.motion.name : "None") + "\n";
            Debug.LogWarning("Soul Absorption: cannot uniquely identify both absorption states. No changes applied.\n" + details, absorption);
            EditorUtility.DisplayDialog("Soul Absorption", "Could not uniquely identify both absorption states in the selected Player's Controller. No changes applied. The Console lists the actual states and Controller; send that message if needed.", "OK");
            return;
        }
        var states = new[] { successEntry.state, failureEntry.state };
        const string parameterName = "SoulAbsorptionSpeed";
        foreach (var parameter in controller.parameters)
            if (parameter.name == parameterName && parameter.type != AnimatorControllerParameterType.Float)
            {
                EditorUtility.DisplayDialog("Soul Absorption", "SoulAbsorptionSpeed already exists with a different type. No changes applied.", "OK");
                return;
            }
        string controllerPath = AssetDatabase.GetAssetPath(controller);
        string backup = Path.Combine("CombatFixBackups", "SoulAbsorption", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
        Directory.CreateDirectory(backup);
        File.Copy(controllerPath, Path.Combine(backup, Path.GetFileName(controllerPath)), true);
        if (File.Exists(controllerPath + ".meta"))
            File.Copy(controllerPath + ".meta", Path.Combine(backup, Path.GetFileName(controllerPath) + ".meta"), true);
        Undo.RecordObject(controller, "Upgrade Soul Absorption");
        bool exists = false;
        foreach (var parameter in controller.parameters)
            if (parameter.name == parameterName) exists = true;
        if (!exists)
            controller.AddParameter(new AnimatorControllerParameter
            {
                name = parameterName, type = AnimatorControllerParameterType.Float, defaultFloat = 1f
            });
        foreach (AnimatorState state in states)
        {
            Undo.RecordObject(state, "Set Absorption Speed Multiplier");
            state.speedParameter = parameterName;
            state.speedParameterActive = true;
            EditorUtility.SetDirty(state);
        }
        Undo.RecordObject(absorption, "Set Soul Absorption Timing");
        data.FindProperty("absorbState").stringValue = successEntry.path;
        data.FindProperty("failedAbsorbState").stringValue = failureEntry.path;
        data.FindProperty("absorptionDuration").floatValue = 1.2f;
        data.FindProperty("failedAbsorptionUseLoss").intValue = 3;
        data.ApplyModifiedProperties();
        PrefabUtility.RecordPrefabInstancePropertyModifications(absorption);
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        if (absorption.gameObject.scene.IsValid())
            EditorSceneManager.MarkSceneDirty(absorption.gameObject.scene);
        EditorUtility.DisplayDialog("Soul Absorption", "Updated absorption states and selected Player. Duration: 1.2 seconds. Failure: -3 uses. Save the scene (Ctrl+S). Controller backup: " + backup, "OK");
    }

    private sealed class StateEntry
    {
        public AnimatorState state;
        public string path;
    }

    private static void CollectStates(AnimatorStateMachine machine, string path,
        System.Collections.Generic.List<StateEntry> result)
    {
        foreach (var child in machine.states)
            result.Add(new StateEntry { state = child.state, path = path + "." + child.state.name });
        foreach (var child in machine.stateMachines)
            CollectStates(child.stateMachine, path + "." + child.stateMachine.name, result);
    }

    private static StateEntry ResolveState(System.Collections.Generic.List<StateEntry> entries,
        string configured, string knownName)
    {
        configured = (configured ?? string.Empty).Trim();
        foreach (StateEntry entry in entries)
            if (entry.path == configured) return entry;

        string shortName = configured;
        int separator = shortName.LastIndexOf('.');
        if (separator >= 0) shortName = shortName.Substring(separator + 1);
        StateEntry match = null;
        int matches = 0;
        foreach (StateEntry entry in entries)
            if (!string.IsNullOrEmpty(shortName) && entry.state.name == shortName)
            {
                match = entry;
                matches++;
            }
        if (matches > 0) return matches == 1 ? match : null;

        matches = 0;
        foreach (StateEntry entry in entries)
            if (entry.state.name == knownName ||
                (entry.state.motion is AnimationClip clip && clip.name == knownName))
            {
                match = entry;
                matches++;
            }
        return matches == 1 ? match : null;
    }
}
