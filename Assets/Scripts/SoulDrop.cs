using UnityEngine;

[RequireComponent(typeof(Health))]
public class SoulDrop : MonoBehaviour
{
    [SerializeField] private SoulPickup soulPrefab;
    [SerializeField] private Vector2 dropOffset = new Vector2(0f, 0.6f);

    private Health health;

    private void Awake()
    {
        health = GetComponent<Health>();

        if (soulPrefab == null)
        {
            Debug.LogError($"{name}: SoulDrop is missing the Soul Prefab reference.", this);
        }
    }

    private void OnEnable()
    {
        health.OnDeath += HandleDeath;
    }

    private void OnDisable()
    {
        health.OnDeath -= HandleDeath;
    }

    private void HandleDeath()
    {
        if (soulPrefab == null)
        {
            return;
        }

        Vector2 spawnPosition = (Vector2)transform.position + dropOffset;
        Instantiate(soulPrefab, spawnPosition, Quaternion.identity);
    }
}