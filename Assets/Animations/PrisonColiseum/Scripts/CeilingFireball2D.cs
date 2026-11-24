using UnityEngine;

public sealed class CeilingFireball2D : MonoBehaviour
{
    private PrisonColiseum2D arena;
    private SpriteRenderer drawing;
    private Sprite[] flight, impact;
    private AudioSource audioSource;
    private AudioClip impactSound;
    private float age, impactAge;
    private bool exploded;
    private int damage;
    private LayerMask collisionMask;
    private const float speed = 8f, radius = .25f;
    public void Initialize(PrisonColiseum2D room, Sprite[] flying, Sprite[] hitting, Material material, int layer, int hitDamage, LayerMask mask, AudioClip sound)
    {
        arena = room; flight = flying; impact = hitting; damage = hitDamage; collisionMask = mask; impactSound = sound;
        drawing = gameObject.AddComponent<SpriteRenderer>(); drawing.sortingLayerID = layer; drawing.sortingOrder = 43;
        SetFrame(flight[0], 1.8f);
        if (material != null) ColiseumSpriteMaterial2D.Bind(drawing, material);
        audioSource = gameObject.AddComponent<AudioSource>(); audioSource.playOnAwake = false; audioSource.spatialBlend = 0f;
    }
    private void Update()
    {
        if (arena != null && arena.IsDeathPresentationHeld) return;
        if (arena == null || !arena.IsFighting) { Destroy(gameObject); return; }
        if (Time.timeScale <= 0f) return;
        float dt = Time.deltaTime;
        if (exploded)
        {
            impactAge += dt;
            float duration = impact.Length / 18f;
            if (impactAge < duration) SetFrame(impact[Mathf.Min(impact.Length - 1, Mathf.FloorToInt(impactAge * 18f))], 3.4f);
            else drawing.enabled = false;
            if (impactAge >= Mathf.Max(duration, impactSound != null ? impactSound.length : 0f)) Destroy(gameObject);
            return;
        }
        age += dt;
        if (age >= 4f) { Destroy(gameObject); return; }
        SetFrame(flight[Mathf.FloorToInt(age * 14f) % flight.Length], 1.8f);
        Vector2 origin = transform.position;
        float distance = speed * dt, nearest = float.PositiveInfinity;
        var dash = arena.player != null ? arena.player.GetComponent<PlayerDash>() : null;
        foreach (var hit in Physics2D.CircleCastAll(origin, radius, Vector2.down, distance, collisionMask))
        {
            if (hit.collider == null || hit.collider.isTrigger) continue;
            var health = hit.collider.GetComponentInParent<Health>();
            if (health != null && health != arena.playerHealth) continue;
            if (health == arena.playerHealth && dash != null && dash.IsDashing) continue;
            nearest = Mathf.Min(nearest, hit.distance);
        }
        if (!float.IsPositiveInfinity(nearest))
        {
            transform.position = origin + Vector2.down * nearest;
            Explode(); return;
        }
        transform.position = origin + Vector2.down * distance;
    }
    private void Explode()
    {
        exploded = true; impactAge = 0f; SetFrame(impact[0], 3.4f);
        if (impactSound != null) audioSource.PlayOneShot(impactSound, .5f);
        var dash = arena.player != null ? arena.player.GetComponent<PlayerDash>() : null;
        if (dash != null && dash.IsDashing) return;
        foreach (var hit in Physics2D.OverlapCircleAll(transform.position, .7f))
            if (hit.GetComponentInParent<Health>() == arena.playerHealth)
            { arena.playerHealth.TakeDamage(Mathf.Max(1, damage)); break; }
    }
    private void SetFrame(Sprite frame, float size)
    {
        if (frame == null) return;
        drawing.sprite = frame;
        transform.localScale = Vector3.one * (size / frame.bounds.size.x);
    }
}
