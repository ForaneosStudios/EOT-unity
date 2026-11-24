using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Animator))]
public sealed class EnemyDeathAnimation : MonoBehaviour
{
    [Header("Death")]
    [SerializeField] private GameObject enemyRoot;
    [SerializeField] private Behaviour[] disableOnDeath;
    [SerializeField] private string deathState;
    [SerializeField, Min(.2f)] private float maximumDeathSeconds = 4f;
    [Header("Special Soul Drop")]
    [SerializeField] private GameObject specialSoulPrefab;
    [SerializeField] private Transform soulSpawn;
    private static readonly int DieTrigger = Animator.StringToHash("Die");
    private Animator animator;
    private Rigidbody2D body;
    private Health health;
    private bool deathStarted, deathFinished;
    private void Awake()
    {
        animator = GetComponent<Animator>();
        health = GetComponentInParent<Health>();
        if (enemyRoot == null) enemyRoot = health != null ? health.gameObject : gameObject;
        body = enemyRoot.GetComponent<Rigidbody2D>();
    }
    private void OnEnable() { if (health != null) health.OnDeath += PlayDeath; }
    private void OnDisable() { if (health != null) health.OnDeath -= PlayDeath; }
    public void PlayDeath()
    {
        if (deathStarted) return;
        deathStarted = true;
        foreach (var control in enemyRoot.GetComponentsInChildren<MonoBehaviour>(true))
            if (control is EnemyPatrol || control is LloronaPatrol || control is ContactDamage) control.enabled = false;
        if (disableOnDeath != null)
            foreach (Behaviour control in disableOnDeath)
                if (control != null && control != this && control != animator) control.enabled = false;
        foreach (var collider in enemyRoot.GetComponentsInChildren<Collider2D>(true)) collider.enabled = false;
        if (body != null) { body.linearVelocity = Vector2.zero; body.angularVelocity = 0f; body.simulated = false; }
        bool canAnimate = animator != null && animator.isActiveAndEnabled && animator.runtimeAnimatorController != null;
        if (canAnimate)
        {
            int state = !string.IsNullOrWhiteSpace(deathState) ? Animator.StringToHash(deathState) : 0;
            if (state != 0 && animator.HasState(0, state)) animator.Play(state, 0, 0f);
            else
                foreach (var parameter in animator.parameters)
                    if (parameter.type == AnimatorControllerParameterType.Trigger && parameter.nameHash == DieTrigger)
                    { animator.SetTrigger(DieTrigger); break; }
        }
        // Existing FinishDeath animation events remain valid; this is only a fallback.
        if (isActiveAndEnabled && gameObject.activeInHierarchy) StartCoroutine(WaitForDeath());
        else Destroy(enemyRoot, Mathf.Max(.2f, maximumDeathSeconds));
    }
    private IEnumerator WaitForDeath()
    {
        float elapsed = 0f, limit = Mathf.Max(.2f, maximumDeathSeconds);
        int state = !string.IsNullOrWhiteSpace(deathState) ? Animator.StringToHash(deathState) : 0;
        while (!deathFinished && elapsed < limit)
        {
            yield return null;
            elapsed += Time.deltaTime;
            if (animator != null && animator.isActiveAndEnabled && state != 0)
            {
                var info = animator.GetCurrentAnimatorStateInfo(0);
                if (info.fullPathHash == state)
                {
                    // Animator overrides can use a longer clip than the base controller.
                    limit = Mathf.Max(limit, info.length / Mathf.Max(.05f, Mathf.Abs(info.speedMultiplier)) + .35f);
                    if (info.normalizedTime >= 1f) break;
                }
            }
        }
        FinishDeath();
    }
    public void FinishDeath()
    {
        if (!deathStarted || deathFinished) return;
        deathFinished = true;
        if (specialSoulPrefab != null)
        {
            Transform spawn = soulSpawn != null ? soulSpawn : enemyRoot.transform;
            Instantiate(specialSoulPrefab, spawn.position, Quaternion.identity);
        }
        Destroy(enemyRoot);
    }
}
