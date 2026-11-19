using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public sealed class PendulumTrapDamage2D : MonoBehaviour
{
    [Header("Player")]
    [SerializeField] private Rigidbody2D player;
    [SerializeField] private Health playerHealth;

    [Header("Damage")]
    [SerializeField, Min(1)] private int damage = 1;
    [SerializeField, Min(0.05f)] private float hitInterval = 0.8f;
    [SerializeField] private bool damageEnabled = true;

    private float nextHitAt;

    private void Awake()
    {
        if (!GetComponent<Collider2D>().isTrigger)
            Debug.LogWarning("PendulumTrapDamage2D: activate Is Trigger on the blade collider.", this);
        if (playerHealth == null && player != null)
            playerHealth = player.GetComponentInParent<Health>();
        if (player == null || playerHealth == null)
            Debug.LogWarning("PendulumTrapDamage2D: assign Player and Player Health. The blade can move without these, but cannot deal damage.", this);
    }

    private void OnEnable() { nextHitAt = 0f; }
    private void OnTriggerEnter2D(Collider2D other) { TryHit(other); }
    private void OnTriggerStay2D(Collider2D other) { TryHit(other); }

    private void TryHit(Collider2D other)
    {
        if (!isActiveAndEnabled || !damageEnabled || Time.timeScale <= 0f || player == null ||
            playerHealth == null || playerHealth.IsDead ||
            other.attachedRigidbody != player || other.isTrigger || Time.time < nextHitAt)
            return;
        nextHitAt = Time.time + hitInterval;
        // Use the project's existing Health method, including its own invulnerability rules.
        playerHealth.TakeDamage(damage);
    }
}
