using UnityEngine;

public sealed class InfernalGazeBeam2D : MonoBehaviour
{
    private Mesh mesh;
    private MeshRenderer visual;
    private Material material;
    public void Initialize(int layer, int order)
    {
        mesh = new Mesh { name = "Watcher Gaze Cone" };
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        visual = gameObject.AddComponent<MeshRenderer>();
        material = new Material(Shader.Find("Sprites/Default"));
        visual.sharedMaterial = material;
        visual.sortingLayerID = layer;
        visual.sortingOrder = order;
    }
    public void Draw(Vector3 eye, Vector3 target, float halfWidth, Color color, bool visible)
    {
        if (visual == null) return;
        visual.enabled = visible;
        if (!visible) return;
        mesh.Clear();
        mesh.vertices = new[] { transform.InverseTransformPoint(eye),
            transform.InverseTransformPoint(target + Vector3.left * halfWidth),
            transform.InverseTransformPoint(target + Vector3.right * halfWidth) };
        mesh.triangles = new[] { 0, 1, 2 };
        mesh.colors = new[] { color, color, color };
        mesh.uv = new[] { Vector2.up, Vector2.zero, Vector2.right };
        mesh.RecalculateBounds();
    }
    private void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
        if (material != null) Destroy(material);
    }
}
