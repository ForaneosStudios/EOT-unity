using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerAttack : MonoBehaviour
{
    [Header("Attack")]
    [SerializeField] private int damage = 1;
    [SerializeField] private float cooldown = 0.12f;
    [SerializeField, Min(0f)] private float attackInputBuffer = 0.25f;
    [SerializeField] private LayerMask enemyLayers;

    [Header("Destructible Objects")]
    [SerializeField] private LayerMask breakableLayers;

    [Header("Attack 1 Hitbox")]
    // Keep original field names to preserve existing Inspector values.
    [SerializeField] private Vector2 attackOffset =
        new Vector2(0.8f, 0.9f);
    [SerializeField, Min(0f)] private float attackRadius = 0.6f;

    [Header("Attack 2 Hitbox")]
    [SerializeField] private Vector2 attack2Offset =
        new Vector2(0.8f, 0.9f);
    [SerializeField, Min(0f)] private float attack2Radius = 0.6f;

    [SerializeField] private bool matchFirstAttackReach = true;
    [SerializeField, Range(0f, .3f)] private float attack2ActiveWindow = .14f;

    [Header("Extra Attack Reach")]
    [SerializeField, Min(0f)] private float extraAttackReach = .18f;

    [Header("Knockback")]
    [SerializeField] private float horizontalForce = 6f;
    [SerializeField] private float verticalForce = 4f;

    [Header("Feedback")]
    [SerializeField] private GameObject attackVisual;
    [SerializeField] private float visualDuration = 0.15f;

    [Header("References")]
    [SerializeField] private PlayerMovement movement;
    [SerializeField] private Knockable knockable;
    [SerializeField] private Animator animator;

    [Header("Combo de 2 ataques")]
    [Range(0f, 1f)]
    [SerializeField] private float attack1HitTime = 0.50f;

    [Range(0f, 1f)]
    [SerializeField] private float attack2HitTime = 0.50f;

    [Range(0f, 0.95f)]
    [SerializeField] private float comboTransitionTime = 0.75f;

    [Range(0f, 0.99f)]
    [SerializeField] private float comboInputLimit = 0.90f;

    private static readonly int Attack1Trigger =
        Animator.StringToHash("MVP_Attack_01");

    private static readonly int Attack2Trigger =
        Animator.StringToHash("MVP_Attack_02");

    private static readonly int Attack1State =
        Animator.StringToHash("Player_Attack1");

    private static readonly int Attack2State =
        Animator.StringToHash("Player_Attack2");

    private enum AttackStage
    {
        None,
        First,
        Second
    }

    private AttackStage currentStage = AttackStage.None;

    public float GroundAttackMoveScale
    {
        get
        {
            if (!isActiveAndEnabled || animator == null ||
                currentStage == AttackStage.None)
            {
                return 1f;
            }

            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            if (animator.IsInTransition(0))
            {
                AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(0);
                if (next.shortNameHash == Attack2State)
                {
                    state = next;
                }
            }

            if (state.shortNameHash == Attack2State)
            {
                float unlockTime = Mathf.Min(1f, attack2HitTime + 0.15f);
                return state.normalizedTime < unlockTime ? 0f : 1f;
            }

            if (currentStage == AttackStage.First && !firstStateSeen)
            {
                return 0.35f;
            }

            if (state.shortNameHash == Attack1State)
            {
                float unlockTime = Mathf.Min(1f, attack1HitTime + 0.05f);
                return state.normalizedTime < unlockTime ? 0.35f : 1f;
            }

            return 1f;
        }
    }

    private PlayerControls controls;

    private float cooldownTimer;
    private float attackBufferedUntil = -1f;
    private float visualTimer;
    private float attackStartedAt;
    private float secondTriggeredAt;

    private bool secondQueued;
    private bool secondTriggerSent;
    private bool firstHitApplied;
    private bool secondHitApplied;
    private bool firstStateSeen;
    private bool secondStateSeen;

    private readonly HashSet<Health> hitTargets =
        new HashSet<Health>();

    // One door hit per swing, even with multiple colliders.
    private readonly HashSet<BreakableDoor> hitDoors =
        new HashSet<BreakableDoor>();

    private PlayerUpgrades upgrades;
    private Health health;

    private void Initialize()
    {
        upgrades = GetComponentInParent<PlayerUpgrades>();
        health = GetComponentInParent<Health>();

        if (movement == null)
            movement = GetComponent<PlayerMovement>();

        if (knockable == null)
            knockable = GetComponent<Knockable>();

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (movement == null)
        {
            Debug.LogError(
                "PlayerAttack: falta PlayerMovement.", this);
        }

        if (animator == null)
        {
            Debug.LogError(
                "PlayerAttack: falta Animator.", this);
        }

        if (enemyLayers.value == 0)
        {
            Debug.LogWarning(
                "PlayerAttack: configura Enemy Layers.", this);
        }

        if (attackVisual != null)
            attackVisual.SetActive(false);

        controls = new PlayerControls();
    }

    private void OnEnable()
    {
        // OnEnable also runs when Unity reloads the scripts during play.
        if (controls == null)
            Initialize();

        controls.Player.Enable();
        controls.Player.Attack.performed += OnAttackPerformed;
    }

    private void OnDisable()
    {
        if (controls != null)
        {
            controls.Player.Attack.performed -= OnAttackPerformed;
            controls.Player.Disable();
        }

        currentStage = AttackStage.None;
        attackBufferedUntil = -1f;
        secondQueued = false;
        secondTriggerSent = false;

        if (animator != null)
        {
            animator.ResetTrigger(Attack1Trigger);
            animator.ResetTrigger(Attack2Trigger);
        }

        if (attackVisual != null)
            attackVisual.SetActive(false);
    }

    private void OnDestroy()
    {
        controls?.Dispose();
    }

    private void Update()
    {
        if (controls == null) return;
        if (Time.timeScale <= 0f) return;
        if ((health != null && health.IsDead) || (movement != null && !movement.enabled)
            || (knockable != null && knockable.IsStunned))
        {
            attackBufferedUntil = -1f;
            if (currentStage != AttackStage.None) FinishCombo();
            return;
        }

        if (cooldownTimer > 0f)
        {
            cooldownTimer = Mathf.Max(
                0f,
                cooldownTimer - Time.deltaTime
            );
        }

        UpdateVisual();

        if (currentStage == AttackStage.None)
        {
            if (cooldownTimer <= 0f &&
                Time.time <= attackBufferedUntil &&
                movement != null &&
                animator != null &&
                (knockable == null || !knockable.IsStunned))
            {
                StartFirstAttack();
            }

            return;
        }

        if (animator == null)
            return;

        AnimatorStateInfo state =
            animator.GetCurrentAnimatorStateInfo(0);

        if (currentStage == AttackStage.First)
        {
            UpdateFirstAttack(state);
        }
        else if (currentStage == AttackStage.Second)
        {
            UpdateSecondAttack(state);
        }
    }

    // =====================================
    // ENTRADA DEL JUGADOR
    // =====================================

    private void OnAttackPerformed(
        InputAction.CallbackContext context)
    {
        if (movement == null || animator == null || !movement.enabled
            || Time.timeScale <= 0f || (health != null && health.IsDead))
            return;

        if (knockable != null && knockable.IsStunned)
            return;

        if (currentStage == AttackStage.First)
        {
            QueueSecondAttack();
            if (secondQueued)
                return;
        }

        if (currentStage != AttackStage.None || cooldownTimer > 0f)
        {
            if (attackInputBuffer > 0f)
                attackBufferedUntil = Time.time + attackInputBuffer + cooldownTimer;

            return;
        }

        StartFirstAttack();
    }

    // =====================================
    // PRIMER ATAQUE
    // =====================================

    private void StartFirstAttack()
    {
        currentStage = AttackStage.First;
        attackBufferedUntil = -1f;

        secondQueued = false;
        secondTriggerSent = false;

        firstHitApplied = false;
        secondHitApplied = false;

        firstStateSeen = false;
        secondStateSeen = false;

        attackStartedAt = Time.time;

        animator.ResetTrigger(Attack2Trigger);
        animator.SetTrigger(Attack1Trigger);
    }

    private void QueueSecondAttack()
    {
        if (secondQueued || secondTriggerSent)
            return;

        AnimatorStateInfo state =
            animator.GetCurrentAnimatorStateInfo(0);

        // Permitir preparar el combo mientras
        // el primer ataque no haya terminado.
        bool canQueue =
            !firstStateSeen ||
            (
                state.shortNameHash == Attack1State &&
                state.normalizedTime < comboInputLimit
            );

        if (canQueue)
        {
            secondQueued = true;
        }
    }

    private void UpdateFirstAttack(AnimatorStateInfo state)
    {
        if (state.shortNameHash == Attack2State)
        {
            currentStage = AttackStage.Second;
            secondStateSeen = true;

            UpdateSecondAttack(state);
            return;
        }

        if (state.shortNameHash == Attack1State)
        {
            firstStateSeen = true;

            float progress = state.normalizedTime;

            // Aplicar daño una sola vez,
            // cuando el mazo llega al impacto.
            if (!firstHitApplied &&
                progress >= attack1HitTime)
            {
                firstHitApplied = true;
                ApplyDamage(attackOffset, attackRadius);
                ShowVisual();
            }

            // Segundo clic guardado:
            // activar el ataque 2 cerca del
            // final del primer movimiento.
            if (secondQueued &&
                !secondTriggerSent &&
                progress >= Mathf.Max(comboTransitionTime, attack1HitTime) &&
                progress < 1f)
            {
                animator.SetTrigger(Attack2Trigger);

                secondTriggerSent = true;
                secondTriggeredAt = Time.time;
            }

            // Si no hubo segundo clic,
            // terminar el combo al acabar.
            if (progress >= 1f && !secondTriggerSent)
            {
                FinishCombo();
            }

            // Proteccion si falta la transicion
            // hacia el segundo ataque.
            if (secondTriggerSent &&
                progress >= 1.1f &&
                Time.time - secondTriggeredAt > 0.4f)
            {
                Debug.LogWarning(
                    "Revisa la transicion " +
                    "Player_Attack1 -> Player_Attack2.",
                    this
                );

                FinishCombo();
            }

            return;
        }

        // El primer estado no llego a activarse.
        if (!firstStateSeen &&
            Time.time - attackStartedAt > 1f)
        {
            Debug.LogWarning(
                "No se activo Player_Attack1. " +
                "Revisa el Animator.", this
            );

            FinishCombo();
            return;
        }

        // El Animator regreso a otro estado.
        if (firstStateSeen &&
            !animator.IsInTransition(0))
        {
            if (!secondTriggerSent ||
                Time.time - secondTriggeredAt > 0.2f)
            {
                FinishCombo();
            }
        }
    }

    // =====================================
    // SEGUNDO ATAQUE
    // =====================================

    private void UpdateSecondAttack(AnimatorStateInfo state)
    {
        if (state.shortNameHash == Attack2State)
        {
            secondStateSeen = true;

            float progress = state.normalizedTime;

            // A short contact window, with one successful hit per target/swing.
            if (progress >= attack2HitTime && (!secondHitApplied || progress <= attack2HitTime + attack2ActiveWindow))
            {
                if (!secondHitApplied)
                {
                    secondHitApplied = true;
                    hitTargets.Clear(); hitDoors.Clear();
                    ShowVisual();
                }
                Vector2 offset = matchFirstAttackReach
                    ? new Vector2(Mathf.Max(Mathf.Abs(attackOffset.x), Mathf.Abs(attack2Offset.x)), attackOffset.y) : attack2Offset;
                float radius = matchFirstAttackReach ? Mathf.Max(attackRadius, attack2Radius) : attack2Radius;
                ApplyDamage(offset, radius, true);
            }

            if (progress >= 1f)
            {
                FinishCombo();
            }

            return;
        }

        if (secondStateSeen &&
            !animator.IsInTransition(0))
        {
            FinishCombo();
        }
    }

    // =====================================
    // DAÑO Y EMPUJE
    // =====================================

    private void ApplyDamage(Vector2 offset, float radius, bool keepSwingTargets = false)
    {
        radius += Mathf.Max(0f, extraAttackReach) * .5f;
        int direction = movement.FacingDirection;

        Vector2 center = GetAttackCenter(direction, offset);

        Collider2D[] hits = Physics2D.OverlapCircleAll(
            center,
            radius,
            enemyLayers
        );

        // Evita duplicar daño por varios
        // colliders del mismo enemigo.
        if (!keepSwingTargets) hitTargets.Clear();
        int hitDamage = damage + (upgrades != null ? upgrades.AttackBonus : 0);

        foreach (Collider2D hit in hits)
        {
            Health targetHealth =
                hit.GetComponentInParent<Health>();

            if (targetHealth == null ||
                hitTargets.Contains(targetHealth))
            {
                continue;
            }

            if (!targetHealth.TakeDamage(hitDamage))
                continue;
            hitTargets.Add(targetHealth);

            if (targetHealth.IsDead) continue;

            hit.GetComponentInParent<EnemyPatrol>()?.AlertFromHit(transform);
            hit.GetComponentInParent<LloronaPatrol>()?.AlertFromHit(transform);

            Knockable targetKnockable =
                targetHealth.GetComponent<Knockable>();

            if (targetKnockable != null)
            {
                targetKnockable.Knockback(
                    direction,
                    horizontalForce,
                    verticalForce
                );
            }
        }

        // Check destructible doors using the SAME attack hitbox
        // that struck enemies (Attack 1 or Attack 2).
        if (breakableLayers.value != 0)
        {
            Collider2D[] doorHits = Physics2D.OverlapCircleAll(
                center,
                radius,
                breakableLayers
            );

            if (!keepSwingTargets) hitDoors.Clear();
            foreach (Collider2D hit in doorHits)
            {
                BreakableDoor door = hit.GetComponentInParent<BreakableDoor>();
                if (door == null || !hitDoors.Add(door))
                    continue;

                door.ReceiveHit();
            }
        }
    }

    // =====================================
    // FINALIZAR COMBO
    // =====================================

    private void FinishCombo()
    {
        if (currentStage == AttackStage.None)
            return;

        currentStage = AttackStage.None;

        secondQueued = false;
        secondTriggerSent = false;

        animator.ResetTrigger(Attack2Trigger);

        animator.ResetTrigger(Attack1Trigger);
        cooldownTimer = Mathf.Max(0f, cooldown);

        // Keep a recent press valid through the recovery that just started.
        if (Time.time <= attackBufferedUntil)
            attackBufferedUntil += cooldownTimer;
    }

    // =====================================
    // EFECTO VISUAL
    // =====================================

    private void ShowVisual()
    {
        if (attackVisual == null)
            return;

        attackVisual.SetActive(true);
        visualTimer = visualDuration;
    }

    private void UpdateVisual()
    {
        if (visualTimer <= 0f)
            return;

        visualTimer -= Time.deltaTime;

        if (visualTimer <= 0f &&
            attackVisual != null)
        {
            attackVisual.SetActive(false);
        }
    }

    // =====================================
    // ZONA DE ATAQUE
    // =====================================

    private Vector2 GetAttackCenter(int direction, Vector2 offset)
    {
        Vector2 position = transform.position;

        return position + new Vector2(
            (offset.x + Mathf.Max(0f, extraAttackReach) * .5f) * direction,
            offset.y
        );
    }

    private void OnDrawGizmosSelected()
    {
        int direction =
            Application.isPlaying && movement != null
            ? movement.FacingDirection
            : 1;

        // Cyan = Attack 1. Yellow = Attack 2.
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(
            GetAttackCenter(direction, attackOffset),
            attackRadius + Mathf.Max(0f, extraAttackReach) * .5f
        );

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(
            GetAttackCenter(direction, matchFirstAttackReach ? new Vector2(Mathf.Max(Mathf.Abs(attackOffset.x), Mathf.Abs(attack2Offset.x)), attackOffset.y) : attack2Offset),
            (matchFirstAttackReach ? Mathf.Max(attackRadius, attack2Radius) : attack2Radius) + Mathf.Max(0f, extraAttackReach) * .5f
        );
    }
}
