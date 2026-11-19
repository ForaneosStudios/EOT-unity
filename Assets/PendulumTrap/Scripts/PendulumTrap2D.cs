using UnityEngine;

public sealed class PendulumTrap2D : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform pivotPoint;
    [SerializeField] private Transform chainVisual;
    [SerializeField] private Rigidbody2D bladeBody;
    [SerializeField] private Sprite chainLinkSprite;

    [Header("Swing")]
    [SerializeField, Range(0.5f, 40f)] private float chainLength = 4f;
    [SerializeField, Range(0f, 80f)] private float maxAngle = 40f;
    [Tooltip("Seconds for a complete left-right-left cycle.")]
    [SerializeField, Min(0.3f)] private float period = 3.5f;
    [SerializeField, Range(0f, 360f)] private float phaseDegrees;
    [SerializeField] private bool swinging = true;

    private float elapsed;
    private bool ready;

    private void Awake()
    {
        if (pivotPoint == null || chainVisual == null || bladeBody == null)
        {
            Debug.LogError("PendulumTrap2D: assign Pivot Point, Chain Visual and Blade Body.", this);
            enabled = false;
            return;
        }
        bladeBody.bodyType = RigidbodyType2D.Kinematic;
        bladeBody.gravityScale = 0f;
        bladeBody.interpolation = RigidbodyInterpolation2D.Interpolate;
        RebuildChainVisual();
        ready = true;
        ApplyPose(AngleAt(0f), true);
    }

    private float AngleAt(float time)
    {
        return Mathf.Sin(time * Mathf.PI * 2f / Mathf.Max(0.3f, period) +
            phaseDegrees * Mathf.Deg2Rad) * maxAngle;
    }

    private void FixedUpdate()
    {
        if (!ready) return;
        if (swinging) elapsed += Time.fixedDeltaTime;
        ApplyPose(AngleAt(elapsed), false);
    }

    private void ApplyPose(float angle, bool snap)
    {
        Quaternion rotation = Quaternion.Euler(0f, 0f, angle);
        Vector3 target = pivotPoint.position + rotation * (Vector3.down * chainLength);
        if (snap)
        {
            bladeBody.position = target;
            bladeBody.rotation = angle;
        }
        else
        {
            bladeBody.MovePosition(target);
            bladeBody.MoveRotation(angle);
        }
        chainVisual.position = pivotPoint.position;
        chainVisual.rotation = rotation;
    }

    public void SetSwinging(bool value) { swinging = value; }

    // Used by the Tools menu as well as at runtime.
    public void RefreshPreview()
    {
        if (pivotPoint == null || bladeBody == null || chainVisual == null) return;
        RebuildChainVisual();
        ApplyPose(AngleAt(0f), true);
    }

    private void RebuildChainVisual()
    {
        if (chainVisual == null || chainLinkSprite == null) return;
        for (int i = chainVisual.childCount - 1; i >= 0; i--)
        {
            GameObject old = chainVisual.GetChild(i).gameObject;
            old.SetActive(false);
            if (Application.isPlaying) Destroy(old);
            else DestroyImmediate(old);
        }
        float length = Mathf.Clamp(chainLength, 0.5f, 40f);
        int count = Mathf.Clamp(Mathf.CeilToInt(length / 0.18f), 2, 256);
        float spacing = length / count;
        float scale = spacing * 1.3f / Mathf.Max(0.001f, chainLinkSprite.bounds.size.y);
        SpriteRenderer bladeRenderer = bladeBody.GetComponentInChildren<SpriteRenderer>();
        for (int i = 0; i < count; i++)
        {
            GameObject link = new GameObject("ChainLink_" + (i + 1));
            link.transform.SetParent(chainVisual, false);
            link.transform.localPosition = Vector3.down * ((i + 0.5f) * spacing);
            link.transform.localScale = new Vector3(scale * (i % 2 == 0 ? 1f : 0.65f), scale, 1f);
            SpriteRenderer renderer = link.AddComponent<SpriteRenderer>();
            renderer.sprite = chainLinkSprite;
            if (bladeRenderer != null)
            {
                renderer.sortingLayerID = bladeRenderer.sortingLayerID;
                renderer.sortingOrder = bladeRenderer.sortingOrder - 1;
            }
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (pivotPoint == null) return;
        Gizmos.color = new Color(0.95f, 0.62f, 0.2f);
        Vector3 previous = Vector3.zero;
        for (int i = 0; i <= 40; i++)
        {
            float angle = Mathf.Lerp(-maxAngle, maxAngle, i / 40f);
            Vector3 point = pivotPoint.position + Quaternion.Euler(0, 0, angle) *
                (Vector3.down * chainLength);
            if (i > 0) Gizmos.DrawLine(previous, point);
            previous = point;
        }
        Gizmos.DrawWireSphere(pivotPoint.position, 0.12f);
    }
}
