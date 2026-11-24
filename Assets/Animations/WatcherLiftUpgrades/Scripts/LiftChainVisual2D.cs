using UnityEngine;

// Visual only: no joints, rigidbodies or colliders are added to the chains.
[ExecuteAlways, DisallowMultipleComponent]
public sealed class LiftChainVisual2D : MonoBehaviour
{
    public Transform platform, leftTop, rightTop;
    public Vector3 leftAttachment, rightAttachment;
    public Sprite linkSprite;
    public Material chainMaterial;
    [Min(.03f)] public float linkWidth = .2f;
    [Range(.4f, .95f)] public float linkOverlap = .72f;
    [Min(1f)] public float reserveLength = 20f;
    public int sortingLayerID, sortingOrder = 10;
    public Color chainColor = new Color(.85f, .8f, .75f, 1f);
    [SerializeField] private SpriteRenderer[] leftLinks, rightLinks;
    public void Build()
    {
        if (platform == null || leftTop == null || rightTop == null || linkSprite == null) return;
        int count = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max(reserveLength, Mathf.Max(
            Vector3.Distance(leftTop.position, platform.TransformPoint(leftAttachment)),
            Vector3.Distance(rightTop.position, platform.TransformPoint(rightAttachment)))) / Step) + 4, 2, 1024);
        leftLinks = Ensure(leftLinks, count, "LeftChainLink");
        rightLinks = Ensure(rightLinks, count, "RightChainLink");
        Refresh();
    }
    private float Height => linkSprite == null ? .35f : linkWidth * linkSprite.bounds.size.y / Mathf.Max(.001f, linkSprite.bounds.size.x);
    private float Step => Mathf.Max(.03f, Height * linkOverlap);
    private SpriteRenderer[] Ensure(SpriteRenderer[] previous, int count, string label)
    {
        if (previous != null && previous.Length >= count) return previous;
        var result = new SpriteRenderer[count];
        if (previous != null) System.Array.Copy(previous, result, previous.Length);
        for (int index = 0; index < count; index++)
        {
            if (result[index] != null) continue;
            var child = new GameObject(label + "_" + index.ToString("000"));
            child.transform.SetParent(transform, false);
            result[index] = child.AddComponent<SpriteRenderer>();
        }
        return result;
    }
    private void Awake() { if (Application.isPlaying) Build(); }
    private void LateUpdate() { Refresh(); }
    private void Refresh()
    {
        if (platform == null || linkSprite == null) return;
        Draw(leftLinks, leftTop, platform.TransformPoint(leftAttachment));
        Draw(rightLinks, rightTop, platform.TransformPoint(rightAttachment));
    }
    private void Draw(SpriteRenderer[] links, Transform anchor, Vector3 bottom)
    {
        if (links == null || anchor == null) return;
        Vector3 delta = anchor.position - bottom;
        float length = delta.magnitude;
        Vector3 direction = length > .001f ? delta / length : Vector3.up;
        Quaternion rotation = Quaternion.FromToRotation(Vector3.up, direction);
        for (int index = 0; index < links.Length; index++)
        {
            var link = links[index]; if (link == null) continue;
            float distance = index * Step;
            link.enabled = distance < length && length > .04f;
            if (!link.enabled) continue;
            float segmentHeight = Mathf.Min(Height, length - distance);
            link.transform.position = bottom + direction * (distance + segmentHeight * .5f);
            link.transform.rotation = rotation;
            Vector3 parentScale = transform.lossyScale;
            float narrow = index % 2 == 0 ? 1f : .55f;
            link.transform.localScale = new Vector3(
                linkWidth * narrow / Mathf.Max(.001f, linkSprite.bounds.size.x * Mathf.Abs(parentScale.x)),
                segmentHeight / Mathf.Max(.001f, linkSprite.bounds.size.y * Mathf.Abs(parentScale.y)), 1f);
            link.sprite = linkSprite; link.color = chainColor;
            link.sortingLayerID = sortingLayerID; link.sortingOrder = sortingOrder;
            if (chainMaterial != null && link.sharedMaterial != chainMaterial) link.sharedMaterial = chainMaterial;
        }
    }
    private void OnDisable()
    {
        if (leftLinks != null) foreach (var link in leftLinks) if (link != null) link.enabled = false;
        if (rightLinks != null) foreach (var link in rightLinks) if (link != null) link.enabled = false;
    }
}
