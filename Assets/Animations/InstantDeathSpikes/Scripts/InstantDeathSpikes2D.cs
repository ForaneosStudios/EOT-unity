using UnityEngine;

[DisallowMultipleComponent, RequireComponent(typeof(Rigidbody2D))]
public sealed class InstantDeathSpikes2D : MonoBehaviour
{
    [Tooltip("Only this player's Health is killed. If empty, requires PlayerRespawn on the touching actor.")]
    public Health playerHealth;
    [HideInInspector] public SpriteRenderer[] segments;
    private void Awake()
    {
        var body = GetComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Static;
        body.gravityScale = 0f;
    }
    private void OnTriggerEnter2D(Collider2D other) { Touch(other); }
    private void OnTriggerStay2D(Collider2D other) { Touch(other); }
    private void Touch(Collider2D other)
    {
        var health = other.GetComponentInParent<Health>();
        if (health == null || health.IsDead) return;
        if (playerHealth != null)
        {
            if (health != playerHealth) return;
        }
        else if (health.GetComponent<PlayerRespawn>() == null) return;
        // Health.Kill bypasses damage invulnerability and emits the existing
        // HealthChanged/OnDeath events consumed by PlayerRespawn.
        health.Kill();
    }
}
