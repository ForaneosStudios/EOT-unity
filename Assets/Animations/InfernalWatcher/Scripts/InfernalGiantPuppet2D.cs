using UnityEngine;

// A deforming 2D cutout: breathing torso, gently shifting arms, stable face/feet.
[RequireComponent(typeof(SpriteRenderer))]
public sealed class InfernalGiantPuppet2D : MonoBehaviour
{
    private SpriteRenderer original;
    private Mesh mesh;
    private Material material;
    private GameObject drawing;
    private Vector3[] rest, animated;
    private const int Columns = 12, Rows = 28;
    private void Awake()
    {
        original = GetComponent<SpriteRenderer>();
        if (original.sprite == null) { enabled = false; return; }
        var sprite = original.sprite;
        drawing = new GameObject("AnimatedFullBody"); drawing.transform.SetParent(transform, false);
        var renderer = drawing.AddComponent<MeshRenderer>();
        renderer.sortingLayerID = original.sortingLayerID; renderer.sortingOrder = original.sortingOrder;
        material = new Material(original.sharedMaterial); material.mainTexture = sprite.texture; material.color = original.color;
        renderer.sharedMaterial = material;
        mesh = new Mesh { name = "Breathing Watcher Cutout" };
        drawing.AddComponent<MeshFilter>().sharedMesh = mesh;
        rest = new Vector3[(Columns + 1) * (Rows + 1)]; animated = new Vector3[rest.Length];
        var uv = new Vector2[rest.Length]; var triangles = new int[Columns * Rows * 6];
        Bounds b = sprite.bounds; Rect r = sprite.textureRect;
        for (int y = 0; y <= Rows; y++) for (int x = 0; x <= Columns; x++)
        {
            int i = y * (Columns + 1) + x; float u = x / (float)Columns, v = y / (float)Rows;
            rest[i] = new Vector3(Mathf.Lerp(b.min.x, b.max.x, u), Mathf.Lerp(b.min.y, b.max.y, v));
            uv[i] = new Vector2((r.x + r.width * u) / sprite.texture.width, (r.y + r.height * v) / sprite.texture.height);
        }
        int at = 0;
        for (int y = 0; y < Rows; y++) for (int x = 0; x < Columns; x++)
        {
            int a = y * (Columns + 1) + x, b0 = a + Columns + 1;
            triangles[at++] = a; triangles[at++] = b0; triangles[at++] = a + 1;
            triangles[at++] = a + 1; triangles[at++] = b0; triangles[at++] = b0 + 1;
        }
        var colors = new Color[rest.Length]; for (int i = 0; i < colors.Length; i++) colors[i] = Color.white;
        mesh.vertices = rest;
        mesh.colors = colors;
        mesh.uv = uv;
        mesh.triangles = triangles;
        mesh.RecalculateBounds();
        original.enabled = false;
    }
    private void LateUpdate()
    {
        if (mesh == null) return;
        for (int y = 0; y <= Rows; y++) for (int x = 0; x <= Columns; x++)
        {
            int i = y * (Columns + 1) + x; float u = x / (float)Columns, v = y / (float)Rows;
            float torso = Mathf.Clamp01(1f - Mathf.Abs(v - .62f) / .18f);
            float limb = Mathf.Clamp01((Mathf.Abs(u - .5f) - .22f) * 5f) * Mathf.Sin(Mathf.Clamp01(v / .8f) * Mathf.PI);
            Vector3 p = rest[i];
            p.x += p.x * Mathf.Sin(Time.time * 1.2f) * .012f * torso;
            p.x += Mathf.Sin(Time.time * .85f + (u < .5f ? 0f : 1.4f)) * .10f * limb;
            p.y += Mathf.Sin(Time.time * 1.2f) * .025f * torso;
            animated[i] = p;
        }
        mesh.vertices = animated; mesh.RecalculateBounds();
    }
    private void OnEnable() { if (drawing != null) { drawing.SetActive(true); if (original != null) original.enabled = false; } }
    private void OnDisable() { if (drawing != null) drawing.SetActive(false); if (original != null) original.enabled = true; }
    private void OnDestroy() { if (mesh != null) Destroy(mesh); if (material != null) Destroy(material); if (drawing != null) Destroy(drawing); }
}
