#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public sealed class InfernalDoorConnectionTool : EditorWindow
{
    private DoorPassage incoming;
    private InfernalGazeZone2D corridor;
    private Transform exitDestination;
    private bool createDoorVisual = true;

    [MenuItem("Tools/Infernal Watcher/Connect Existing Door")]
    private static void Open() { GetWindow<InfernalDoorConnectionTool>("Watcher Door Links"); }
    private void OnEnable()
    {
        if (Selection.activeGameObject == null) return;
        incoming = Selection.activeGameObject.GetComponentInParent<DoorPassage>();
        corridor = Selection.activeGameObject.GetComponentInParent<InfernalGazeZone2D>();
        GuessDestination();
    }
    private void GuessDestination()
    {
        var saved = corridor != null ? corridor.GetComponent<InfernalDoorLinkData>() : null;
        if (saved != null && saved.exitDoor != null)
            exitDestination = new SerializedObject(saved.exitDoor).FindProperty("destination").objectReferenceValue as Transform;
        else if (saved != null && saved.previousDestination != null) exitDestination = saved.previousDestination;
        else if (incoming != null)
        {
            var candidate = new SerializedObject(incoming).FindProperty("destination").objectReferenceValue as Transform;
            exitDestination = corridor != null && candidate == corridor.entranceSpawn ? null : candidate;
        }
    }
    private void OnGUI()
    {
        EditorGUILayout.LabelField("Current door > Watcher > Next destination", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Reuses your existing DoorPassage and fade timings. The exit defaults to the old destination (for example GallerySpawnPoint). It can be changed below.", MessageType.Info);
        EditorGUI.BeginChangeCheck();
        incoming = (DoorPassage)EditorGUILayout.ObjectField("Existing Door", incoming, typeof(DoorPassage), true);
        corridor = (InfernalGazeZone2D)EditorGUILayout.ObjectField("Watcher Corridor", corridor, typeof(InfernalGazeZone2D), true);
        if (EditorGUI.EndChangeCheck()) GuessDestination();
        exitDestination = (Transform)EditorGUILayout.ObjectField("Exit Destination", exitDestination, typeof(Transform), true);
        createDoorVisual = EditorGUILayout.Toggle("Create Exit Door Frame", createDoorVisual);
        EditorGUILayout.Space();
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || incoming == null || corridor == null || exitDestination == null))
            if (GUILayout.Button("CONNECT ENTRANCE AND EXIT", GUILayout.Height(42))) Connect();
    }
    private void Connect()
    {
        var source = new SerializedObject(incoming);
        var player = source.FindProperty("player").objectReferenceValue as Rigidbody2D;
        var oldDestination = source.FindProperty("destination").objectReferenceValue as Transform;
        var sourceHint = source.FindProperty("interactionHint").objectReferenceValue as CanvasGroup;
        var sourceRect = source.FindProperty("hintRect").objectReferenceValue as RectTransform;
        var sourceWorldCamera = source.FindProperty("worldCamera").objectReferenceValue as Camera;
        var exitMarker = corridor.transform.Find("07_Markers/ExitPoint");
        if (EditorUtility.IsPersistent(incoming) || EditorUtility.IsPersistent(corridor) || EditorUtility.IsPersistent(exitDestination)
            || player == null || player != corridor.player || corridor.entranceSpawn == null || exitMarker == null
            || sourceHint == null || sourceRect == null || sourceWorldCamera == null
            || source.FindProperty("fixedCamera").objectReferenceValue == null || source.FindProperty("playerCamera").objectReferenceValue == null)
        { Message("Use scene objects. Player must match the corridor. Existing Door needs its camera references and interaction hint assigned; the corridor needs EntrySpawnPoint and ExitPoint."); return; }
        if (exitDestination == corridor.entranceSpawn || exitDestination.IsChildOf(corridor.transform))
        { Message("Exit Destination must be outside the Watcher corridor. Choose GallerySpawnPoint or the next area's spawn marker."); return; }
        var data = corridor.GetComponent<InfernalDoorLinkData>();
        if (data != null && data.incomingDoor != null && data.incomingDoor != incoming)
        { Message("This corridor is already connected to another incoming door. Select that Existing Door to update these links."); return; }
        Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Connect watcher entrance and exit");
        if (data == null) data = Undo.AddComponent<InfernalDoorLinkData>(corridor.gameObject);
        Undo.RecordObject(data, "Save door connection references");
        data.incomingDoor = incoming;
        if (data.previousDestination == null && oldDestination != corridor.entranceSpawn) data.previousDestination = oldDestination;
        if (data.presentationRoot == null)
        {
            data.presentationRoot = new GameObject("WatcherDoorTransitionUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Undo.RegisterCreatedObjectUndo(data.presentationRoot, "Create door transition UI");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(data.presentationRoot, corridor.gameObject.scene);
            var canvas = data.presentationRoot.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 2000;
            var scaler = data.presentationRoot.GetComponent<CanvasScaler>();
            var oldScaler = sourceHint.GetComponentInParent<CanvasScaler>();
            if (oldScaler != null) EditorUtility.CopySerialized(oldScaler, scaler);
            else { scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920f, 1080f); scaler.matchWidthOrHeight = .5f; }
        }
        if (data.exitDoor == null)
        {
            var folder = corridor.transform.Find("08_Door_Connections");
            if (folder == null) { var g = new GameObject("08_Door_Connections"); Undo.RegisterCreatedObjectUndo(g, "Create door group"); g.transform.SetParent(corridor.transform, false); folder = g.transform; }
            var doorObject = new GameObject("WatcherExitDoor"); Undo.RegisterCreatedObjectUndo(doorObject, "Create exit door trigger");
            doorObject.transform.SetParent(folder, false); doorObject.layer = incoming.gameObject.layer;
            doorObject.transform.position = new Vector3(exitMarker.position.x, corridor.transform.position.y + 2f, exitMarker.position.z);
            var box = Undo.AddComponent<BoxCollider2D>(doorObject); box.isTrigger = true; box.size = new Vector2(3.2f, 4.4f);
            data.exitDoor = Undo.AddComponent<DoorPassage>(doorObject);
            EditorUtility.CopySerialized(incoming, data.exitDoor);
        }
        if (data.exitHintAnchor == null)
        {
            var anchor = new GameObject("ExitDoorHintAnchor"); Undo.RegisterCreatedObjectUndo(anchor, "Create exit hint anchor");
            anchor.transform.SetParent(data.exitDoor.transform, false); anchor.transform.localPosition = new Vector3(0f, 3.3f);
            data.exitHintAnchor = anchor.transform;
        }
        if (data.exitHint == null)
        {
            var copy = Instantiate(sourceHint.gameObject, data.presentationRoot.transform, false); copy.name = "WatcherExitDoorUseHint";
            Undo.RegisterCreatedObjectUndo(copy, "Create independent exit hint");
            data.exitHint = copy.GetComponent<CanvasGroup>();
            string path = AnimationUtility.CalculateTransformPath(sourceRect, sourceHint.transform);
            Transform rect = string.IsNullOrEmpty(path) ? copy.transform : copy.transform.Find(path);
            data.exitHintRect = rect as RectTransform;
            data.exitHint.alpha = 0f; data.exitHint.blocksRaycasts = false; data.exitHint.interactable = false;
        }
        if (data.exitHintRect == null) { Undo.RevertAllDownToGroup(group); Message("The hint rectangle must be inside the source Interaction Hint. Scene changes were reverted."); return; }
        if (data.fade == null)
        {
            var fade = new GameObject("WatcherDoorFade", typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(CanvasGroup));
            Undo.RegisterCreatedObjectUndo(fade, "Create fullscreen fade"); fade.transform.SetParent(data.presentationRoot.transform, false);
            var r = (RectTransform)fade.transform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            var image = fade.GetComponent<UnityEngine.UI.Image>(); image.color = Color.black; image.raycastTarget = true;
            data.fade = fade.GetComponent<CanvasGroup>(); data.fade.alpha = 0f; data.fade.blocksRaycasts = false; data.fade.interactable = false;
        }
        data.fade.transform.SetAsLastSibling();
        var controls = OrderedControls(player, source.FindProperty("controlsToDisable"));
        source.Update();
        source.FindProperty("destination").objectReferenceValue = corridor.entranceSpawn;
        source.FindProperty("useFixedCameraAfterTravel").boolValue = false;
        source.FindProperty("fadeOverlay").objectReferenceValue = data.fade;
        SetControls(source.FindProperty("controlsToDisable"), controls); source.ApplyModifiedProperties();
        var target = new SerializedObject(data.exitDoor);
        target.FindProperty("player").objectReferenceValue = player;
        target.FindProperty("destination").objectReferenceValue = exitDestination;
        target.FindProperty("requiresBrokenDoor").boolValue = false;
        target.FindProperty("doorBlockingCollider").objectReferenceValue = null;
        target.FindProperty("useFixedCameraAfterTravel").boolValue = false;
        target.FindProperty("interactionHint").objectReferenceValue = data.exitHint;
        target.FindProperty("hintRect").objectReferenceValue = data.exitHintRect;
        target.FindProperty("hintAnchor").objectReferenceValue = data.exitHintAnchor;
        target.FindProperty("worldCamera").objectReferenceValue = sourceWorldCamera;
        target.FindProperty("fadeOverlay").objectReferenceValue = data.fade;
        SetControls(target.FindProperty("controlsToDisable"), controls); target.ApplyModifiedProperties();
        var follow = data.exitHint.GetComponent<InfernalDoorHintFollow2D>();
        if (follow == null) follow = Undo.AddComponent<InfernalDoorHintFollow2D>(data.exitHint.gameObject);
        Undo.RecordObject(follow, "Bind exit hint camera"); follow.links = data; follow.corridor = corridor; follow.fallbackCamera = sourceWorldCamera;
        if (createDoorVisual) BuildFrame(data.exitDoor.transform, player);
        EditorUtility.SetDirty(data);
        PrefabUtility.RecordPrefabInstancePropertyModifications(incoming);
        PrefabUtility.RecordPrefabInstancePropertyModifications(data.exitDoor);
        EditorSceneManager.MarkSceneDirty(incoming.gameObject.scene);
        EditorSceneManager.MarkSceneDirty(corridor.gameObject.scene);
        AssetDatabase.SaveAssets(); Undo.CollapseUndoOperations(group);
        Selection.activeGameObject = data.exitDoor.gameObject;
        Message("Connected: Existing Door > Watcher EntrySpawnPoint > WatcherExitDoor > Exit Destination. Save Ctrl+S. Add boundary walls as separate solid colliders. Door zones must stay triggers.");
    }
    private static List<MonoBehaviour> OrderedControls(Rigidbody2D player, SerializedProperty existing)
    {
        var result = new List<MonoBehaviour>();
        // Cancel dependent abilities before snapshotting dash and movement states.
        if (existing != null)
            for (int i = 0; i < existing.arraySize; i++)
            {
                var c = existing.GetArrayElementAtIndex(i).objectReferenceValue as MonoBehaviour;
                if (c != null && !(c is PlayerSoulAbsorption) && !(c is PlayerParalysisCast) && !(c is PlayerDash) && !(c is PlayerMovement) && !(c is PlayerAttack)) Add(c);
            }
        foreach (var c in player.GetComponentsInChildren<PlayerSoulAbsorption>(true)) Add(c);
        foreach (var c in player.GetComponentsInChildren<PlayerParalysisCast>(true)) Add(c);
        Add(player.GetComponent<PlayerDash>()); Add(player.GetComponent<PlayerMovement>()); Add(player.GetComponent<PlayerAttack>());
        return result;
        void Add(MonoBehaviour c) { if (c != null && !result.Contains(c)) result.Add(c); }
    }
    private static void SetControls(SerializedProperty property, List<MonoBehaviour> controls)
    { property.arraySize = controls.Count; for (int i = 0; i < controls.Count; i++) property.GetArrayElementAtIndex(i).objectReferenceValue = controls[i]; }
    private static void BuildFrame(Transform door, Rigidbody2D player)
    {
        if (door.Find("DoorVisualFrame") != null) return;
        Sprite stone = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/InfernalWatcher/Art/Prison_Floor_Visible.asset");
        Sprite white = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/InfernalWatcher/Art/Watcher_White.png");
        Material material = AssetDatabase.LoadAssetAtPath<Material>("Assets/InfernalWatcher/Art/Watcher_Unlit.mat");
        if (stone == null || white == null || material == null) return;
        var root = new GameObject("DoorVisualFrame"); Undo.RegisterCreatedObjectUndo(root, "Create exit portal frame"); root.transform.SetParent(door, false);
        var reference = player.GetComponentInChildren<Animator>()?.GetComponent<SpriteRenderer>();
        int layer = reference != null ? reference.sortingLayerID : 0; int order = reference != null ? reference.sortingOrder : 0;
        Draw("DoorLeaf", white, new Vector2(0f, .35f), new Vector2(2.75f, 4.7f), new Color(.055f, .025f, .035f), 0f);
        Draw("LeftStonePost", stone, new Vector2(-1.65f, .55f), new Vector2(5.1f, .45f), new Color(.7f, .63f, .66f), 90f);
        Draw("RightStonePost", stone, new Vector2(1.65f, .55f), new Vector2(5.1f, .45f), new Color(.7f, .63f, .66f), 90f);
        Draw("StoneLintel", stone, new Vector2(0f, 3.05f), new Vector2(3.75f, .45f), new Color(.7f, .63f, .66f), 0f);
        void Draw(string name, Sprite sprite, Vector2 position, Vector2 size, Color color, float angle)
        {
            var go = new GameObject(name); go.transform.SetParent(root.transform, false); go.transform.localPosition = position;
            go.transform.localScale = new Vector3(size.x / sprite.bounds.size.x, size.y / sprite.bounds.size.y, 1f); go.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
            var r = go.AddComponent<SpriteRenderer>(); r.sprite = sprite; r.sharedMaterial = material; r.color = color; r.sortingLayerID = layer; r.sortingOrder = order - 5;
        }
    }
    private static void Message(string text) { EditorUtility.DisplayDialog("Watcher Door Connections", text, "OK"); }
}
#endif
