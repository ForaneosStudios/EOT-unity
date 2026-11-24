using UnityEngine;

public class ContactDamage : MonoBehaviour
{
    [SerializeField] private int damage = 1;
    [SerializeField] private LayerMask targetLayers;

    [Header("Knockback")]
    [SerializeField] private float horizontalForce = 8f;
    [SerializeField] private float verticalForce = 8f;

    private Health sourceHealth;

    private void Awake()
    {
        sourceHealth = GetComponentInParent<Health>();
        if (targetLayers.value == 0)
        {
            Debug.LogError($"{name}: ContactDamage has no Target Layers assigned.", this);
        }
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        if (sourceHealth != null && sourceHealth.IsDead) return;
        // Only react to the layers we care about (e.g. Player)
        if ((targetLayers.value & (1 << collision.gameObject.layer)) == 0)
        {
            return;
        }

        Health targetHealth = collision.collider.GetComponentInParent<Health>();
        if (targetHealth == null)
        {
            return;
        }

        // TakeDamage returns false while the target is invulnerable
        if (!targetHealth.TakeDamage(damage))
        {
            return;
        }

        Knockable targetKnockable = targetHealth.GetComponent<Knockable>();
        if (targetKnockable != null)
        {
            // Push the target away from this object
            float directionX = targetHealth.transform.position.x - transform.position.x;
            targetKnockable.Knockback(directionX, horizontalForce, verticalForce);
        }
    }
}