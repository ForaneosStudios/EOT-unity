using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class GameCursorInstaller
{
    const string Path = "Assets/Animations/GameCursor/Resources/GameCursorSettings.asset";
    [MenuItem("Tools/Game Cursor/Install or Enable")]
    [MenuItem("Tools/Game Cursor/Install Infernal Eye Cursor")]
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
        var normal = ImportCursor("Assets/Animations/GameCursor/Textures/EOT_Eye_Cursor.png");
        var pressed = CreatePressedCursor(normal);
        if (normal == null || pressed == null)
        { EditorUtility.DisplayDialog("Game Cursor", "Cursor PNGs missing. Merge the full Assets folder from the ZIP.", "OK"); return; }
        Undo.RecordObject(config, "Enable Game Cursor");
        config.normalCursor = normal;
        config.pressedCursor = pressed;
        config.cursorHotspot = new Vector2(5, 3);
        config.cursorMode = CursorMode.Auto;
        config.policyEnabled = true; EditorUtility.SetDirty(config); AssetDatabase.SaveAssets();
        Selection.activeObject = config;
        EditorUtility.DisplayDialog("Game Cursor", "Infernal Eye cursor installed. Test Main Menu, Pause and gameplay. For an unrecognized menu, select its panel and use Tools > Game Cursor > Mark Selected Menu Panel.", "OK");
    }
    static Texture2D CreatePressedCursor(Texture2D normal)
    {
        if (normal == null) return null;
        var texture = new Texture2D(normal.width, normal.height, TextureFormat.RGBA32, false);
        Color[] pixels = normal.GetPixels();
        for (int i = 0; i < pixels.Length; i++)
        {
            Color c = pixels[i];
            // Intensify the crimson highlights, keeping the bone tip readable.
            if (c.r > c.g * 1.35f && c.r > c.b * 1.15f)
            { c.r = Mathf.Min(1f, c.r * 1.5f + .12f); c.g *= .85f; }
            pixels[i] = c;
        }
        texture.SetPixels(pixels); texture.Apply();
        string path = "Assets/Animations/GameCursor/Textures/EOT_Eye_Cursor_Click.png";
        System.IO.File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        return ImportCursor(path);
    }
    static Texture2D ImportCursor(string path)
    {
        AssetDatabase.ImportAsset(path);
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return null;
        importer.textureType = TextureImporterType.Cursor;
        importer.maxTextureSize = 64;
        importer.isReadable = true;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.filterMode = FilterMode.Bilinear;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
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
