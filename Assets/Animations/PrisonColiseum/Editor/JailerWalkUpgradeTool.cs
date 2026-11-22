#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class JailerWalkUpgradeTool
{
    [MenuItem("Tools/Prison Coliseum/Upgrade Jailer Walk And Llorona Aiming")]
    private static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var arena = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<PrisonColiseum2D>() : null;
        if (arena == null || arena.jailer == null) { EditorUtility.DisplayDialog("Upgrade", "Select PrisonColiseum_Survival.", "OK"); return; }
        var paths = Directory.GetFiles(Application.dataPath, "JailerWalk_Atlas.png", SearchOption.AllDirectories);
        if (paths.Length != 1) { EditorUtility.DisplayDialog("Upgrade", "Copy the single Art/JailerWalk_Atlas.png from the ZIP.", "OK"); return; }
        const string folder = "Assets/PrisonColiseumGenerated";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "PrisonColiseumGenerated");
        string texturePath = folder + "/JailerWalkTexture.asset";
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
        if (texture == null)
        {
            texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(paths[0]), false)) { Object.DestroyImmediate(texture); return; }
            texture.filterMode = FilterMode.Bilinear; AssetDatabase.CreateAsset(texture, texturePath);
        }
        var frames = new Sprite[6];
        var pixels = texture.GetPixels32();
        int cw = texture.width / 3, ch = texture.height / 2;
        int minX = cw, minY = ch, maxX = 0, maxY = 0;
        for (int cell = 0; cell < 6; cell++)
        for (int y = 0; y < ch; y++) for (int x = 0; x < cw; x++)
            if (pixels[((1-cell/3)*ch+y)*texture.width+(cell%3)*cw+x].a > 40)
            { minX = Mathf.Min(minX,x); maxX = Mathf.Max(maxX,x); minY = Mathf.Min(minY,y); maxY = Mathf.Max(maxY,y); }
        if (maxX <= minX || maxY <= minY) { EditorUtility.DisplayDialog("Upgrade", "No visible character pixels in atlas.", "OK"); return; }
        for (int cell = 0; cell < 6; cell++)
        {
            string path = folder + "/JailerWalk_" + cell + ".asset";
            frames[cell] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (frames[cell] != null) continue;
            frames[cell] = Sprite.Create(texture, new Rect((cell%3)*cw+minX,(1-cell/3)*ch+minY,maxX-minX+1,maxY-minY+1),new Vector2(.5f,0f),100f,0,SpriteMeshType.FullRect);
            if (frames[cell] == null) return;
            AssetDatabase.CreateAsset(frames[cell],path);
        }
        Undo.RegisterFullObjectHierarchyUndo(arena.jailer.gameObject,"Install jailer walk");
        var walk = arena.jailer.GetComponent<ColiseumJailerWalk2D>();
        if (walk == null) walk = Undo.AddComponent<ColiseumJailerWalk2D>(arena.jailer.gameObject);
        walk.walkFrames = frames; walk.framesPerSecond = 10f; walk.walkSpeed = 2.4f;
        EditorUtility.SetDirty(walk); EditorSceneManager.MarkSceneDirty(arena.gameObject.scene);
        if (CombatConsistencyTool.ApplyAll(false)) EditorUtility.DisplayDialog("Upgrade", "Jailer walk and Llorona aiming configured. Save Ctrl+S and test in Play Mode. Prefab backups are under CombatFixBackups.", "OK");
    }
}
#endif
