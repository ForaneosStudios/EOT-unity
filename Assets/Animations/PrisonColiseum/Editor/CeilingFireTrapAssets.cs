#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class CeilingFireTrapAssets
{
    public static Sprite[] gun, fire, impact;
    public static bool Prepare()
    {
        try { return PrepareFrames(); }
        catch (Exception error)
        {
            EditorUtility.DisplayDialog("Ceiling Fire Trap", "Could not prepare atlas frames: " + error.Message + "\nNo platform setup was applied. Check the PNG import errors in Console.", "OK");
            return false;
        }
    }
    private static bool PrepareFrames()
    {
        // Read the physical PNG directly: this route does not depend on its
        // TextureImporter successfully exposing a Texture2D through AssetDatabase.
        string[] matches = Directory.GetFiles(Application.dataPath, "CeilingFireTrap_Atlas.png", SearchOption.AllDirectories);
        if (matches.Length == 0) throw new FileNotFoundException("Missing Art/CeilingFireTrap_Atlas.png. Copy it again from the ZIP.");
        if (matches.Length > 1) throw new InvalidOperationException("More than one CeilingFireTrap_Atlas.png exists under Assets. Keep the kit's single atlas file.");
        byte[] bytes = File.ReadAllBytes(matches[0]);
        byte[] signature = { 137, 80, 78, 71, 13, 10, 26, 10 };
        if (bytes.Length < 33) throw new InvalidDataException("Atlas PNG is empty or incomplete (" + bytes.Length + " bytes). Copy Art again from the ZIP.");
        for (int i = 0; i < signature.Length; i++)
            if (bytes[i] != signature[i]) throw new InvalidDataException("The .png file does not contain PNG bytes. Copy the original Art/CeilingFireTrap_Atlas.png from the ZIP.");
        if (!AssetDatabase.IsValidFolder("Assets/PrisonColiseumGenerated")) AssetDatabase.CreateFolder("Assets", "PrisonColiseumGenerated");
        if (!AssetDatabase.IsValidFolder("Assets/PrisonColiseumGenerated/FireTrap")) AssetDatabase.CreateFolder("Assets/PrisonColiseumGenerated", "FireTrap");
        Texture2D texture = DecodeTexture(bytes);
        if (texture == null || texture.width < 4 || texture.height < 4) throw new InvalidOperationException("Decoded atlas is missing or smaller than the 4x4 grid.");
        var guns = new Sprite[4]; var fires = new Sprite[4]; var impacts = new Sprite[7];
        for (int i = 0; i < 4; i++) { guns[i] = Frame(texture, i, new Vector2(.5f, .5f)); fires[i] = Frame(texture, i + 4, new Vector2(.5f, .35f)); }
        int[] hits = { 8, 9, 10, 12, 13, 14, 15 };
        for (int i = 0; i < hits.Length; i++) impacts[i] = Frame(texture, hits[i], new Vector2(.5f, .3f));
        gun = guns; fire = fires; impact = impacts;
        return true;
    }
    private static Texture2D DecodeTexture(byte[] bytes)
    {
        const string path = "Assets/PrisonColiseumGenerated/FireTrap/CeilingAtlasTexture.asset";
        string name;
        using (var sha = System.Security.Cryptography.SHA256.Create())
            name = "CeilingFireAtlas_" + BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
        var existing = AssetDatabase.LoadMainAssetAtPath(path) as Texture2D;
        if (existing != null && existing.name == name) return existing;
        if (existing == null && File.Exists(path))
            throw new IOException("Generated texture asset could not be loaded: " + path);
        Texture2D texture = existing != null ? existing : new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!ImageConversion.LoadImage(texture, bytes, false))
        {
            if (existing == null) UnityEngine.Object.DestroyImmediate(texture);
            throw new InvalidDataException("ImageConversion.LoadImage could not decode the PNG (" + bytes.Length + " bytes). Check the PNG importer error in Console or copy Art again.");
        }
        texture.name = name; texture.wrapMode = TextureWrapMode.Clamp; texture.filterMode = FilterMode.Bilinear;
        if (existing == null) AssetDatabase.CreateAsset(texture, path);
        else EditorUtility.SetDirty(texture);
        AssetDatabase.SaveAssets();
        if (!EditorUtility.IsPersistent(texture)) throw new IOException("Unity did not persist the decoded texture at " + path);
        return texture;
    }
    private static Sprite Frame(Texture2D texture, int cell, Vector2 pivot)
    {
        if (texture == null) throw new InvalidOperationException("Atlas texture was lost before creating frame " + cell);
        if (cell < 0 || cell >= 16) throw new ArgumentOutOfRangeException(nameof(cell));
        string path = "Assets/PrisonColiseumGenerated/FireTrap/AtlasFrame_" + cell + ".asset";
        int col = cell % 4, row = cell / 4;
        int x0 = Mathf.RoundToInt(col * texture.width / 4f), x1 = Mathf.RoundToInt((col + 1) * texture.width / 4f);
        int y0 = Mathf.RoundToInt((3 - row) * texture.height / 4f), y1 = Mathf.RoundToInt((4 - row) * texture.height / 4f);
        Rect rect = new Rect(x0, y0, x1 - x0, y1 - y0);
        if (rect.width <= 0 || rect.height <= 0 || x1 > texture.width || y1 > texture.height)
            throw new InvalidOperationException("Invalid atlas rectangle for frame " + cell + ": " + rect);
        var existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (existing != null && existing.texture == texture && existing.rect == rect) return existing;
        var sprite = Sprite.Create(texture, rect, pivot, 100f, 0, SpriteMeshType.FullRect);
        if (sprite == null) throw new InvalidOperationException("Sprite.Create returned null for frame " + cell + ", texture " + texture.name + ", rect " + rect);
        sprite.name = "CeilingFireTrap_" + cell;
        // Only replace this tool's invalid generated cell, with a restore copy.
        if (File.Exists(path))
        {
            string backup = "CombatFixBackups/FireTrapFrames/" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"); Directory.CreateDirectory(backup);
            File.Copy(path, Path.Combine(backup, Path.GetFileName(path)), true);
            if (File.Exists(path + ".meta")) File.Copy(path + ".meta", Path.Combine(backup, Path.GetFileName(path) + ".meta"), true);
            if (!AssetDatabase.DeleteAsset(path)) { UnityEngine.Object.DestroyImmediate(sprite); throw new IOException("Cannot replace invalid generated frame " + path); }
        }
        AssetDatabase.CreateAsset(sprite, path);
        if (!EditorUtility.IsPersistent(sprite)) throw new IOException("Unity did not persist frame " + cell + " at " + path);
        return sprite;
    }
    public static AudioClip Audio(string filename)
    {
        foreach (string guid in AssetDatabase.FindAssets(Path.GetFileNameWithoutExtension(filename) + " t:AudioClip", new[] { "Assets" }))
        { string path = AssetDatabase.GUIDToAssetPath(guid); if (Path.GetFileName(path) == filename) return AssetDatabase.LoadAssetAtPath<AudioClip>(path); }
        return null;
    }
}
#endif
