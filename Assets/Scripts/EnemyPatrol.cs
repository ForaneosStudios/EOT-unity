using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class EnemyPatrol : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 2.5f;
    [SerializeField] private int startDirection = 1;
    [SerializeField] private float turnCooldown = 0.25f;

    [Header("Patrol")]
    [SerializeField] private Transform patrolLeft;
    [SerializeField] private Transform patrolRight;
    [SerializeField, Min(0f)] private float patrolPauseDuration = 1f;

    [Header("Chase")]
    [SerializeField] private Transform player;
    [SerializeField, Min(0f)] private float chaseSpeed = 4.5f;
    [SerializeField, Min(0f)] private float detectionRange = 5f;
    [SerializeField, Min(0f)] private float loseRange = 7f;
    [SerializeField, Min(0f)] private float sightHeight = 0.6f;
    [SerializeField, Min(0f)] private float verticalTolerance = 1f;
    [SerializeField, Min(0f)] private float stopDistance = 0.8f;

    [Header("Claw Attack")]
    [SerializeField] private bool clawAttackEnabled;
    [SerializeField, Min(0f)] private float clawRange = 1.15f;
    [SerializeField, Min(0f)] private float clawCooldown = 0.65f;
    [SerializeField, Min(1)] private int clawDamage = 1;
    [SerializeField] private LayerMask playerLayer;
    [SerializeField] private Vector2 clawHitboxOffset = new Vector2(0.8f, 0.65f);
    [SerializeField] private Vector2 clawHitboxSize = new Vector2(1.6f, 1.2f);

    [Header("Claw Slam")]
    [SerializeField] private bool clawSlamEnabled;
    [SerializeField, Min(1)] private int clawSlamDamage = 1;
    [SerializeField] private Vector2 clawSlamHitboxOffset = new Vector2(1.05f, 0.35f);
    [SerializeField] private Vector2 clawSlamHitboxSize = new Vector2(1.5f, 0.9f);

    [Header("Bite")]
    [SerializeField] private bool biteEnabled;
    [SerializeField, Min(0f)] private float biteLungeSpeed = 3.5f;
    [SerializeField, Min(0f)] private float biteLungeDuration = 0.3f;
    [SerializeField, Min(1)] private int biteDamage = 1;
    [SerializeField] private Vector2 biteHitboxOffset = new Vector2(0.9f, 0.9f);
    [SerializeField] private Vector2 biteHitboxSize = new Vector2(1.25f, 0.85f);

    [Header("Detection")]
    [SerializeField] private LayerMask groundLayer;
    [SerializeField] private Vector2 wallCheckOffset = new Vector2(0.45f, 0.6f);
    [SerializeField] private Vector2 wallCheckSize = new Vector2(0.1f, 0.8f);
    [SerializeField] private Vector2 edgeCheckOffset = new Vector2(0.45f, 0.1f);
    [SerializeField] private float edgeCheckDistance = 0.4f;
    [SerializeField] private Vector2 groundCheckSize = new Vector2(0.6f, 0.1f);

    [Header("References")]
    [SerializeField] private Transform visual;
    [SerializeField] private Knockable knockable;
    [SerializeField] private Animator patrolAnimator;

    public int FacingDirection { get; private set; }
    public bool IsGrounded { get; private set; }

    private const string ClawState = "Base Layer.Esbirro_ClawSweep";
    private const string ClawSlamState = "Base Layer.Esbirro_ClawSlam";
    private const string BiteState = "Base Layer.Esbirro_Bite";
    private static readonly int ClawAttackTrigger = Animator.StringToHash("ClawAttack");
    private static readonly int ClawSlamAttackTrigger = Animator.StringToHash("ClawSlamAttack");

    private Health sourceHealth;
    private Rigidbody2D rb;
    private CapsuleCollider2D bodyCollider;
    private float turnTimer;
    private float pauseTimer;
    private bool isPausing;
    private bool isChasing;
    private bool alertedByHit;
    private bool wasAttacking;
    private bool biteReady;
    private bool biteHitUsed;
    private float biteLungeUntil;
    private bool nextClawIsSlam;
    private bool clawHitUsed = true;
    private float nextClawTime;
    private readonly List<Collider2D> clawOverlaps = new List<Collider2D>(4);

    private bool HasPatrolLimits => patrolLeft != null && patrolRight != null;
    private float LeftLimit => Mathf.Min(patrolLeft.position.x, patrolRight.position.x);
    private float RightLimit => Mathf.Max(patrolLeft.position.x, patrolRight.position.x);

    private void Awake()
    {
        sourceHealth = GetComponent<Health>();
        rb = GetComponent<Rigidbody2D>();
        bodyCollider = GetComponent<CapsuleCollider2D>();

        FacingDirection = startDirection >= 0 ? 1 : -1;
        ApplyFacing();
    }

    private void FixedUpdate()
    {
        if (sourceHealth != null && sourceHealth.IsDead) return;
        turnTimer = Mathf.Max(0f, turnTimer - Time.fixedDeltaTime);

        Vector2 feet = GetFootPosition(bodyCollider, rb.position);
        IsGrounded = Physics2D.OverlapBox(feet, groundCheckSize, 0f, groundLayer);

        bool isInClaw = false;
        if (clawAttackEnabled && patrolAnimator != null)
        {
            bool isInSlam = clawSlamEnabled && IsInState(ClawSlamState);
            isInClaw = isInSlam || IsInState(ClawState);
            if (isInClaw)
                nextClawIsSlam = !isInSlam;
        }

        bool isInBite = clawAttackEnabled && clawSlamEnabled && biteEnabled
            && patrolAnimator != null && IsInState(BiteState);
        bool isAttacking = isInClaw || isInBite;

        if (wasAttacking && !isAttacking)
        {
            nextClawTime = Time.time + clawCooldown;
            biteReady = false;
            biteLungeUntil = 0f;
        }

        wasAttacking = isAttacking;

        if (knockable != null && knockable.IsStunned)
        {
            clawHitUsed = true;
            biteReady = false;
            return;
        }

        if (isInBite)
        {
            bool canAdvance = biteReady && Time.time < biteLungeUntil
                && IsGrounded && !IsWallAhead() && IsGroundAhead(feet);
            SetHorizontalSpeed(canAdvance ? FacingDirection * biteLungeSpeed : 0f);
            return;
        }

        if (isInClaw)
        {
            SetHorizontalSpeed(0f);
            return;
        }

        if (isPausing)
        {
            if (alertedByHit)
                pauseTimer = 0f;

            UpdatePatrolPause();
            return;
        }

        bool isInCrawl = patrolAnimator == null || IsInState("Base Layer.Crawl");
        bool canEvaluateChase = patrolAnimator != null && (isInCrawl || isChasing);
        bool shouldChase = canEvaluateChase && CanSeePlayer();

        if (canEvaluateChase)
            alertedByHit = false;

        if (shouldChase != isChasing)
        {
            isChasing = shouldChase;
            patrolAnimator.SetBool("IsChasing", isChasing);

            if (!isChasing && clawAttackEnabled)
            {
                biteReady = false;
                patrolAnimator.ResetTrigger(ClawAttackTrigger);
                if (clawSlamEnabled)
                    patrolAnimator.ResetTrigger(ClawSlamAttackTrigger);
            }
        }

        if (isChasing)
        {
            UpdateChase(feet);
            return;
        }

        if (!isInCrawl)
        {
            SetHorizontalSpeed(0f);
            return;
        }

        UpdatePatrol(feet);
    }

    public void AlertFromHit(Transform attacker)
    {
        if (attacker == null)
            return;

        player = attacker;
        alertedByHit = true;
    }

    private void UpdatePatrol(Vector2 feet)
    {
        if (HasPatrolLimits && (rb.position.x < LeftLimit || rb.position.x > RightLimit))
        {
            FaceDirection(rb.position.x < LeftLimit ? 1 : -1);

            if (IsGrounded && !IsWallAhead() && IsGroundAhead(feet))
                MoveWithinPatrolLimits(moveSpeed);
            else
                SetHorizontalSpeed(0f);

            return;
        }

        if (HasPatrolLimits && DistanceToPatrolLimit() <= 0.01f)
        {
            isPausing = true;
            pauseTimer = patrolPauseDuration;
            SetHorizontalSpeed(0f);

            if (patrolAnimator != null)
                patrolAnimator.SetBool("IsWalking", false);

            return;
        }

        if (IsGrounded && turnTimer <= 0f && (IsWallAhead() || !IsGroundAhead(feet)))
            Turn();

        MoveWithinPatrolLimits(moveSpeed);
    }

    private void UpdatePatrolPause()
    {
        SetHorizontalSpeed(0f);

        if (patrolAnimator != null && !IsInState("Base Layer.Idle"))
            return;

        pauseTimer -= Time.fixedDeltaTime;
        if (pauseTimer > 0f)
            return;

        isPausing = false;
        Turn();

        if (patrolAnimator != null)
            patrolAnimator.SetBool("IsWalking", true);
    }

    private bool CanSeePlayer()
    {
        if (player == null)
            return false;

        Vector2 target = player.position;
        Vector2 offset = target - rb.position;
        float range = isChasing || alertedByHit
            ? Mathf.Max(detectionRange, loseRange)
            : detectionRange;

        if (Mathf.Abs(offset.x) > range || Mathf.Abs(offset.y) > verticalTolerance)
            return false;

        if (!isChasing && !alertedByHit && offset.x * FacingDirection <= 0f)
            return false;

        Vector2 eyeOffset = Vector2.up * sightHeight;
        return !Physics2D.Linecast(rb.position + eyeOffset, target + eyeOffset, groundLayer);
    }

    private void UpdateChase(Vector2 feet)
    {
        float deltaX = player.position.x - rb.position.x;

        if (Mathf.Abs(deltaX) > 0.01f)
            FaceDirection(deltaX > 0f ? 1 : -1);

        if (!IsInState("Base Layer.Esbirro_Run") || !IsGrounded)
        {
            SetHorizontalSpeed(0f);
            return;
        }

        float distance = Mathf.Abs(deltaX);
        bool useSlam = clawSlamEnabled && nextClawIsSlam;
        if (clawAttackEnabled && Time.time >= nextClawTime
            && (distance <= clawRange || FindClawTarget(useSlam) != null))
        {
            SetHorizontalSpeed(0f);
            clawHitUsed = false;
            biteReady = useSlam && biteEnabled;
            biteHitUsed = false;
            biteLungeUntil = 0f;
            patrolAnimator.SetTrigger(useSlam ? ClawSlamAttackTrigger : ClawAttackTrigger);
            return;
        }

        float chaseStopDistance = clawAttackEnabled ? Mathf.Min(stopDistance, clawRange) : stopDistance;
        float remainingDistance = distance - chaseStopDistance;

        if (remainingDistance <= 0f || IsWallAhead() || !IsGroundAhead(feet))
        {
            SetHorizontalSpeed(0f);
            return;
        }

        float speed = Mathf.Min(chaseSpeed, remainingDistance / Time.fixedDeltaTime);
        SetHorizontalSpeed(FacingDirection * speed);
    }

    public void ApplyClawHit()
    {
        if ((sourceHealth != null && sourceHealth.IsDead) || !clawAttackEnabled || clawHitUsed || patrolAnimator == null
            || (knockable != null && knockable.IsStunned))
            return;

        bool isInSlam = clawSlamEnabled && IsInState(ClawSlamState);
        if (!isInSlam && !IsInState(ClawState))
            return;

        clawHitUsed = true;
        if (!CanSeePlayer())
            return;

        Health target = FindClawTarget(isInSlam);
        if (target != null)
            target.TakeDamage(isInSlam ? clawSlamDamage : clawDamage);
    }

    public void BeginBiteLunge()
    {
        if (!CanUseBiteEvent() || biteLungeUntil > 0f)
            return;

        biteLungeUntil = Time.time + biteLungeDuration;
    }

    public void ApplyBiteHit()
    {
        if (!CanUseBiteEvent() || biteHitUsed)
            return;

        biteHitUsed = true;
        if (!CanSeePlayer())
            return;

        Health target = FindAttackTarget(biteHitboxOffset, biteHitboxSize);
        if (target != null)
            target.TakeDamage(biteDamage);
    }

    private bool CanUseBiteEvent()
    {
        return (sourceHealth == null || !sourceHealth.IsDead) && clawAttackEnabled && clawSlamEnabled && biteEnabled && biteReady
            && patrolAnimator != null && IsInState(BiteState)
            && (knockable == null || !knockable.IsStunned);
    }

    private Health FindClawTarget(bool isSlam)
    {
        return isSlam
            ? FindAttackTarget(clawSlamHitboxOffset, clawSlamHitboxSize)
            : FindAttackTarget(clawHitboxOffset, clawHitboxSize);
    }

    private Health FindAttackTarget(Vector2 offset, Vector2 size)
    {
        Vector2 center = rb.position + Mirror(offset, FacingDirection);
        ContactFilter2D filter = new ContactFilter2D();
        filter.SetLayerMask(playerLayer);
        filter.useTriggers = Physics2D.queriesHitTriggers;

        int count = Physics2D.OverlapBox(center, size, 0f, filter, clawOverlaps);
        for (int i = 0; i < count; i++)
        {
            Collider2D hit = clawOverlaps[i];
            if (hit.transform != player && !hit.transform.IsChildOf(player))
                continue;

            Health health = hit.GetComponentInParent<Health>();
            if (health != null)
                return health;
        }

        return null;
    }

    private float DistanceToPatrolLimit()
    {
        return FacingDirection > 0
            ? RightLimit - rb.position.x
            : rb.position.x - LeftLimit;
    }

    private void MoveWithinPatrolLimits(float speed)
    {
        if (HasPatrolLimits)
        {
            float remainingDistance = Mathf.Max(0f, DistanceToPatrolLimit());
            speed = Mathf.Min(speed, remainingDistance / Time.fixedDeltaTime);
        }

        SetHorizontalSpeed(FacingDirection * speed);
    }

    private void SetHorizontalSpeed(float speed)
    {
        rb.linearVelocity = new Vector2(speed, rb.linearVelocity.y);
    }

    private bool IsInState(string stateName)
    {
        return patrolAnimator.GetCurrentAnimatorStateInfo(0).IsName(stateName);
    }

    private bool IsWallAhead()
    {
        Vector2 center = rb.position + Mirror(wallCheckOffset, FacingDirection);
        return Physics2D.OverlapBox(center, wallCheckSize, 0f, groundLayer);
    }

    private bool IsGroundAhead(Vector2 feet)
    {
        Vector2 origin = feet + Mirror(edgeCheckOffset, FacingDirection);
        return Physics2D.Raycast(origin, Vector2.down, edgeCheckDistance, groundLayer);
    }

    private static Vector2 GetFootPosition(CapsuleCollider2D capsule, Vector2 fallback)
    {
        if (capsule == null)
            return fallback;

        Bounds bounds = capsule.bounds;
        return new Vector2(bounds.center.x, bounds.min.y);
    }

    private void Turn()
    {
        FaceDirection(-FacingDirection);
        turnTimer = turnCooldown;
    }

    private void FaceDirection(int direction)
    {
        if (FacingDirection == direction)
            return;

        FacingDirection = direction;
        ApplyFacing();
    }

    private void ApplyFacing()
    {
        if (visual == null)
            return;

        Vector3 scale = visual.localScale;
        scale.x = Mathf.Abs(scale.x) * FacingDirection;
        visual.localScale = scale;
    }

    private static Vector2 Mirror(Vector2 offset, int direction)
    {
        return new Vector2(offset.x * direction, offset.y);
    }

    private void OnDrawGizmosSelected()
    {
        int direction = Application.isPlaying
            ? FacingDirection
            : (startDirection >= 0 ? 1 : -1);

        Vector2 position = transform.position;
        Vector2 feet = GetFootPosition(GetComponent<CapsuleCollider2D>(), position);

        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(position + Mirror(wallCheckOffset, direction), wallCheckSize);

        Gizmos.color = Color.yellow;
        Vector2 edgeOrigin = feet + Mirror(edgeCheckOffset, direction);
        Gizmos.DrawLine(edgeOrigin, edgeOrigin + Vector2.down * edgeCheckDistance);

        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(feet, groundCheckSize);

        if (clawAttackEnabled)
        {
            Gizmos.color = Color.magenta;
            Gizmos.DrawWireCube(position + Mirror(clawHitboxOffset, direction), clawHitboxSize);

            if (clawSlamEnabled)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawWireCube(position + Mirror(clawSlamHitboxOffset, direction), clawSlamHitboxSize);

                if (biteEnabled)
                {
                    Gizmos.color = new Color(1f, 0.55f, 0f);
                    Gizmos.DrawWireCube(position + Mirror(biteHitboxOffset, direction), biteHitboxSize);
                }
            }
        }
    }
}
