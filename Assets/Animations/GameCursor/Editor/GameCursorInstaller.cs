using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class GameCursorInstaller
{
    const string Path = "Assets/Animations/GameCursor/Resources/GameCursorSettings.asset";
    [MenuItem("Tools/Game Cursor/Install or Enable")]
    public static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { EditorUtility.DisplayDialog("Game Cursor", "Exit Play Mode first.", "OK"); return; }
        if (!AssetDatabase.IsValidFolder("Assets/Animations/GameCursor/Resources"))
            AssetDatabase.CreateFolder("Assets/Animations/GameCursor", "Resources");
        var config = AssetDatabase.LoadAssetAtPath<GameCursorSettings>(Path);
        if (config == null)
        {
            config = ScriptableObject.CreateInstance<GameCursorSettings>();
            AssetDatabase.CreateAsset(config, Path);
        }
        Undo.RecordObject(config, "Enable Game Cursor");
        config.policyEnabled = true; EditorUtility.SetDirty(config); AssetDatabase.SaveAssets();
        Selection.activeObject = config;
        EditorUtility.DisplayDialog("Game Cursor", "Installed for all scenes. The cursor is hidden during gameplay and shown in your existing menus. Test Play, Pause, Upgrades, Soul Absorption, Death, and return to Menu. No scene was recreated.", "OK");
    }
    [MenuItem("Tools/Game Cursor/Disable")]
    public static void Disable()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var config = AssetDatabase.LoadAssetAtPath<GameCursorSettings>(Path);
        if (config == null) return;
        Undo.RecordObject(config, "Disable Game Cursor"); config.policyEnabled = false;
        EditorUtility.SetDirty(config); AssetDatabase.SaveAssets();
    }
    [MenuItem("Tools/Game Cursor/Mark Selected Menu Panel")]
    public static void MarkMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || Selection.activeGameObject == null) return;
        var panel = Selection.activeGameObject;
        if (!panel.scene.IsValid()) return;
        if (panel.GetComponent<GameCursorMenuPanel>() == null) Undo.AddComponent<GameCursorMenuPanel>(panel);
        EditorSceneManager.MarkSceneDirty(panel.scene);
        EditorUtility.DisplayDialog("Game Cursor", "Marked this menu panel. Save the scene with Ctrl+S. Mark the panel that is active ONLY while the menu is open, not the whole HUD or Canvas.", "OK");
    }
}
