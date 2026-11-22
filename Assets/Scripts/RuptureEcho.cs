using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public sealed class RuptureEcho : MonoBehaviour
{
    // Position of the two leading edges in each of the six exported sprites.
    private static readonly float[] FrontProgress = { 0f, 0.48f, 0.74f, 0.96f, 1f, 1f };
    private const float FarthestEdge = 0.45f;
    private const float GroundLine = 0.25f;

    [Header("Effect Visibility")]
    [SerializeField] private Material effectMaterial;

    [SerializeField] private Sprite[] frames;
    [SerializeField] private LayerMask enemyLayers;
    [SerializeField, Min(0.05f)] private float duration = 0.85f;
    [SerializeField, Min(0.1f)] private float reachPerSide = 5f;
    [SerializeField, Min(0.01f)] private float hitRadius = 0.4f;
    [SerializeField, Min(0f)] private float hitCenterHeight = 0.35f;
    [SerializeField, Min(1)] private int damage = 1;
    [SerializeField, Min(0f)] private float knockbackForce = 3f;

    private readonly HashSet<Health> hitTargets = new HashSet<Health>();
    private SpriteRenderer visual;
    private Health owner;
    private Vector2 hitOrigin;
    private float elapsed;
    private float frontDistance;
    private int displayedFrame;
    private bool active;

    public bool HasFrames
    {
        get
        {
            if (frames == null || frames.Length != FrontProgress.Length) return false;
            foreach (Sprite frame in frames)
                if (frame == null) return false;
            return true;
        }
    }

    public void Initialize(Health source)
    {
        if (!HasFrames)
        {
            Destroy(gameObject);
            return;
        }

        owner = source;
        visual = GetComponent<SpriteRenderer>();
        Vector3 groundOrigin = transform.position;
        hitOrigin = (Vector2)groundOrigin + Vector2.up * hitCenterHeight;

        Sprite first = frames[0];
        Vector3 scale = transform.localScale;
        scale.x = reachPerSide * first.pixelsPerUnit / (FarthestEdge * first.rect.width);
        transform.localScale = scale;
        Vector2 localOrigin = new Vector2(first.rect.width * 0.5f - first.pivot.x,
            first.rect.height * GroundLine - first.pivot.y) / first.pixelsPerUnit;
        transform.position = groundOrigin - new Vector3(localOrigin.x * scale.x, localOrigin.y * scale.y, 0f);

        visual.sprite = first;
        PlayerAbilityVisual2D.Prepare(visual, source, effectMaterial);
        active = true;
        foreach (Collider2D collider in Physics2D.OverlapCircleAll(hitOrigin, hitRadius, enemyLayers))
            Hit(collider, collider.bounds.center.x < hitOrigin.x ? -1 : 1);
    }

    private void FixedUpdate()
    {
        if (!active) return;
        elapsed += Time.fixedDeltaTime;

        int frame = Mathf.Min(Mathf.FloorToInt(elapsed / duration * frames.Length), frames.Length - 1);
        if (frame != displayedFrame)
        {
            visual.sprite = frames[frame];
            displayedFrame = frame;
            float nextDistance = FrontProgress[frame] * reachPerSide;
            Sweep(-1, nextDistance);
            Sweep(1, nextDistance);
            frontDistance = nextDistance;
        }

        if (elapsed >= duration)
        {
            active = false;
            Destroy(gameObject);
        }
    }

    private void Sweep(int direction, float nextDistance)
    {
        float travel = nextDistance - frontDistance;
        if (travel <= 0f) return;
        Vector2 along = Vector2.right * direction;
        Vector2 start = hitOrigin + along * frontDistance;
        foreach (RaycastHit2D contact in Physics2D.CircleCastAll(start, hitRadius, along, travel, enemyLayers))
            if (contact.collider != null) Hit(contact.collider, direction);
    }

    private void Hit(Collider2D collider, int direction)
    {
        Health target = collider.GetComponentInParent<Health>();
        if (target == null || target == owner || target.IsDead || hitTargets.Contains(target)) return;
        if (!target.TakeDamage(damage)) return;
        hitTargets.Add(target);
        if (!target.IsDead && knockbackForce > 0f)
            target.GetComponent<Knockable>()?.Knockback(direction, knockbackForce, 0f);
    }
}
