using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class WatcherLiftUpgradeTool : EditorWindow
{
    private InfernalGazeZone2D zone;
    private GameObject altarSource;
    private Transform altarPlacement;
    private bool preferCover = true;
    private MechanismLift2D lift;
    private Transform chainTop;
    private Sprite chainSprite;
    private float chainWidth = .2f, ceilingHeight = 5f;
    private string idleState = "Base Layer.MVP_Idle";
    private PlayerAttack attack;
    private float attackRadius = .85f;
    private Vector2 scroll;
    private const string Folder = "Assets/Animations/WatcherLiftUpgrades";

    [MenuItem("Tools/World Upgrades/Watcher Altar and Lift")]
    public static void Open() { GetWindow<WatcherLiftUpgradeTool>("Watcher and Lift"); }
    private void OnEnable()
    {
        var zones = SceneComponents<InfernalGazeZone2D>(); if (zones.Count == 1) zone = zones[0];
        var lifts = SceneComponents<MechanismLift2D>(); if (lifts.Count == 1) lift = lifts[0];
        altarSource = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/SaveAltar.prefab");
        foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(Folder + "/Art/LiftChainLink.png"))
            if (asset is Sprite sprite) { chainSprite = sprite; break; }
        var attacks = SceneComponents<PlayerAttack>(); if (attacks.Count == 1) attack = attacks[0];
    }
    private bool operationQueued;
    private void OnGUI()
    {
        using (new EditorGUI.DisabledScope(operationQueued))
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            try { DrawContents(); }
            finally { EditorGUILayout.EndScrollView(); }
        }
    }
    private void QueueOperation(Action operation)
    {
        if (operationQueued) return;
        operationQueued = true;
        // Scene/selection changes and modal dialogs can invalidate IMGUI layout.
        // Execute only after OnGUI has closed its scroll/layout groups.
        EditorApplication.delayCall += () =>
        {
            if (this == null) return;
            try { operation(); }
            catch (Exception error)
            {
                Debug.LogException(error);
                Message("The operation could not finish. Check Console; the scene backup is under WatcherLiftBackups.");
            }
            finally
            {
                operationQueued = false;
                if (this != null) Repaint();
            }
        };
    }
    private void DrawContents()
    {
        EditorGUILayout.HelpBox("Exit Play Mode and save the scene before each operation. Each button changes only its section and creates a scene backup. Existing Watcher, lift route and save system are reused.", MessageType.Info);
        EditorGUILayout.LabelField("Watcher Midpoint Save Altar", EditorStyles.boldLabel);
        zone = (InfernalGazeZone2D)EditorGUILayout.ObjectField("Watcher Zone", zone, typeof(InfernalGazeZone2D), true);
        altarSource = (GameObject)EditorGUILayout.ObjectField("Your Save Altar", altarSource, typeof(GameObject), true);
        altarPlacement = (Transform)EditorGUILayout.ObjectField("Optional Placement", altarPlacement, typeof(Transform), true);
        preferCover = EditorGUILayout.Toggle("Use Nearest Midpoint Cover", preferCover);
        if (GUILayout.Button("ADD / UPDATE MIDPOINT ALTAR", GUILayout.Height(36))) QueueOperation(AddAltar);
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Existing Lift", EditorStyles.boldLabel);
        lift = (MechanismLift2D)EditorGUILayout.ObjectField("Lift", lift, typeof(MechanismLift2D), true);
        idleState = EditorGUILayout.TextField("Player Idle State", idleState);
        if (GUILayout.Button("FIX PLAYER REST POSE ONLY", GUILayout.Height(30))) QueueOperation(FixPoseOnly);
        chainSprite = (Sprite)EditorGUILayout.ObjectField("Chain Link Sprite", chainSprite, typeof(Sprite), false);
        chainTop = (Transform)EditorGUILayout.ObjectField("Optional Ceiling Anchor", chainTop, typeof(Transform), true);
        chainWidth = EditorGUILayout.Slider("Chain Width", chainWidth, .1f, .45f);
        ceilingHeight = EditorGUILayout.Slider("Anchor Above Top Stop", ceilingHeight, 1f, 12f);
        if (GUILayout.Button("FIX REST POSE + ADD CHAINS", GUILayout.Height(36))) QueueOperation(FixLift);
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Player Attack Radius", EditorStyles.boldLabel);
        attack = (PlayerAttack)EditorGUILayout.ObjectField("Player Attack", attack, typeof(PlayerAttack), true);
        attackRadius = EditorGUILayout.Slider("Both Attack Radii", attackRadius, .3f, 1.5f);
        EditorGUILayout.HelpBox("Applies Attack Radius and Attack 2 Radius to this scene instance. Extra Attack Reach, damage, animation and absorption are kept. Select Player and enable Gizmos to inspect the cyan/yellow circles.", MessageType.None);
        if (GUILayout.Button("APPLY ATTACK RADII", GUILayout.Height(30))) QueueOperation(ChangeAttack);
    }
    private static List<T> SceneComponents<T>() where T : Component
    {
        var list = new List<T>();
        for (int index = 0; index < SceneManager.sceneCount; index++)
        {
            Scene scene = SceneManager.GetSceneAt(index);
            if (!scene.isLoaded || EditorSceneManager.IsPreviewScene(scene)) continue;
            foreach (var root in scene.GetRootGameObjects()) list.AddRange(root.GetComponentsInChildren<T>(true));
        }
        return list;
    }
    private static bool Begin(Component target)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Message("Exit Play Mode first."); return false; }
        if (target == null || !target.gameObject.scene.IsValid() || !target.gameObject.scene.isLoaded)
        { Message("Assign an object from the open gameplay scene."); return false; }
        Scene scene = target.gameObject.scene;
        if (scene.isDirty || string.IsNullOrEmpty(scene.path)) { Message("Save this scene with Ctrl+S first, then apply again."); return false; }
        string destination = Path.Combine("WatcherLiftBackups", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"), scene.path);
        Directory.CreateDirectory(Path.GetDirectoryName(destination)); File.Copy(scene.path, destination, true);
        if (File.Exists(scene.path + ".meta")) File.Copy(scene.path + ".meta", destination + ".meta", true);
        Undo.IncrementCurrentGroup();
        return true;
    }
    private static void Finish(Component target, string message)
    {
        PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        EditorUtility.SetDirty(target); EditorSceneManager.MarkSceneDirty(target.gameObject.scene);
        AssetDatabase.SaveAssets(); Message(message + " Save with Ctrl+S and test in Play Mode.");
    }
    private void AddAltar()
    {
        if (zone == null || altarSource == null || altarSource.GetComponent<SaveAltar>() == null || zone.player == null)
        { Message("Assign Watcher Zone (with Player) and your SaveAltar prefab or scene altar root."); return; }
        if (altarPlacement != null && altarPlacement.gameObject.scene != zone.gameObject.scene)
        { Message("Optional Placement must be in the Watcher's scene."); return; }
        Vector3 floor = altarPlacement != null ? altarPlacement.position
            : zone.transform.TransformPoint(new Vector3(zone.length * .5f, 0f, 0f));
        if (altarPlacement == null && preferCover && zone.covers != null)
        {
            InfernalCover2D best = null; float nearest = float.PositiveInfinity;
            foreach (var cover in zone.covers)
            {
                if (cover == null || cover.safeArea == null || !cover.isActiveAndEnabled) continue;
                float distance = Mathf.Abs(zone.transform.InverseTransformPoint(cover.safeArea.bounds.center).x - zone.length * .5f);
                if (distance < nearest) { nearest = distance; best = cover; }
            }
            if (best != null) floor = new Vector3(best.safeArea.bounds.center.x, best.transform.position.y, floor.z);
        }
        Vector3 local = zone.transform.InverseTransformPoint(floor);
        if (local.x < zone.safeEntranceLength || local.x > zone.length - 4f)
        { Message("Choose a placement inside the corridor beyond its safe entrance."); return; }
        if (!TryFloor(zone, ref floor)) { Message("No solid static floor found beneath the placement. Assign Optional Placement above the intended floor."); return; }
        if (!Begin(zone)) return;
        var binding = zone.GetComponent<WatcherMidpointCheckpoint2D>();
        if (binding == null) binding = Undo.AddComponent<WatcherMidpointCheckpoint2D>(zone.gameObject);
        Undo.RecordObject(binding, "Configure Midpoint Checkpoint"); binding.zone = zone;
        GameObject altarObject;
        if (binding.altar != null) altarObject = binding.altar.gameObject;
        else
        {
            altarObject = PrefabUtility.IsPartOfPrefabAsset(altarSource)
                ? (GameObject)PrefabUtility.InstantiatePrefab(altarSource, zone.transform)
                : Instantiate(altarSource, zone.transform);
            Undo.RegisterCreatedObjectUndo(altarObject, "Add Watcher Midpoint Altar");
            altarObject.name = "Watcher_Midpoint_SaveAltar";
        }
        var altar = altarObject.GetComponent<SaveAltar>();
        Undo.RecordObject(altarObject.transform, "Place Midpoint Altar");
        altarObject.SetActive(true); altarObject.transform.position = floor;
        var drawing = altarObject.GetComponent<SpriteRenderer>();
        if (drawing != null && drawing.sprite != null)
        {
            Undo.RecordObject(drawing, "Altar Drawing Order");
            drawing.sortingLayerID = zone.player.GetComponentInChildren<SpriteRenderer>() != null
                ? zone.player.GetComponentInChildren<SpriteRenderer>().sortingLayerID : drawing.sortingLayerID;
            drawing.sortingOrder = Mathf.Max(drawing.sortingOrder, 35);
            altarObject.transform.position += Vector3.up * (floor.y - drawing.bounds.min.y);
        }
        var settings = new SerializedObject(altar);
        var spawnProperty = settings.FindProperty("respawnPoint");
        if (spawnProperty == null) { Message("SaveAltar has no respawnPoint field. Restore the project's original SaveAltar script."); return; }
        var spawn = spawnProperty.objectReferenceValue as Transform;
        if (spawn == null || !spawn.IsChildOf(altarObject.transform))
        {
            spawn = Make("SpawnPoint", altarObject.transform, floor).transform;
            spawnProperty.objectReferenceValue = spawn;
        }
        Undo.RecordObject(spawn, "Place Altar Respawn Point");
        Physics2D.SyncTransforms();
        Collider2D playerBody = zone.playerCollider;
        float footOffset = playerBody != null && playerBody.enabled ? zone.player.position.y - playerBody.bounds.min.y : 1f;
        spawn.position = floor + Vector3.up * (footOffset + .08f);
        settings.ApplyModifiedProperties();
        EnsureOwnPrompt(altar);
        binding.altar = altar;
        EditorUtility.SetDirty(binding); EditorUtility.SetDirty(altar);
        PrefabUtility.RecordPrefabInstancePropertyModifications(altar);
        PrefabUtility.RecordPrefabInstancePropertyModifications(spawn);
        Selection.activeGameObject = altarObject;
        Finish(zone, "Midpoint altar created/updated using your SaveAltar. Press E near it to save. The Watcher will preserve checkpoints saved inside this corridor.");
    }
    private static bool TryFloor(InfernalGazeZone2D watcher, ref Vector3 position)
    {
        Physics2D.SyncTransforms();
        int mask = watcher.noiseGroundLayers.value == 0 ? ~0 : watcher.noiseGroundLayers.value;
        foreach (var hit in Physics2D.RaycastAll(position + Vector3.up * 16f, Vector2.down, 48f, mask))
        {
            if (hit.collider == null || hit.collider.isTrigger || !hit.collider.transform.IsChildOf(watcher.transform)) continue;
            if (hit.collider.attachedRigidbody != null && hit.collider.attachedRigidbody.bodyType != RigidbodyType2D.Static) continue;
            position.y = hit.point.y; return true;
        }
        return false;
    }
    private static void EnsureOwnPrompt(SaveAltar altar)
    {
        var data = new SerializedObject(altar);
        var prompt = data.FindProperty("prompt"); var frame = data.FindProperty("promptFrame");
        if (prompt == null) return;
        var text = prompt.objectReferenceValue as TMP_Text;
        if (text != null && text.transform.IsChildOf(altar.transform)) return;
        var canvasObject = new GameObject("SaveAltarPrompt", typeof(RectTransform), typeof(Canvas));
        Undo.RegisterCreatedObjectUndo(canvasObject, "Create Altar Prompt");
        canvasObject.transform.SetParent(altar.transform, false);
        var canvas = canvasObject.GetComponent<Canvas>(); canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 80;
        canvasObject.transform.localScale = Vector3.one * .01f;
        var labelObject = new GameObject("Prompt", typeof(RectTransform), typeof(TextMeshProUGUI));
        labelObject.transform.SetParent(canvasObject.transform, false);
        var label = labelObject.GetComponent<TextMeshProUGUI>();
        label.font = text != null ? text.font : TMP_Settings.defaultFontAsset;
        label.fontSize = 26f; label.alignment = TextAlignmentOptions.Center;
        label.color = new Color(1f, .85f, .58f); label.raycastTarget = false;
        label.rectTransform.sizeDelta = new Vector2(360f, 70f); label.enabled = false;
        prompt.objectReferenceValue = label;
        if (frame != null) frame.objectReferenceValue = null;
        data.ApplyModifiedProperties();
    }
    private void FixLift()
    {
        if (lift == null || chainSprite == null) { Message("Assign your existing Lift and Chain Link Sprite."); return; }
        var motor = new SerializedObject(lift);
        var rider = motor.FindProperty("player").objectReferenceValue as Rigidbody2D;
        var stop = motor.FindProperty("topPoint").objectReferenceValue as Transform;
        var bottom = motor.FindProperty("bottomPoint").objectReferenceValue as Transform;
        var deck = motor.FindProperty("deckCollider").objectReferenceValue as Collider2D;
        var control = motor.FindProperty("controlLock").objectReferenceValue as LiftControlLock2D;
        if (rider == null || stop == null || bottom == null || deck == null || control == null)
        { Message("Your existing lift must have Player, Top Point, Bottom Point, Deck Collider and Control Lock assigned."); return; }
        var animator = RiderAnimator(rider);
        string resolved = ResolveIdle(animator, idleState);
        if (resolved == null) { Message("Idle state not found. Set Player Idle State to the exact full path from your Animator, on Base Layer."); return; }
        if (chainTop != null && chainTop.gameObject.scene != lift.gameObject.scene)
        { Message("Ceiling Anchor must be in the lift's scene."); return; }
        if (chainTop != null && (chainTop == lift.transform || chainTop.IsChildOf(lift.transform)))
        { Message("Ceiling Anchor must be outside the moving platform."); return; }
        Physics2D.SyncTransforms();
        float requestedAnchorY = chainTop != null ? chainTop.position.y : stop.position.y + ceilingHeight;
        if (requestedAnchorY <= stop.position.y + (deck.bounds.max.y - lift.transform.position.y) + .2f)
        { Message("Ceiling anchor must be above the platform at its top stop. Increase Anchor Above Top Stop."); return; }
        if (!Begin(lift)) return;
        if (!ConfigureRestPose(control, rider, animator, resolved)) return;
        var chain = lift.GetComponentInParent<LiftChainVisual2D>();
        if (chain != null && chain.platform != null && chain.platform != lift.transform) chain = null;
        if (chain == null)
        {
            // The visual group is a sibling, not a parent that moves the platform.
            Transform parent = lift.transform.parent;
            if (parent != null) foreach (var candidate in parent.GetComponentsInChildren<LiftChainVisual2D>(true))
                if (candidate.platform == lift.transform) { chain = candidate; break; }
        }
        if (chain == null)
        {
            var group = Make("Lift_Chain_Visuals", lift.transform.parent, lift.transform.position);
            if (lift.transform.parent == null) SceneManager.MoveGameObjectToScene(group, lift.gameObject.scene);
            chain = Undo.AddComponent<LiftChainVisual2D>(group);
        }
        Undo.RecordObject(chain, "Configure Lift Chains");
        chain.platform = lift.transform; chain.linkSprite = chainSprite; chain.linkWidth = chainWidth;
        chain.chainMaterial = ChainMaterial();
        Physics2D.SyncTransforms(); Bounds bounds = deck.bounds;
        var drawing = lift.GetComponent<SpriteRenderer>();
        chain.sortingLayerID = drawing != null ? drawing.sortingLayerID : 0;
        chain.sortingOrder = drawing != null ? Mathf.Max(5, drawing.sortingOrder - 1) : 10;
        Vector3 left = new Vector3(Mathf.Lerp(bounds.min.x, bounds.max.x, .12f), bounds.max.y, lift.transform.position.z);
        Vector3 right = new Vector3(Mathf.Lerp(bounds.min.x, bounds.max.x, .88f), bounds.max.y, lift.transform.position.z);
        chain.leftAttachment = lift.transform.InverseTransformPoint(left);
        chain.rightAttachment = lift.transform.InverseTransformPoint(right);
        float anchorY = requestedAnchorY;
        if (chain.leftTop == null) chain.leftTop = Make("Left_Ceiling_Anchor", chain.transform, left).transform;
        if (chain.rightTop == null) chain.rightTop = Make("Right_Ceiling_Anchor", chain.transform, right).transform;
        Undo.RecordObject(chain.leftTop, "Position Chain Anchor"); Undo.RecordObject(chain.rightTop, "Position Chain Anchor");
        chain.leftTop.position = new Vector3(left.x, anchorY, left.z);
        chain.rightTop.position = new Vector3(right.x, anchorY, right.z);
        chain.reserveLength = Mathf.Max(1f, anchorY - bottom.position.y + 2f);
        chain.Build();
        EditorUtility.SetDirty(chain); EditorUtility.SetDirty(control);
        PrefabUtility.RecordPrefabInstancePropertyModifications(control);
        Selection.activeGameObject = chain.gameObject;
        Finish(lift, "Lift rest pose configured: " + resolved + ". Two retracting iron chains added. The minigame and lift stops are kept.");
    }
    private void FixPoseOnly()
    {
        if (lift == null) { Message("Assign your existing Lift first."); return; }
        var motor = new SerializedObject(lift);
        var rider = motor.FindProperty("player").objectReferenceValue as Rigidbody2D;
        var control = motor.FindProperty("controlLock").objectReferenceValue as LiftControlLock2D;
        if (rider == null || control == null) { Message("Assign Player and Control Lock on your existing lift."); return; }
        var animator = RiderAnimator(rider);
        string resolved = ResolveIdle(animator, idleState);
        if (resolved == null) { Message("Set Player Idle State to the exact idle state path on the first Animator layer."); return; }
        if (!Begin(lift) || !ConfigureRestPose(control, rider, animator, resolved)) return;
        Finish(lift, "Rest sprite assigned directly from " + resolved + ". Chains and their anchors were not changed.");
    }
    private static Animator RiderAnimator(Rigidbody2D rider)
    {
        var movement = rider.GetComponent<PlayerMovement>();
        if (movement != null)
        {
            var property = new SerializedObject(movement).FindProperty("animator");
            if (property != null && property.objectReferenceValue is Animator configured) return configured;
        }
        return rider.GetComponentInChildren<Animator>(true);
    }
    private static bool ConfigureRestPose(LiftControlLock2D control, Rigidbody2D rider, Animator animator, string resolved)
    {
        SpriteRenderer drawing; Sprite sprite;
        if (!IdleSprite(animator, resolved, out drawing, out sprite))
        { Message("No SpriteRenderer idle frame was found in this state's animation clip. Assign the correct 2D idle state before applying."); return false; }
        Undo.RecordObject(control, "Lift Rest Pose");
        var lockData = new SerializedObject(control);
        lockData.FindProperty("player").objectReferenceValue = rider;
        lockData.FindProperty("playerAnimator").objectReferenceValue = animator;
        lockData.FindProperty("idleState").stringValue = resolved;
        lockData.FindProperty("holdRestPose").boolValue = true;
        lockData.FindProperty("restRenderer").objectReferenceValue = drawing;
        lockData.FindProperty("restSprite").objectReferenceValue = sprite;
        var entries = lockData.FindProperty("controlsToDisable");
        var controls = new List<MonoBehaviour>();
        for (int index = 0; index < entries.arraySize; index++)
        { var component = entries.GetArrayElementAtIndex(index).objectReferenceValue as MonoBehaviour; if (component != null && !controls.Contains(component)) controls.Add(component); }
        foreach (var component in rider.GetComponentsInChildren<MonoBehaviour>(true))
            if ((component is PlayerMovement || component is PlayerAttack || component is PlayerDash
                || component is PlayerSoulAbsorption || component is PlayerParalysisCast
                || component is PlayerJumpAnimator || component is PlayerLocomotionContinuity) && !controls.Contains(component)) controls.Add(component);
        entries.arraySize = controls.Count;
        for (int index = 0; index < controls.Count; index++) entries.GetArrayElementAtIndex(index).objectReferenceValue = controls[index];
        lockData.ApplyModifiedProperties();
        EditorUtility.SetDirty(control);
        PrefabUtility.RecordPrefabInstancePropertyModifications(control);
        return true;
    }
    private static bool IdleSprite(Animator animator, string path, out SpriteRenderer drawing, out Sprite sprite)
    {
        drawing = null; sprite = null;
        RuntimeAnimatorController runtime = animator.runtimeAnimatorController;
        var overrides = new List<AnimatorOverrideController>();
        while (runtime is AnimatorOverrideController replacement)
        { overrides.Add(replacement); runtime = replacement.runtimeAnimatorController; }
        var controller = runtime as AnimatorController;
        if (controller == null || controller.layers.Length == 0) return false;
        AnimationClip original = FindClip(controller.layers[0].stateMachine, controller.layers[0].name, path);
        AnimationClip clip = original;
        if (clip == null) return false;
        for (int index = overrides.Count - 1; index >= 0; index--)
        {
            var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
            overrides[index].GetOverrides(pairs);
            foreach (var pair in pairs)
                if ((pair.Key == original || pair.Key == clip) && pair.Value != null) { clip = pair.Value; break; }
        }
        foreach (var binding in AnimationUtility.GetObjectReferenceCurveBindings(clip))
        {
            if (binding.type != typeof(SpriteRenderer) || binding.propertyName != "m_Sprite") continue;
            Transform target = string.IsNullOrEmpty(binding.path) ? animator.transform : animator.transform.Find(binding.path);
            if (target == null || target.GetComponent<SpriteRenderer>() == null) continue;
            foreach (var key in AnimationUtility.GetObjectReferenceCurve(clip, binding))
                if (key.value is Sprite frame)
                { drawing = target.GetComponent<SpriteRenderer>(); sprite = frame; return true; }
        }
        return false;
    }
    private static AnimationClip FindClip(AnimatorStateMachine machine, string prefix, string path)
    {
        foreach (var child in machine.states)
            if (prefix + "." + child.state.name == path) return child.state.motion as AnimationClip;
        foreach (var child in machine.stateMachines)
        { var clip = FindClip(child.stateMachine, prefix + "." + child.stateMachine.name, path); if (clip != null) return clip; }
        return null;
    }
    private static string ResolveIdle(Animator animator, string preferred)
    {
        if (animator == null) return null;
        RuntimeAnimatorController runtime = animator.runtimeAnimatorController;
        while (runtime is AnimatorOverrideController overrides) runtime = overrides.runtimeAnimatorController;
        var controller = runtime as AnimatorController;
        if (controller == null || controller.layers.Length == 0) return null;
        var paths = new List<string>(); CollectStates(controller.layers[0].stateMachine, controller.layers[0].name, paths);
        if (paths.Contains(preferred)) return preferred;
        foreach (string path in paths) if (path.EndsWith(".MVP_Idle", StringComparison.Ordinal)) return path;
        foreach (string path in paths) if (path.EndsWith(".Idle", StringComparison.Ordinal)) return path;
        return null;
    }
    private static void CollectStates(AnimatorStateMachine machine, string prefix, List<string> paths)
    {
        foreach (var state in machine.states) paths.Add(prefix + "." + state.state.name);
        foreach (var child in machine.stateMachines) CollectStates(child.stateMachine, prefix + "." + child.stateMachine.name, paths);
    }
    private static Material ChainMaterial()
    {
        string generated = Folder + "/Generated";
        if (!AssetDatabase.IsValidFolder(generated)) AssetDatabase.CreateFolder(Folder, "Generated");
        string path = generated + "/LiftChainUnlit.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        var shader = Shader.Find("Sprites/Default"); if (shader == null) return null;
        material = new Material(shader) { name = "Lift Chain Unlit", enableInstancing = false };
        AssetDatabase.CreateAsset(material, path); return material;
    }
    private void ChangeAttack()
    {
        if (attack == null) { Message("Assign Player Attack from your scene Player."); return; }
        if (!Begin(attack)) return;
        Undo.RecordObject(attack, "Increase Player Attack Radius");
        var data = new SerializedObject(attack);
        var first = data.FindProperty("attackRadius"); var second = data.FindProperty("attack2Radius");
        if (first == null || second == null) { Message("Attack Radius fields were not found in this PlayerAttack version."); return; }
        first.floatValue = attackRadius; second.floatValue = attackRadius;
        data.ApplyModifiedProperties();
        Finish(attack, "Both attack radii set to " + attackRadius.ToString("0.00") + ". Damage and other combat settings kept.");
    }
    private static GameObject Make(string name, Transform parent, Vector3 position)
    {
        var result = new GameObject(name); Undo.RegisterCreatedObjectUndo(result, name);
        result.transform.SetParent(parent, false); result.transform.position = position; return result;
    }
    private static void Message(string text) { EditorUtility.DisplayDialog("Watcher and Lift Upgrades", text, "OK"); }
}
