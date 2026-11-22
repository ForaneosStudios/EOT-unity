using UnityEngine;

// Visual telegraph only; damage and movement remain exclusively in SonicWave.
public sealed class LloronaAimIndicator2D : MonoBehaviour
{
    private LineRenderer beam, arrow;
    private Material material;
    private void Ensure()
    {
        if (beam != null) return;
        var shader = Shader.Find("Sprites/Default"); if (shader == null) return;
        material = new Material(shader) { name = "Llorona Aim Runtime", hideFlags = HideFlags.DontSave };
        material.mainTexture = Texture2D.whiteTexture;
        beam = Line("LloronaAimPath", .045f); arrow = Line("LloronaAimArrow", .065f);
    }
    private LineRenderer Line(string name, float width)
    {
        var g = new GameObject(name); g.transform.SetParent(transform, false);
        var line = g.AddComponent<LineRenderer>(); line.useWorldSpace = true; line.widthMultiplier = width;
        line.sharedMaterial = material; line.numCapVertices = 3; line.enabled = false; return line;
    }
    public void Show(Vector2 origin, Vector2 direction, float range, LayerMask obstacles, Transform owner, SpriteRenderer body)
    {
        Ensure(); if (beam == null) return;
        direction = direction.sqrMagnitude > .001f ? direction.normalized : Vector2.right;
        float distance = range;
        foreach (var hit in Physics2D.RaycastAll(origin, direction, range, obstacles))
            if (hit.collider != null && !hit.collider.isTrigger && !hit.collider.transform.IsChildOf(owner)) distance = Mathf.Min(distance, hit.distance);
        Vector2 end = origin + direction * distance;
        Color tint = new Color(1f, .48f, .16f, .65f + .2f * Mathf.Sin(Time.time * 12f));
        beam.startColor = tint; beam.endColor = new Color(tint.r, tint.g, tint.b, .3f);
        arrow.startColor = arrow.endColor = new Color(1f, .8f, .45f, .95f);
        if (body != null)
        { beam.sortingLayerID = arrow.sortingLayerID = body.sortingLayerID; beam.sortingOrder = arrow.sortingOrder = body.sortingOrder + 2; }
        beam.positionCount = 2; beam.SetPosition(0, origin); beam.SetPosition(1, end);
        Vector2 side = new Vector2(-direction.y, direction.x) * .13f;
        arrow.positionCount = 3; arrow.SetPosition(0, end - direction * .3f + side); arrow.SetPosition(1, end); arrow.SetPosition(2, end - direction * .3f - side);
        beam.enabled = true; arrow.enabled = distance > .3f;
    }
    public void Hide() { if (beam != null) beam.enabled = false; if (arrow != null) arrow.enabled = false; }
    private void OnDisable() { Hide(); }
    private void OnDestroy()
    { if (material != null) Destroy(material); if (beam != null) Destroy(beam.gameObject); if (arrow != null) Destroy(arrow.gameObject); }
}
