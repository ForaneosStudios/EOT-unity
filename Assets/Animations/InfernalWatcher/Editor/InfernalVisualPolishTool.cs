#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class InfernalVisualPolishTool
{
    private const string Art = "Assets/InfernalWatcher/Art";
    private const string Generated = Art + "/AlignedMasonry";
    private const float TileWidth = 8f, TileHeight = 1f;

    [MenuItem("Tools/Infernal Watcher/Polish Selected Corridor Visuals")]
    private static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { Message("Exit Play Mode first."); return; }
        var selected = Selection.activeGameObject;
        var zone = selected != null ? selected.GetComponentInParent<InfernalGazeZone2D>() : null;
        if (zone == null || EditorUtility.IsPersistent(zone))
        { Message("Select your InfernalWatcher corridor in Hierarchy."); return; }
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "/Prison_Floor.png");
        var baseMaterial = AssetDatabase.LoadAssetAtPath<Material>(Art + "/Watcher_Unlit.mat");
        if (texture == null || baseMaterial == null)
        { Message("The existing corridor art/material is missing. Install the complete V3 kit first."); return; }
        if (!AssetDatabase.IsValidFolder(Generated)) AssetDatabase.CreateFolder(Art, "AlignedMasonry");
        Material masonry = AssetDatabase.LoadAssetAtPath<Material>(Generated + "/Stone.mat");
        if (masonry == null)
        {
            masonry = new Material(baseMaterial) { name = "Aligned Prison Stone", mainTexture = texture, color = Color.white };
            AssetDatabase.CreateAsset(masonry, Generated + "/Stone.mat");
        }
        Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Polish watcher corridor visuals");
        int bars = 0, stones = 0;
        var all = zone.GetComponentsInChildren<SpriteRenderer>(true);
        foreach (var r in all)
        {
            if (r.name.StartsWith("Iron_Bar") || r.name.StartsWith("Rusty_Prison_Bar") || r.name.StartsWith("Broken_Cell_Lintel"))
            {
                Undo.RecordObject(r, "Hide decorative prison strip"); r.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(r); bars++; continue;
            }
            if (r.sprite == null || r.sprite.texture != texture) continue;
            if (!r.name.StartsWith("Stone_Floor") && !r.name.StartsWith("Masonry_Face")) continue;
            // Generated stone pieces are horizontal. Leave manually rotated art untouched.
            if (Mathf.Abs(Mathf.DeltaAngle(r.transform.eulerAngles.z, zone.transform.eulerAngles.z)) > .01f) continue;
            BuildSurface(zone.transform, r, masonry, texture); stones++;
        }
        PolishLid(zone);
        EditorSceneManager.MarkSceneDirty(zone.gameObject.scene);
        AssetDatabase.SaveAssets(); Undo.CollapseUndoOperations(group);
        Message("Polished " + stones + " stone pieces and hid " + bars + " decorative strips. Eyelid softened. All colliders, rocks, platforms, player and gameplay settings are unchanged. Save Ctrl+S and test. Ctrl+Z reverts scene changes.");
    }

    private static void BuildSurface(Transform root, SpriteRenderer source, Material material, Texture2D texture)
    {
        Bounds b = source.sprite.bounds;
        Vector3 a = root.InverseTransformPoint(source.transform.TransformPoint(b.min));
        Vector3 z = root.InverseTransformPoint(source.transform.TransformPoint(b.max));
        float minX = Mathf.Min(a.x, z.x), maxX = Mathf.Max(a.x, z.x);
        float minY = Mathf.Min(a.y, z.y), maxY = Mathf.Max(a.y, z.y);
        if (maxX - minX < .001f || maxY - minY < .001f) return;
        var link = source.GetComponent<InfernalStoneSurface2D>();
        if (link == null) link = Undo.AddComponent<InfernalStoneSurface2D>(source.gameObject);
        Undo.RecordObject(link, "Connect aligned stone drawing");
        link.source = source;
        if (link.surface == null || link.drawing == null)
        {
            var child = new GameObject("AlignedStoneDrawing");
            Undo.RegisterCreatedObjectUndo(child, "Create aligned stone drawing");
            child.transform.SetParent(source.transform, false);
            link.surface = Undo.AddComponent<MeshFilter>(child);
            link.drawing = Undo.AddComponent<MeshRenderer>(child);
        }
        Undo.RecordObject(link.drawing, "Configure aligned stone material");
        link.drawing.sharedMaterial = material;
        link.drawing.sortingLayerID = source.sortingLayerID;
        link.drawing.sortingOrder = source.sortingOrder;
        link.drawing.enabled = true;
        Mesh mesh = link.surface.sharedMesh;
        if (mesh == null)
        {
            mesh = new Mesh { name = "AlignedStoneSurface" };
            AssetDatabase.CreateAsset(mesh, AssetDatabase.GenerateUniqueAssetPath(Generated + "/StoneSurface.asset"));
            Undo.RecordObject(link.surface, "Assign persistent stone mesh"); link.surface.sharedMesh = mesh;
        }
        else Undo.RecordObject(mesh, "Realign stone mesh UVs");
        var vertices = new List<Vector3>(); var uv = new List<Vector2>();
        var colors = new List<Color>(); var triangles = new List<int>();
        Color tint = source.name.StartsWith("Stone_Floor") ? new Color(.90f, .85f, .88f) : new Color(.78f, .74f, .76f);
        float u0 = 28f / 2172f + .5f / texture.width, u1 = 2144f / 2172f - .5f / texture.width;
        float v0 = 270f / 724f + .5f / texture.height, v1 = 443f / 724f - .5f / texture.height;
        int startX = Mathf.FloorToInt(minX / TileWidth), endX = Mathf.CeilToInt(maxX / TileWidth);
        int startY = Mathf.FloorToInt(minY / TileHeight), endY = Mathf.CeilToInt(maxY / TileHeight);
        for (int y = startY; y < endY; y++) for (int x = startX; x < endX; x++)
        {
            float left = Mathf.Max(minX, x * TileWidth), right = Mathf.Min(maxX, (x + 1) * TileWidth);
            float bottom = Mathf.Max(minY, y * TileHeight), top = Mathf.Min(maxY, (y + 1) * TileHeight);
            if (right - left < .0001f || top - bottom < .0001f) continue;
            int first = vertices.Count;
            Add(left, bottom, x, y); Add(right, bottom, x, y); Add(right, top, x, y); Add(left, top, x, y);
            triangles.Add(first); triangles.Add(first + 2); triangles.Add(first + 1);
            triangles.Add(first); triangles.Add(first + 3); triangles.Add(first + 2);
        }
        mesh.Clear();
        mesh.SetVertices(vertices); mesh.SetColors(colors); mesh.SetUVs(0, uv); mesh.SetTriangles(triangles, 0); mesh.RecalculateBounds();
        EditorUtility.SetDirty(mesh);
        Undo.RecordObject(source, "Replace stretched stone visuals"); source.enabled = false;
        PrefabUtility.RecordPrefabInstancePropertyModifications(source);
        PrefabUtility.RecordPrefabInstancePropertyModifications(link);

        void Add(float px, float py, int tileX, int tileY)
        {
            Vector3 local = source.transform.InverseTransformPoint(root.TransformPoint(new Vector3(px, py, a.z)));
            vertices.Add(local);
            uv.Add(new Vector2(Mathf.Lerp(u0, u1, (px - tileX * TileWidth) / TileWidth), Mathf.Lerp(v0, v1, (py - tileY * TileHeight) / TileHeight)));
            colors.Add(tint);
        }
    }

    private static void PolishLid(InfernalGazeZone2D zone)
    {
        SpriteRenderer lid = zone.eyeLid;
        if (lid == null || zone.eyeAnchor == null) return;
        Undo.RecordObject(lid, "Match closed eyelid to skin"); lid.color = new Color(.18f, .126f, .14f);
        Sprite shape = lid.sprite;
        if (shape == null) return;
        var detail = zone.eyeAnchor.GetComponent<InfernalEyelidDetails2D>();
        if (detail == null) detail = Undo.AddComponent<InfernalEyelidDetails2D>(zone.eyeAnchor.gameObject);
        Undo.RecordObject(detail, "Connect eyelid details"); detail.lid = lid;
        var sprites = new List<SpriteRenderer>();
        sprites.Add(Detail("Lid_UpperFacet", new Vector2(0f, .075f), new Vector2(.96f, .065f), new Color(.225f, .159f, .17f), 1));
        sprites.Add(Detail("Lid_ClosedCrease", new Vector2(0f, -.005f), new Vector2(.88f, .035f), new Color(.045f, .027f, .035f), 2));
        sprites.Add(Detail("Lid_LowerFacet", new Vector2(0f, -.075f), new Vector2(.74f, .045f), new Color(.14f, .09f, .105f), 1));
        detail.details = sprites.ToArray();
        PrefabUtility.RecordPrefabInstancePropertyModifications(lid);

        SpriteRenderer Detail(string name, Vector2 position, Vector2 size, Color color, int order)
        {
            var child = zone.eyeAnchor.Find(name);
            SpriteRenderer r;
            if (child == null)
            {
                var go = new GameObject(name); Undo.RegisterCreatedObjectUndo(go, "Add eyelid crease");
                go.transform.SetParent(zone.eyeAnchor, false); child = go.transform;
                r = Undo.AddComponent<SpriteRenderer>(go);
            }
            else { r = child.GetComponent<SpriteRenderer>(); if (r == null) r = Undo.AddComponent<SpriteRenderer>(child.gameObject); }
            Undo.RecordObject(r, "Style eyelid detail"); Undo.RecordObject(child, "Place eyelid detail");
            r.sprite = shape; r.sharedMaterial = lid.sharedMaterial; r.sortingLayerID = lid.sortingLayerID;
            r.sortingOrder = lid.sortingOrder + order; r.color = color; r.enabled = lid.enabled;
            child.localPosition = position;
            child.localScale = new Vector3(size.x / shape.bounds.size.x, size.y / shape.bounds.size.y, 1f);
            return r;
        }
    }
    private static void Message(string text) { EditorUtility.DisplayDialog("Infernal Watcher Visual Polish", text, "OK"); }
}
#endif
