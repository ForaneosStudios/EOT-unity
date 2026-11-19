using UnityEngine;

[RequireComponent(typeof(Health))]
public class DestroyOnDeath : MonoBehaviour
{
    [SerializeField] private float delay = 0f;

    private Health health;

    private void Awake()
    {
        health = GetComponent<Health>();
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
        EnemyDeathAnimation deathAnimation =
            GetComponentInChildren<EnemyDeathAnimation>();

        if (deathAnimation != null)
        {
            deathAnimation.PlayDeath();
            return;
        }

        Destroy(gameObject, delay);
    }
}