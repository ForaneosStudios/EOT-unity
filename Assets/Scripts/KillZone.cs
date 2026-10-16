using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class KillZone : MonoBehaviour
{
    [SerializeField] private LayerMask targetLayers;

    private void Awake()
    {
        if (targetLayers.value == 0)
        {
            Debug.LogError($"{name}: KillZone has no Target Layers assigned.", this);
        }

        if (!GetComponent<Collider2D>().isTrigger)
        {
            Debug.LogWarning($"{name}: KillZone collider should be a trigger.", this);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if ((targetLayers.value & (1 << other.gameObject.layer)) == 0)
        {
            return;
        }

        Health targetHealth = other.GetComponentInParent<Health>();
        if (targetHealth != null)
        {
            targetHealth.Kill();
        }
    }
}