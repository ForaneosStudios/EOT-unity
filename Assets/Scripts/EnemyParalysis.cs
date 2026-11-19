using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Health))]
public sealed class EnemyParalysis : MonoBehaviour
{
    [SerializeField] private MonoBehaviour enemyBehaviour;
    [SerializeField] private Animator enemyAnimator;

    private Health health;
    private Rigidbody2D body;
    private float releaseAt;
    private float previousAnimatorSpeed;
    private bool behaviourWasEnabled;
    private bool paralyzed;

    private void Awake()
    {
        health = GetComponent<Health>();
        body = GetComponent<Rigidbody2D>();
    }

    private void OnEnable() => health.OnDeath += Release;
    private void OnDisable()
    {
        health.OnDeath -= Release;
        Release();
    }

    public void Apply(float duration)
    {
        if (!isActiveAndEnabled || health.IsDead || duration <= 0f) return;
        if (enemyBehaviour == null || enemyBehaviour == this || enemyBehaviour == health)
        {
            Debug.LogWarning("EnemyParalysis: asigna el componente de IA en Enemy Behaviour.", this);
            return;
        }

        releaseAt = Mathf.Max(releaseAt, Time.time + duration);
        if (paralyzed) return;
        paralyzed = true;
        behaviourWasEnabled = enemyBehaviour.enabled;
        enemyBehaviour.enabled = false;
        if (enemyAnimator != null)
        {
            previousAnimatorSpeed = enemyAnimator.speed;
            enemyAnimator.speed = 0f;
        }
        if (body != null) body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
    }

    private void Update()
    {
        if (paralyzed && Time.time >= releaseAt) Release();
    }

    private void Release()
    {
        if (!paralyzed) return;
        paralyzed = false;
        releaseAt = 0f;
        if (enemyAnimator != null) enemyAnimator.speed = previousAnimatorSpeed;
        if (enemyBehaviour != null && !health.IsDead) enemyBehaviour.enabled = behaviourWasEnabled;
    }
}
