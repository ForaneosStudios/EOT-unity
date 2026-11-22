using UnityEngine;

// Patrulla independiente: no modifica ni requiere EnemyPatrol.
[RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D))]
public class LloronaPatrol : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField, Min(0f)] private float moveSpeed = 1.2f;
    [SerializeField] private int startDirection = 1;
    [SerializeField] private bool spriteFacesRight = true;
    [SerializeField, Min(0f)] private float turnCooldown = 0.25f;

    [Header("Patrol")]
    [SerializeField] private Transform patrolLeft;
    [SerializeField] private Transform patrolRight;
    [SerializeField, Min(0f)] private float patrolPauseDuration = 1f;

    [Header("Chase")]
    [SerializeField] private Transform player;
    [SerializeField, Min(0f)] private float chaseSpeed = 3f;
    [SerializeField, Min(0f)] private float detectionRange = 5f;
    [SerializeField, Min(0f)] private float loseRange = 7f;
    [SerializeField, Min(0f)] private float verticalTolerance = 1.5f;
    [SerializeField, Min(0f)] private float stopDistance = 1f;

    [Header("Sonic Attack")]
    [SerializeField] private SonicWave wavePrefab;
    [SerializeField] private Transform waveSpawn;
    [SerializeField, Min(0f)] private float attackRange = 4f;
    [SerializeField, Min(0f)] private float attackCooldown = 2.5f;
    [SerializeField, Range(0f, 0.95f)] private float waveReleaseTime = 0.35f;

    [Header("Aimed Shot")]
    [SerializeField] private bool aimAtPlayer = true;
    [SerializeField] private bool showAimIndicator = true;
    [SerializeField, Min(.2f)] private float aimWarningSeconds = .6f;
    private Vector2 lockedAim;
    private LloronaAimIndicator2D aimIndicator;

    [Header("Hit Alert")]
    [SerializeField, Min(0f)] private float hitAlertDuration = 3f;

    [Header("Detection")]
    [SerializeField] private LayerMask groundLayer;
    [SerializeField, Min(0.01f)] private float groundCheckDepth = 0.12f;
    [SerializeField, Min(0.01f)] private float wallCheckDistance = 0.12f;
    [SerializeField, Min(0.01f)] private float edgeCheckDistance = 0.4f;

    [Header("References")]
    [SerializeField] private Transform visual;
    [SerializeField] private Knockable knockable;
    [SerializeField] private Animator patrolAnimator;

    public int FacingDirection { get; private set; } = 1;
    public bool IsGrounded { get; private set; }

    private Rigidbody2D rb;
    private Collider2D bodyCollider;
    private Vector2 bodyOffsetRight;
    private Health health;
    private float pauseTimer;
    private float turnTimer;
    private bool isPausing;
    private bool hasWalkingParameter;
    private bool hasChasingParameter;
    private enum Mode { Patrol, Alert, Chase, Attack }
    private Mode mode;
    private bool canAttack;
    private bool attackEntered;
    private bool waveReleased;
    private bool attackCancelled;
    private float attackRequestedAt;
    private float nextAttackTime;
    private float alertedUntil;
    private int previousHealth;
    private static readonly int SonicTrigger = Animator.StringToHash("SonicAttack");
    private static readonly int AttackState = Animator.StringToHash("Base Layer.Llorona_Attack");
    private static readonly int Chasing = Animator.StringToHash("IsChasing");
    private static readonly int ScreamState = Animator.StringToHash("Base Layer.Llorona_Scream");
    private static readonly int ChaseState = Animator.StringToHash("Base Layer.Llorona_Chase");
    private static readonly int Walking = Animator.StringToHash("IsWalking");

    private bool HasLimits => patrolLeft != null && patrolRight != null;
    private float LeftLimit => Mathf.Min(patrolLeft.position.x, patrolRight.position.x);
    private float RightLimit => Mathf.Max(patrolLeft.position.x, patrolRight.position.x);

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        bodyCollider = GetComponent<CapsuleCollider2D>();
        bodyOffsetRight = ((CapsuleCollider2D)bodyCollider).offset;
        health = GetComponent<Health>();
        if (knockable == null) knockable = GetComponent<Knockable>();
        FacingDirection = startDirection >= 0 ? 1 : -1;
        ApplyFacing();

        // El parametro es opcional: funciona con un unico estado Llorona_Drag.
        if (patrolAnimator != null && patrolAnimator.runtimeAnimatorController != null)
        {
            foreach (AnimatorControllerParameter parameter in patrolAnimator.parameters)
            {
                if (parameter.nameHash == Walking && parameter.type == AnimatorControllerParameterType.Bool)
                    hasWalkingParameter = true;
                if (parameter.nameHash == Chasing && parameter.type == AnimatorControllerParameterType.Bool)
                    hasChasingParameter = true;
                if (parameter.nameHash == SonicTrigger && parameter.type == AnimatorControllerParameterType.Trigger)
                    canAttack = true;
            }
        }
        if (!hasChasingParameter || !patrolAnimator.HasState(0, ScreamState)
            || !patrolAnimator.HasState(0, ChaseState))
        {
            hasChasingParameter = false;
            Debug.LogWarning("LloronaPatrol: configura IsChasing (Bool), Llorona_Scream y Llorona_Chase en Base Layer. Mientras tanto solo patrullara.", this);
        }
        canAttack = canAttack && hasChasingParameter && patrolAnimator.HasState(0, AttackState);
    }

    private void OnEnable()
    {
        if (health == null) return;
        previousHealth = health.CurrentHealth;
        health.OnHealthChanged += HandleHealthChanged;
    }

    private void HandleHealthChanged(int current, int maximum)
    {
        bool damaged = current < previousHealth;
        previousHealth = current;
        // Health no informa quien golpeo: se alerta contra el Player asignado.
        if (damaged && current > 0) AlertFromHit(player);
    }

    public void AlertFromHit(Transform attacker)
    {
        if (attacker == null || (health != null && health.IsDead)) return;
        player = attacker;
        alertedUntil = Time.time + hitAlertDuration;
        isPausing = false;
        pauseTimer = 0f;
    }

    private void FixedUpdate()
    {
        turnTimer = Mathf.Max(0f, turnTimer - Time.fixedDeltaTime);
        Bounds bounds = bodyCollider.bounds;
        Vector2 feet = new Vector2(bounds.center.x, bounds.min.y);
        Vector2 checkSize = new Vector2(bounds.size.x * 0.7f, groundCheckDepth);
        IsGrounded = Physics2D.OverlapBox(feet, checkSize, 0f, groundLayer) != null;

        if (health != null && health.IsDead)
        {
            attackCancelled = true;
            HideAim();
            SetSpeed(0f);
            return;
        }

        // No sobrescribir la velocidad aplicada por Knockable.
        if (knockable != null && knockable.IsStunned)
        {
            if (mode == Mode.Attack) { attackCancelled = true; HideAim(); }
            SetWalking(false);
            return;
        }

        // Resolver el ataque aun si el knockback la levanto del suelo.
        if (mode == Mode.Attack)
        {
            SetSpeed(0f);
            UpdateSonicAttack();
            return;
        }

        if (!IsGrounded)
        {
            SetSpeed(0f);
            return;
        }

        // El grito termina cuando el Animator entra a Llorona_Chase.
        // No se usa un tiempo fijo: respeta la duracion real del clip.
        if (mode == Mode.Alert)
        {
            SetSpeed(0f);
            if (player != null) FacePlayer();
            if (patrolAnimator.GetCurrentAnimatorStateInfo(0).fullPathHash == ChaseState
                && !patrolAnimator.IsInTransition(0))
                mode = Mode.Chase;
            return;
        }

        if (mode == Mode.Chase)
        {
            if (!CanSeePlayer(true))
            {
                mode = Mode.Patrol;
                SetChasing(false);
                SetSpeed(0f);
                return;
            }
            UpdateChase(bounds);
            return;
        }

        // Puede detectar al jugador tambien durante una pausa de patrulla.
        if (hasChasingParameter && CanSeePlayer(false))
        {
            mode = Mode.Alert;
            isPausing = false;
            pauseTimer = 0f;
            FacePlayer();
            SetSpeed(0f);
            SetChasing(true);
            return;
        }

        if (isPausing)
        {
            SetSpeed(0f);
            pauseTimer -= Time.fixedDeltaTime;
            if (pauseTimer <= 0f)
            {
                isPausing = false;
                Face(-FacingDirection);
                turnTimer = turnCooldown;
            }
            return;
        }

        // Si el enemigo aparece fuera del tramo, intentar regresar a el.
        if (HasLimits)
        {
            if (rb.position.x < LeftLimit - 0.01f) Face(1);
            else if (rb.position.x > RightLimit + 0.01f) Face(-1);

            float remaining = FacingDirection > 0
                ? RightLimit - rb.position.x
                : rb.position.x - LeftLimit;
            if (remaining <= 0.01f)
            {
                BeginPause();
                return;
            }
        }

        if (WallAhead(bounds) || !GroundAhead(bounds))
        {
            SetSpeed(0f);
            if (turnTimer <= 0f) BeginPause();
            return;
        }

        float speed = moveSpeed;
        if (HasLimits)
        {
            float remaining = FacingDirection > 0
                ? RightLimit - rb.position.x
                : rb.position.x - LeftLimit;
            speed = Mathf.Min(speed, Mathf.Max(0f, remaining) / Time.fixedDeltaTime);
        }
        SetSpeed(FacingDirection * speed);
    }

    private bool CanSeePlayer(bool chasing)
    {
        if (player == null || !player.gameObject.activeInHierarchy) return false;
        Health targetHealth = player.GetComponentInParent<Health>();
        if (targetHealth != null && targetHealth.IsDead) return false;
        Vector2 offset = (Vector2)player.position - rb.position;
        float range = chasing || Time.time < alertedUntil
            ? Mathf.Max(detectionRange, loseRange) : detectionRange;
        if (Mathf.Abs(offset.x) > range || Mathf.Abs(offset.y) > verticalTolerance)
            return false;
        if (!chasing && Time.time >= alertedUntil && offset.x * FacingDirection <= 0f) return false;

        Vector2 origin = bodyCollider.bounds.center;
        Collider2D targetCollider = player.GetComponent<Collider2D>();
        Vector2 target = targetCollider != null
            ? (Vector2)targetCollider.bounds.center : (Vector2)player.position;
        // Un golpe reciente permite reconocer al Player por detras y fuera
        // del rango normal. La onda sigue sin atravesar las paredes.
        return Physics2D.Linecast(origin, target, groundLayer).collider == null;
    }

    private void FacePlayer()
    {
        if (player == null) return;
        float delta = player.position.x - rb.position.x;
        if (Mathf.Abs(delta) > 0.01f) Face(delta > 0f ? 1 : -1);
    }

    private void UpdateChase(Bounds bounds)
    {
        FacePlayer();
        float distance = Mathf.Abs(player.position.x - rb.position.x);
        if (canAttack && wavePrefab != null && Time.time >= nextAttackTime
            && distance <= attackRange
            && (!aimAtPlayer || Vector2.Distance(WaveOrigin(), PlayerTarget()) <= Mathf.Min(attackRange, wavePrefab.TravelRange))
            && patrolAnimator.GetCurrentAnimatorStateInfo(0).fullPathHash == ChaseState
            && !patrolAnimator.IsInTransition(0))
        {
            mode = Mode.Attack;
            attackEntered = false;
            waveReleased = false;
            attackCancelled = false;
            attackRequestedAt = Time.time;
            Vector2 delta = aimAtPlayer ? PlayerTarget() - WaveOrigin() : Vector2.right * FacingDirection;
            lockedAim = delta.sqrMagnitude > .001f ? delta.normalized : Vector2.right * FacingDirection;
            UpdateAim();
            SetSpeed(0f);
            patrolAnimator.SetTrigger(SonicTrigger);
            return;
        }
        float remaining = Mathf.Abs(player.position.x - rb.position.x) - stopDistance;
        if (remaining <= 0f || WallAhead(bounds) || !GroundAhead(bounds))
        {
            SetSpeed(0f);
            return;
        }
        // La persecucion puede salir del tramo de patrulla, sin cruzar bordes.
        float speed = Mathf.Min(chaseSpeed, remaining / Time.fixedDeltaTime);
        SetSpeed(FacingDirection * speed);
    }

    private void UpdateSonicAttack()
    {
        AnimatorStateInfo state = patrolAnimator.GetCurrentAnimatorStateInfo(0);
        if (!waveReleased && !attackCancelled) UpdateAim();
        if (state.fullPathHash == AttackState)
        {
            attackEntered = true;
            if (!waveReleased && state.normalizedTime >= waveReleaseTime
                && Time.time - attackRequestedAt >= aimWarningSeconds)
            {
                waveReleased = true; HideAim();
                if (!attackCancelled && IsGrounded)
                {
                    Vector3 origin = WaveOrigin();
                    SonicWave wave = Instantiate(wavePrefab, origin, Quaternion.identity);
                    wave.Initialize(lockedAim, health);
                }
            }
            return;
        }

        if (attackEntered && !patrolAnimator.IsInTransition(0))
        {
            FinishSonicAttack();
        }
        else if (!attackEntered && Time.time - attackRequestedAt > 1.5f)
        {
            Debug.LogWarning("LloronaPatrol: no entro en Llorona_Attack. Revisa la transicion y SonicAttack.", this);
            FinishSonicAttack();
        }
    }

    private void FinishSonicAttack()
    {
        HideAim();
        patrolAnimator.ResetTrigger(SonicTrigger);
        nextAttackTime = Time.time + attackCooldown;
        mode = Mode.Chase;
    }

    private Vector2 WaveOrigin() => waveSpawn != null ? (Vector2)waveSpawn.position
        : (Vector2)bodyCollider.bounds.center + Vector2.right * FacingDirection * (bodyCollider.bounds.extents.x + .15f);
    private Vector2 PlayerTarget()
    {
        if (player == null) return WaveOrigin() + Vector2.right * FacingDirection;
        var target = player.GetComponent<Collider2D>();
        return target != null ? (Vector2)target.bounds.center : (Vector2)player.position;
    }
    private void UpdateAim()
    {
        if (!showAimIndicator || wavePrefab == null) return;
        if (aimIndicator == null) aimIndicator = gameObject.AddComponent<LloronaAimIndicator2D>();
        var bodySprite = patrolAnimator != null ? patrolAnimator.GetComponent<SpriteRenderer>() : null;
        aimIndicator.Show(WaveOrigin(), lockedAim, Mathf.Min(attackRange, wavePrefab.TravelRange), groundLayer, transform, bodySprite);
    }
    private void HideAim() { if (aimIndicator != null) aimIndicator.Hide(); }

    private void SetChasing(bool chasing)
    {
        if (patrolAnimator != null && hasChasingParameter)
            patrolAnimator.SetBool(Chasing, chasing);
    }

    private void BeginPause()
    {
        isPausing = true;
        pauseTimer = patrolPauseDuration;
        SetSpeed(0f);
    }

    private bool WallAhead(Bounds bounds)
    {
        Vector2 center = new Vector2(
            bounds.center.x + FacingDirection * (bounds.extents.x + wallCheckDistance * 0.5f),
            bounds.center.y);
        Vector2 size = new Vector2(wallCheckDistance, bounds.size.y * 0.6f);
        return Physics2D.OverlapBox(center, size, 0f, groundLayer) != null;
    }

    private bool GroundAhead(Bounds bounds)
    {
        Vector2 origin = new Vector2(
            bounds.center.x + FacingDirection * (bounds.extents.x + wallCheckDistance),
            bounds.min.y + groundCheckDepth * 0.5f);
        return Physics2D.Raycast(origin, Vector2.down, edgeCheckDistance, groundLayer).collider != null;
    }

    private void SetSpeed(float speed)
    {
        rb.linearVelocity = new Vector2(speed, rb.linearVelocity.y);
        SetWalking(Mathf.Abs(speed) > 0.01f);
    }

    private void SetWalking(bool walking)
    {
        if (patrolAnimator != null && hasWalkingParameter)
            patrolAnimator.SetBool(Walking, walking);
    }

    private void Face(int direction)
    {
        FacingDirection = direction >= 0 ? 1 : -1;
        ApplyFacing();
    }

    private void ApplyFacing()
    {
        // The body collider belongs to the root, while only Visual is flipped.
        // Mirror its horizontal offset so it stays on the same visible body.
        if (bodyCollider is CapsuleCollider2D capsule)
            capsule.offset = new Vector2(bodyOffsetRight.x * FacingDirection * (spriteFacesRight ? 1f : -1f), bodyOffsetRight.y);
        if (visual == null || visual == transform) return;
        Vector3 scale = visual.localScale;
        scale.x = Mathf.Abs(scale.x) * FacingDirection * (spriteFacesRight ? 1 : -1);
        visual.localScale = scale;
    }

    private void OnDisable()
    {
        HideAim();
        if (health != null) health.OnHealthChanged -= HandleHealthChanged;
        if (patrolAnimator != null && canAttack) patrolAnimator.ResetTrigger(SonicTrigger);
        if (rb != null) SetSpeed(0f);
        mode = Mode.Patrol;
        SetChasing(false);
        isPausing = false;
        pauseTimer = 0f;
        turnTimer = 0f;
        alertedUntil = 0f;
    }

    private void OnDrawGizmosSelected()
    {
        Collider2D col = GetComponent<Collider2D>();
        if (col == null) return;
        Bounds bounds = col.bounds;
        int direction = Application.isPlaying ? FacingDirection : (startDirection >= 0 ? 1 : -1);
        Vector2 feet = new Vector2(bounds.center.x, bounds.min.y);
        Gizmos.color = Color.green;
        Gizmos.DrawWireCube(feet, new Vector2(bounds.size.x * 0.7f, groundCheckDepth));
        Gizmos.color = Color.red;
        Vector2 wall = new Vector2(bounds.center.x + direction * (bounds.extents.x + wallCheckDistance * 0.5f), bounds.center.y);
        Gizmos.DrawWireCube(wall, new Vector2(wallCheckDistance, bounds.size.y * 0.6f));
        Gizmos.color = Color.yellow;
        Vector2 edge = new Vector2(bounds.center.x + direction * (bounds.extents.x + wallCheckDistance), bounds.min.y + groundCheckDepth * 0.5f);
        Gizmos.DrawLine(edge, edge + Vector2.down * edgeCheckDistance);
        if (patrolLeft != null && patrolRight != null)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawLine(patrolLeft.position, patrolRight.position);
        }
    }
}
