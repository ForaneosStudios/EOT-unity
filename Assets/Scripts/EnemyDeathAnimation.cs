using UnityEngine;

[RequireComponent(typeof(Animator))]
public sealed class EnemyDeathAnimation : MonoBehaviour
{
    [Header("Death")]
    [SerializeField] private GameObject enemyRoot;
    [SerializeField] private Behaviour[] disableOnDeath;

    [Header("Special Soul Drop")]
    [SerializeField] private GameObject specialSoulPrefab;
    [SerializeField] private Transform soulSpawn;

    private static readonly int DieTrigger = Animator.StringToHash("Die");

    private Animator animator;
    private Rigidbody2D body;
    private bool deathStarted;
    private bool deathFinished;

    private void Awake()
    {
        animator = GetComponent<Animator>();

        if (enemyRoot == null)
        {
            Health health = GetComponentInParent<Health>();
            enemyRoot = health != null ? health.gameObject : gameObject;
        }

        body = enemyRoot.GetComponent<Rigidbody2D>();
    }

    public void PlayDeath()
    {
        if (deathStarted)
            return;

        deathStarted = true;

        if (disableOnDeath != null)
        {
            foreach (Behaviour behaviour in disableOnDeath)
            {
                if (behaviour != null && behaviour != this && behaviour != animator)
                    behaviour.enabled = false;
            }
        }

        if (body != null)
            body.linearVelocity = new Vector2(0f, body.linearVelocity.y);

        animator.SetTrigger(DieTrigger);
    }

    // Called by the Animation Event near the end of the death clip.
    public void FinishDeath()
    {
        if (!deathStarted || deathFinished)
            return;

        deathFinished = true;

        if (specialSoulPrefab != null)
        {
            Transform spawn = soulSpawn != null ? soulSpawn : enemyRoot.transform;
            Instantiate(specialSoulPrefab, spawn.position, Quaternion.identity);
        }

        Destroy(enemyRoot);
    }
}