using System;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class AccountMenuInstaller : EditorWindow
{
    UnityEngine.UI.Button playButton;
    CinematicIntroController intro;
    AccountMenuSettings settings;
    const string Folder = "Assets/Animations/AccountMenu";

    [MenuItem("Tools/Account Menu/Install Login And Offline Menu")]
    public static void Open() => GetWindow<AccountMenuInstaller>("Account Menu");

    [MenuItem("Tools/Account Menu/Update Consent Window And Login Messages")]
    public static void UpdateConsentFlow()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Message("Exit Play Mode first."); return; }
        AccountMenuController target = null;
        var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        foreach (var candidate in FindObjectsByType<AccountMenuController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (candidate.gameObject.scene == scene) { target = candidate; break; }
        if (target == null) { Message("Open the Menu scene and install Account Menu first."); return; }
        if (string.IsNullOrEmpty(scene.path) || scene.isDirty)
        { Message("Save the Menu scene with Ctrl+S before updating."); return; }
        if (target.settings == null) { Message("Assign Account Menu Settings first."); return; }
        string backup = Path.Combine("AccountMenuBackups", "ConsentFlow", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"), scene.path);
        Directory.CreateDirectory(Path.GetDirectoryName(backup)); File.Copy(scene.path, backup, true);
        if (File.Exists(scene.path + ".meta")) File.Copy(scene.path + ".meta", backup + ".meta", true);
        Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Update Account Menu Consent Flow");
        Undo.RecordObject(target, "Update Account Menu References");
        // Rebuild only this generated overlay. The controller, main menu, intro callbacks,
        // account settings, native auth and uploader are preserved.
        if (target.panel != null) Undo.DestroyObjectImmediate(target.panel);
        AccountMenuBuilder.Build(target);
        Undo.RegisterCreatedObjectUndo(target.panel, "Create Updated Account Overlay");
        EditorUtility.SetDirty(target);
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = target.gameObject;
        Message("Updated. Login validates credentials first; only a successful session opens the confirmation window. Offline starts directly without checkboxes and can cancel a pending connection. Settings and intro preserved. Save with Ctrl+S. Backup: " + backup);
    }

    void OnEnable()
    {
        foreach (var b in FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (b.name == "PlayButton") { playButton = b; break; }
        foreach (var component in FindObjectsByType<CinematicIntroController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        { intro = component; break; }
        settings = AssetDatabase.LoadAssetAtPath<AccountMenuSettings>(Folder + "/AccountMenuSettings.asset");
    }

    void OnGUI()
    {
        EditorGUILayout.LabelField("Login + Offline + Demo Notices", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Open your Menu scene outside Play Mode. This installs a new overlay and redirects PlayButton through it, keeping your intro. It uses your existing GameAuth and run uploader. A scene backup is created first.", MessageType.Info);
        playButton = (UnityEngine.UI.Button)EditorGUILayout.ObjectField("Play Button", playButton, typeof(UnityEngine.UI.Button), true);
        intro = (CinematicIntroController)EditorGUILayout.ObjectField("Cinematic Intro", intro, typeof(CinematicIntroController), true);
        settings = (AccountMenuSettings)EditorGUILayout.ObjectField("Menu Settings", settings, typeof(AccountMenuSettings), false);
        EditorGUILayout.Space();
        if (GUILayout.Button("INSTALL ACCOUNT MENU", GUILayout.Height(48))) Install();
        if (GUILayout.Button("UPDATE CONSENT WINDOW / LOGIN MESSAGES")) UpdateConsentFlow();
        if (GUILayout.Button("SELECT SETTINGS / EDIT NOTICES"))
        {
            if (settings != null) { Selection.activeObject = settings; EditorGUIUtility.PingObject(settings); }
        }
        if (GUILayout.Button("PREVIEW OVERLAY IN SCENE"))
        {
            var existing = FindFirstObjectByType<AccountMenuController>(FindObjectsInactive.Include);
            if (existing != null && existing.panel != null)
            {
                existing.panel.SetActive(true);
                Selection.activeGameObject = existing.panel;
                EditorSceneManager.MarkSceneDirty(existing.gameObject.scene);
            }
        }
    }

    void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Message("Exit Play Mode first."); return; }
        if (playButton == null || intro == null || !playButton.gameObject.scene.IsValid() ||
            playButton.gameObject.scene != intro.gameObject.scene)
        { Message("Assign the scene PlayButton and its CinematicIntroController."); return; }
        var scene = playButton.gameObject.scene;
        if (string.IsNullOrEmpty(scene.path) || scene.isDirty)
        { Message("Save the Menu scene with Ctrl+S first so its backup contains the current design."); return; }
        if (EventSystem.current == null && FindFirstObjectByType<EventSystem>(FindObjectsInactive.Include) == null)
        { Message("The scene needs its working EventSystem first. No changes applied."); return; }
        foreach (var existing in FindObjectsByType<AccountMenuController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (existing.gameObject.scene == scene)
            {
                Selection.activeGameObject = existing.gameObject;
                settings = existing.settings;
                Message("This scene already has Account Menu. Selected it; your edits were preserved.");
                return;
            }
        var introData = new SerializedObject(intro);
        if (introData.FindProperty("introClip").objectReferenceValue == null ||
            introData.FindProperty("menuCanvas").objectReferenceValue == null)
        { Message("Assign Intro Clip and Menu Canvas on CinematicIntroController first."); return; }
        string gameplay = introData.FindProperty("nextSceneName").stringValue;
        string backup = Path.Combine("AccountMenuBackups", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"), scene.path);
        Directory.CreateDirectory(Path.GetDirectoryName(backup)); File.Copy(scene.path, backup, true);
        if (File.Exists(scene.path + ".meta")) File.Copy(scene.path + ".meta", backup + ".meta", true);
        settings = settings != null ? settings : CreateSettings();
        if (settings.headingFont == null || settings.bodyFont == null)
        { Message("Assign Heading Font and Body Font on AccountMenuSettings. No scene changes applied."); return; }
        UnityEngine.UI.Button.ButtonClickedEvent originalClick = playButton.onClick;
        bool hooked = false;
        for (int i = 0; i < originalClick.GetPersistentEventCount(); i++)
            if (originalClick.GetPersistentTarget(i) == intro && originalClick.GetPersistentMethodName(i) == "PlayIntro") hooked = true;
        if (!hooked)
        { Message("PlayButton does not have the expected CinematicIntroController.PlayIntro listener. Check the assigned button before installing. No scene changes applied."); return; }
        Undo.IncrementCurrentGroup(); int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Install Account Menu");
        var go = new GameObject("AccountMenuCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
        var canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 150;
        var scaler = go.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1366, 768); scaler.matchWidthOrHeight = .5f;
        var controller = go.AddComponent<AccountMenuController>();
        controller.settings = settings; controller.playButton = playButton; controller.gameplayScene = gameplay;
        AccountMenuBuilder.Build(controller);
        Undo.RegisterCreatedObjectUndo(go, "Create Account Menu");
        Undo.RecordObject(playButton, "Redirect Play Through Account Menu");
        UnityEventTools.AddPersistentListener(controller.onContinue, intro.PlayIntro);
        // Move the existing music Stop listener after login instead of stopping music on opening the form.
        for (int i = originalClick.GetPersistentEventCount() - 1; i >= 0; i--)
        {
            UnityEngine.Object target = originalClick.GetPersistentTarget(i);
            string method = originalClick.GetPersistentMethodName(i);
            if (target is AudioSource audio && method == "Stop")
            {
                UnityEventTools.AddPersistentListener(controller.onContinue, audio.Stop);
                UnityEventTools.RemovePersistentListener(originalClick, i);
            }
            else if (target == intro && method == "PlayIntro") UnityEventTools.RemovePersistentListener(originalClick, i);
        }
        UnityEventTools.AddPersistentListener(playButton.onClick, controller.Open);
        if (PrefabUtility.IsPartOfPrefabInstance(playButton)) PrefabUtility.RecordPrefabInstancePropertyModifications(playButton);
        EditorUtility.SetDirty(playButton); EditorUtility.SetDirty(controller);
        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = go;
        Message("Installed. Save with Ctrl+S, then enter Play Mode and press Jugar. Edit AccountMenuSettings and Documents to complete notices before publishing. Scene backup: " + backup);
    }

    AccountMenuSettings CreateSettings()
    {
        var existing = AssetDatabase.LoadAssetAtPath<AccountMenuSettings>(Folder + "/AccountMenuSettings.asset");
        if (existing != null) return existing;
        var result = CreateInstance<AccountMenuSettings>();
        result.headingFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Fonts/Cinzel-Regular SDF.asset");
        result.bodyFont = TMP_Settings.defaultFontAsset;
        if (result.bodyFont == null)
            foreach (string guid in AssetDatabase.FindAssets("LiberationSans t:TMP_FontAsset"))
            { result.bodyFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guid)); if (result.bodyFont != null) break; }
        if (result.bodyFont == null) result.bodyFont = result.headingFont;
        if (result.headingFont == null) result.headingFont = result.bodyFont;
        result.frameBackground = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Controls/ControlsBackground.png");
        result.buttonBackground = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/UI/Buttons/MenuButton_Dark.png");
        result.terms = AssetDatabase.LoadAssetAtPath<TextAsset>(Folder + "/Documents/DemoTerms.txt");
        result.privacy = AssetDatabase.LoadAssetAtPath<TextAsset>(Folder + "/Documents/PrivacyNotice.txt");
        result.credits = AssetDatabase.LoadAssetAtPath<TextAsset>(Folder + "/Documents/CreditsAndRights.txt");
        AssetDatabase.CreateAsset(result, Folder + "/AccountMenuSettings.asset");
        AssetDatabase.SaveAssets();
        return result;
    }

    static void Message(string text) => EditorUtility.DisplayDialog("Account Menu", text, "OK");
}
