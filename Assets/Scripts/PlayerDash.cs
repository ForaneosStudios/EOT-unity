
using UnityEngine;
using System.Collections.Generic;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerDash : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private Animator animator;
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Transform visual;
    [SerializeField] private MonoBehaviour playerMovement;

    [Header("Configuracion del Dash")]
    [SerializeField] private float dashSpeed = 20f;
    [SerializeField] private float dashDuration = 0.4f;
    [SerializeField] private float dashCooldown = 0.6f;

    private Rigidbody2D rb;

    private float originalGravity;
    private float dashEndTime;
    private float nextDashTime;

    private int dashDirection;
    private bool movementWasEnabled;

    public bool IsDashing { get; private set; }

    // Guardar las colisiones desactivadas para
    // restaurarlas despues del Dash.
    private struct IgnoredPair
    {
        public Collider2D playerCollider;
        public Collider2D enemyCollider;

        public IgnoredPair(
            Collider2D player,
            Collider2D enemy)
        {
            playerCollider = player;
            enemyCollider = enemy;
        }
    }

    private readonly List<IgnoredPair> ignoredPairs =
        new List<IgnoredPair>();

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (spriteRenderer == null && animator != null)
        {
            spriteRenderer =
                animator.GetComponentInChildren<SpriteRenderer>();
        }
    }

    private void Update()
    {
        if (IsDashing)
        {
            if (Time.time >= dashEndTime)
                EndDash();

            return;
        }

        if (Time.time < nextDashTime)
            return;

        bool dashPressed = false;

#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
        {
            dashPressed =
                Keyboard.current.qKey.wasPressedThisFrame;
        }

#elif ENABLE_LEGACY_INPUT_MANAGER
        dashPressed = Input.GetKeyDown(KeyCode.Q);
#endif

        if (dashPressed)
            StartDash();
    }

    private void FixedUpdate()
    {
        if (IsDashing)
        {
            // Mantener el Dash horizontal.
            // Igual que en el codigo original.
            rb.linearVelocity = new Vector2(
                dashDirection * dashSpeed,
                0f
            );
        }
        else
        {
            // Restaurar colisiones pendientes cuando
            // el personaje ya salio de los enemigos.
            RestoreEnemyCollisions(false);
        }
    }

    private void StartDash()
    {
        if (animator == null)
        {
            Debug.LogError(
                "No se encontro el Animator del personaje."
            );
            return;
        }

        if (visual == null)
        {
            Debug.LogError(
                "Asigna el objeto Visual en PlayerDash."
            );
            return;
        }

        // Direccion hacia donde mira el personaje.
        dashDirection =
            visual.localScale.x < 0f ? -1 : 1;

        // Guardar gravedad original.
        originalGravity = rb.gravityScale;

        movementWasEnabled =
            playerMovement != null &&
            playerMovement.enabled;

        // Desactivar movimiento normal.
        if (movementWasEnabled)
        {
            playerMovement.enabled = false;
        }

        IsDashing = true;

        dashEndTime = Time.time + dashDuration;
        nextDashTime = dashEndTime + dashCooldown;

        // NUEVO:
        // Ignorar colisiones fisicas con enemigos.
        IgnoreEnemyCollisions();

        // REGRESAMOS AL COMPORTAMIENTO ORIGINAL:
        // Desactivar gravedad durante el Dash.
        rb.gravityScale = 0f;

        // Impulsar horizontalmente.
        rb.linearVelocity = new Vector2(
            dashDirection * dashSpeed,
            0f
        );

        // Reproducir animacion.
        animator.SetTrigger("Dash");
    }

    private void EndDash()
    {
        if (!IsDashing)
            return;

        IsDashing = false;

        // Restaurar gravedad original.
        rb.gravityScale = originalGravity;

        // Detener impulso horizontal.
        rb.linearVelocity = new Vector2(
            0f,
            rb.linearVelocity.y
        );

        // Restaurar movimiento normal.
        if (playerMovement != null && movementWasEnabled)
        {
            playerMovement.enabled = true;
        }

        // Recuperar colisiones cuando sea seguro.
        RestoreEnemyCollisions(false);
    }

    // ======================================
    // ATRAVESAR ENEMIGOS
    // ======================================

    private void IgnoreEnemyCollisions()
    {
        // Obtener colliders del jugador.
        Collider2D[] playerColliders =
            GetComponentsInChildren<Collider2D>();

        // Buscar enemigos que tengan EnemyPatrol.
        EnemyPatrol[] enemies =
            FindObjectsByType<EnemyPatrol>(
                FindObjectsSortMode.None
            );

        foreach (EnemyPatrol enemy in enemies)
        {
            if (enemy == null || !enemy.isActiveAndEnabled)
                continue;

            Collider2D[] enemyColliders =
                enemy.GetComponentsInChildren<Collider2D>();

            foreach (Collider2D enemyCol in enemyColliders)
            {
                if (enemyCol == null ||
                    !enemyCol.enabled ||
                    enemyCol.isTrigger)
                    continue;

                foreach (Collider2D playerCol in playerColliders)
                {
                    if (playerCol == null ||
                        !playerCol.enabled ||
                        playerCol.isTrigger)
                        continue;

                    // Solo colliders fisicos de este Player.
                    if (playerCol.attachedRigidbody != rb)
                        continue;

                    // Respetar colisiones que otros sistemas
                    // ya hubieran desactivado.
                    if (Physics2D.GetIgnoreCollision(
                        playerCol, enemyCol))
                        continue;

                    Physics2D.IgnoreCollision(
                        playerCol,
                        enemyCol,
                        true
                    );

                    ignoredPairs.Add(
                        new IgnoredPair(playerCol, enemyCol)
                    );
                }
            }
        }
    }

    // ======================================
    // RESTAURAR COLISIONES
    // ======================================

    private void RestoreEnemyCollisions(bool force)
    {
        for (int i = ignoredPairs.Count - 1; i >= 0; i--)
        {
            IgnoredPair pair = ignoredPairs[i];

            Collider2D playerCol = pair.playerCollider;
            Collider2D enemyCol = pair.enemyCollider;

            if (playerCol == null || enemyCol == null)
            {
                ignoredPairs.RemoveAt(i);
                continue;
            }

            bool bothActive =
                playerCol.enabled &&
                enemyCol.enabled &&
                playerCol.gameObject.activeInHierarchy &&
                enemyCol.gameObject.activeInHierarchy;

            if (!force && bothActive)
            {
                // No volver a activar colisiones si
                // los colliders siguen superpuestos.
                if (playerCol.bounds.Intersects(
                    enemyCol.bounds))
                {
                    continue;
                }
            }

            if (bothActive)
            {
                Physics2D.IgnoreCollision(
                    playerCol,
                    enemyCol,
                    false
                );
            }

            ignoredPairs.RemoveAt(i);
        }
    }

    private void OnDisable()
    {
        if (IsDashing)
            EndDash();

        // Limpiar colisiones pendientes.
        RestoreEnemyCollisions(true);
    }
}
