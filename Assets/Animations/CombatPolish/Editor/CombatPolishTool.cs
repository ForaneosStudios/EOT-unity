using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed class CombatPolishTool : EditorWindow
{
    float reach = .18f, absorptionSeconds = .9f;
    bool includePrefabs = true;
    string backupRoot;
    readonly HashSet<string> backups = new HashSet<string>();
    readonly HashSet<string> tunedControllers = new HashSet<string>();
    readonly List<string> warnings = new List<string>();
    int enemyCount, playerCount;

    [MenuItem("Tools/Combat Polish/Apply Fixes")]
    public static void Open() => GetWindow<CombatPolishTool>("Combat Polish");
    void OnGUI()
    {
        EditorGUILayout.HelpBox("Exit Play Mode and save your scenes first. Updates the open scenes and optionally all enemy/player prefabs. Creates file backups. Red healing souls skip the player's absorption animation. Existing rewards and controls are preserved.", MessageType.Info);
        reach = EditorGUILayout.Slider("Extra Forward Reach", reach, 0f, .5f);
        absorptionSeconds = EditorGUILayout.Slider("Absorption Seconds", absorptionSeconds, .4f, 2f);
        includePrefabs = EditorGUILayout.Toggle("Include Project Prefabs", includePrefabs);
        if (GUILayout.Button("APPLY COMBAT AND SOUL FIXES", GUILayout.Height(48))) Apply();
    }
    void Backup(string path)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path) || !backups.Add(path)) return;
        string destination = Path.Combine(backupRoot, path);
        Directory.CreateDirectory(Path.GetDirectoryName(destination)); File.Copy(path, destination, true);
        if (File.Exists(path + ".meta")) File.Copy(path + ".meta", destination + ".meta", true);
    }
    void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { EditorUtility.DisplayDialog("Combat Polish", "Exit Play Mode first.", "OK"); return; }
        for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
            if (scene.isLoaded && (scene.isDirty || string.IsNullOrEmpty(scene.path)))
            { EditorUtility.DisplayDialog("Combat Polish", "Save every open scene with Ctrl+S first.", "OK"); return; }
        }
        backupRoot = Path.Combine("CombatPolishBackups", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
        backups.Clear(); tunedControllers.Clear(); warnings.Clear(); enemyCount = playerCount = 0;
        int undoGroup = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Combat Polish");
        try
        {
            if (includePrefabs)
            {
                string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" });
                for (int i = 0; i < guids.Length; i++)
                {
                    string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                    var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (asset == null || PrefabUtility.GetPrefabAssetType(asset) == PrefabAssetType.Model) continue;
                    if (asset.GetComponentInChildren<EnemyPatrol>(true) == null &&
                        asset.GetComponentInChildren<LloronaPatrol>(true) == null &&
                        asset.GetComponentInChildren<PlayerAttack>(true) == null &&
                        asset.GetComponentInChildren<PlayerSoulAbsorption>(true) == null) continue;
                    EditorUtility.DisplayProgressBar("Combat Polish", path, (float)i / Mathf.Max(1, guids.Length));
                    Backup(path);
                    GameObject contents = PrefabUtility.LoadPrefabContents(path);
                    try { Configure(contents, false); PrefabUtility.SaveAsPrefabAsset(contents, path); }
                    finally { PrefabUtility.UnloadPrefabContents(contents); }
                }
            }
            for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
            {
                var scene = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
                if (!scene.isLoaded || EditorSceneManager.IsPreviewScene(scene)) continue;
                Backup(scene.path);
                foreach (var root in scene.GetRootGameObjects()) Configure(root, true);
                EditorSceneManager.MarkSceneDirty(scene);
            }
            AssetDatabase.SaveAssets(); Undo.CollapseUndoOperations(undoGroup);
            string details = warnings.Count == 0 ? "" : "\nCheck these death/absorption states:\n" + string.Join("\n", warnings.GetRange(0, Mathf.Min(12, warnings.Count)));
            EditorUtility.DisplayDialog("Combat Polish", "Configured " + enemyCount + " enemy and " + playerCount + " player component(s), including prefab/scene instances. Save scenes with Ctrl+S. Test in Play Mode. Backups: " + backupRoot + details, "OK");
        }
        catch (Exception ex)
        {
            EditorUtility.DisplayDialog("Combat Polish", "Stopped: " + ex.Message + "\nSome files may already be updated. Originals: " + backupRoot, "OK");
        }
        finally { EditorUtility.ClearProgressBar(); }
    }
    void Record(UnityEngine.Object obj, bool sceneEdit)
    { if (sceneEdit) Undo.RecordObject(obj, "Combat Polish"); }

    void Configure(GameObject root, bool sceneEdit)
    {
        foreach (var health in root.GetComponentsInChildren<Health>(true))
        {
            var patrol = health.GetComponent<EnemyPatrol>();
            var llorona = health.GetComponent<LloronaPatrol>();
            if (patrol == null && llorona == null) continue;
            Animator animator = null;
            var ai = new SerializedObject(patrol != null ? (UnityEngine.Object)patrol : llorona);
            var animatorProperty = ai.FindProperty("patrolAnimator");
            if (animatorProperty != null) animator = animatorProperty.objectReferenceValue as Animator;
            if (animator == null) animator = health.GetComponentInChildren<Animator>(true);
            if (animator == null) { warnings.Add(health.name + ": no enemy Animator"); continue; }
            var death = animator.GetComponent<EnemyDeathAnimation>();
            if (death == null) death = sceneEdit ? Undo.AddComponent<EnemyDeathAnimation>(animator.gameObject) : animator.gameObject.AddComponent<EnemyDeathAnimation>();
            if (health.GetComponent<DestroyOnDeath>() == null)
            {
                if (sceneEdit) Undo.AddComponent<DestroyOnDeath>(health.gameObject);
                else health.gameObject.AddComponent<DestroyOnDeath>();
            }
            Record(death, sceneEdit);
            var data = new SerializedObject(death);
            data.FindProperty("enemyRoot").objectReferenceValue = health.gameObject;
            var controller = BaseController(animator);
            float length = 0f;
            string deathState = controller != null && controller.layers.Length > 0 ? FindDeath(controller.layers[0].stateMachine, controller.layers[0].name + ".", ref length) : null;
            if (!string.IsNullOrEmpty(deathState))
            {
                data.FindProperty("deathState").stringValue = deathState;
                data.FindProperty("maximumDeathSeconds").floatValue = Mathf.Max(.5f, length + .35f);
            }
            else warnings.Add(health.name + ": death state not found; keeping Die trigger fallback");
            data.ApplyModifiedProperties(); enemyCount++;
        }
        foreach (var attack in root.GetComponentsInChildren<PlayerAttack>(true))
        {
            Record(attack, sceneEdit); var data = new SerializedObject(attack);
            data.FindProperty("extraAttackReach").floatValue = reach; data.ApplyModifiedProperties();
        }
        foreach (var soul in root.GetComponentsInChildren<PlayerSoulAbsorption>(true))
        {
            Record(soul, sceneEdit); var data = new SerializedObject(soul);
            data.FindProperty("absorptionDuration").floatValue = absorptionSeconds;
            data.FindProperty("redSoulAbsorptionSound").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Animations/CombatPolish/Resources/CombatPolish/RedSoulAbsorb.wav");
            data.ApplyModifiedProperties(); playerCount++;
            BindAbsorptionSpeed(soul, data);
        }
    }
    static AnimatorController BaseController(Animator animator)
    {
        if (animator == null) return null;
        RuntimeAnimatorController controller = animator.runtimeAnimatorController;
        while (controller is AnimatorOverrideController overrides) controller = overrides.runtimeAnimatorController;
        return controller as AnimatorController;
    }
    static string FindDeath(AnimatorStateMachine machine, string prefix, ref float length)
    {
        foreach (var entry in machine.states)
        {
            var state = entry.state;
            string name = state.name.ToLowerInvariant();
            var clip = state.motion as AnimationClip;
            string clipName = clip != null ? clip.name.ToLowerInvariant() : "";
            if (name.Contains("death") || name == "die" || name.Contains("muerte") || clipName.Contains("death"))
            {
                length = clip != null ? clip.length / Mathf.Max(.01f, Mathf.Abs(state.speed)) : 3f;
                return prefix + state.name;
            }
        }
        foreach (var entry in machine.stateMachines)
        {
            string result = FindDeath(entry.stateMachine, prefix + entry.stateMachine.name + ".", ref length);
            if (result != null) return result;
        }
        return null;
    }
    sealed class StateEntry
    {
        public AnimatorState state;
        public string path;
    }
    static void CollectStates(AnimatorStateMachine machine, string prefix, List<StateEntry> entries)
    {
        foreach (var child in machine.states)
            entries.Add(new StateEntry { state = child.state, path = prefix + child.state.name });
        foreach (var child in machine.stateMachines)
            CollectStates(child.stateMachine, prefix + child.stateMachine.name + ".", entries);
    }
    static StateEntry Unique(List<StateEntry> entries, Func<StateEntry, bool> predicate)
    {
        StateEntry result = null;
        foreach (var entry in entries)
        {
            if (!predicate(entry)) continue;
            if (result != null) return null;
            result = entry;
        }
        return result;
    }
    static string Normalize(string text)
    {
        var result = new System.Text.StringBuilder();
        foreach (char ch in (text ?? "").ToLowerInvariant()) if (char.IsLetterOrDigit(ch)) result.Append(ch);
        return result.ToString();
    }
    static bool AbsorbName(string text, bool failure)
    {
        string value = Normalize(text);
        bool absorption = value.Contains("absorb") || value.Contains("absorci");
        bool failed = value.Contains("fail") || value.Contains("fall") || value.Contains("incompat") ||
            value.Contains("rechaz") || value.Contains("broken") || value.Contains("error");
        return absorption && failed == failure;
    }
    static bool MotionMatches(Motion motion, Func<string, bool> predicate)
    {
        if (motion == null) return false;
        if (predicate(motion.name)) return true;
        if (motion is BlendTree blend)
            foreach (var child in blend.children) if (MotionMatches(child.motion, predicate)) return true;
        return false;
    }
    static StateEntry Resolve(List<StateEntry> entries, string configured, string knownName, bool failure)
    {
        string value = (configured ?? "").Trim();
        StateEntry match = Unique(entries, entry => entry.path == value);
        if (match != null) return match;
        string shortName = value.Substring(value.LastIndexOf('.') + 1);
        match = Unique(entries, entry => !string.IsNullOrEmpty(shortName) && Normalize(entry.state.name) == Normalize(shortName));
        if (match != null) return match;
        match = Unique(entries, entry => Normalize(entry.state.name) == Normalize(knownName) ||
            MotionMatches(entry.state.motion, name => Normalize(name) == Normalize(knownName)));
        if (match != null) return match;
        // Fall back only when one state clearly matches success/failure by state or clip name.
        return Unique(entries, entry => AbsorbName(entry.state.name, failure) ||
            MotionMatches(entry.state.motion, name => AbsorbName(name, failure)));
    }
    void BindAbsorptionSpeed(PlayerSoulAbsorption soul, SerializedObject data)
    {
        var controller = BaseController(soul.GetComponent<Animator>());
        if (controller == null || controller.layers.Length == 0) { warnings.Add(soul.name + ": absorption AnimatorController not found"); return; }
        string path = AssetDatabase.GetAssetPath(controller);
        if (!path.StartsWith("Assets/", StringComparison.Ordinal)) { warnings.Add("Absorption controller is read-only: " + path); return; }
        string success = data.FindProperty("absorbState").stringValue;
        string failure = data.FindProperty("failedAbsorbState").stringValue;
        var available = new List<StateEntry>();
        // Runtime plays on layer zero: nested sub-state machines are supported.
        CollectStates(controller.layers[0].stateMachine, controller.layers[0].name + ".", available);
        StateEntry good = Resolve(available, success, "Player_AbsorbSoul", false);
        StateEntry bad = Resolve(available, failure, "Player_AbsorbSoul_Failed", true);
        if (good == null || bad == null || good.state == bad.state)
        {
            string details = soul.name + ": cannot uniquely resolve both absorption states in " + path + ". Available:";
            foreach (var entry in available)
                if (AbsorbName(entry.state.name, false) || AbsorbName(entry.state.name, true) ||
                    MotionMatches(entry.state.motion, name => AbsorbName(name, false) || AbsorbName(name, true)))
                    details += " [" + entry.path + " / " + (entry.state.motion != null ? entry.state.motion.name : "None") + "]";
            warnings.Add(details); return;
        }
        const string parameter = "SoulAbsorptionSpeed";
        bool found = false;
        foreach (var p in controller.parameters)
            if (p.name == parameter)
            { found = true; if (p.type != AnimatorControllerParameterType.Float) { warnings.Add(path + ": SoulAbsorptionSpeed must be Float"); return; } }
        // Update every scene/prefab instance, even when its controller was tuned already.
        data.FindProperty("absorbState").stringValue = good.path;
        data.FindProperty("failedAbsorbState").stringValue = bad.path;
        data.ApplyModifiedProperties();
        string key = path + "|" + good.path + "|" + bad.path;
        if (!tunedControllers.Add(key)) return;
        Backup(path); Undo.RecordObject(controller, "Bind Soul Absorption Speed");
        if (!found) controller.AddParameter(new AnimatorControllerParameter { name = parameter, type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
        foreach (var entry in new[] { good, bad })
        {
            Undo.RecordObject(entry.state, "Bind Soul Absorption Speed");
            entry.state.speedParameter = parameter; entry.state.speedParameterActive = true;
            EditorUtility.SetDirty(entry.state);
        }
        EditorUtility.SetDirty(controller);
    }
}
