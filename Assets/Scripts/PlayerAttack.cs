using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerAttack : MonoBehaviour
{
    [Header("Attack")]
    [SerializeField] private int damage = 1;
    [SerializeField] private float cooldown = 0.35f;
    [SerializeField] private Vector2 attackOffset = new Vector2(0.8f, 0.9f);
    [SerializeField] private float attackRadius = 0.6f;
    [SerializeField] private LayerMask enemyLayers;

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

    private PlayerControls controls;
    private float cooldownTimer;
    private float visualTimer;

    // Avoids hitting the same enemy twice when it has several colliders
    private readonly HashSet<Health> hitTargets = new HashSet<Health>();

    private void Awake()
    {
        controls = new PlayerControls();

        if (movement == null)
        {
            Debug.LogError($"{name}: PlayerAttack is missing the PlayerMovement reference.", this);
        }

        if (enemyLayers.value == 0)
        {
            Debug.LogError($"{name}: PlayerAttack has no Enemy Layers assigned.", this);
        }

        if (attackVisual != null)
        {
            attackVisual.SetActive(false);
        }
    }

    private void OnEnable()
    {
        controls.Player.Enable();
        controls.Player.Attack.performed += OnAttackPerformed;
    }

    private void OnDisable()
    {
        controls.Player.Attack.performed -= OnAttackPerformed;
        controls.Player.Disable();

        if (attackVisual != null)
        {
            attackVisual.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        controls.Dispose();
    }

    private void Update()
    {
        if (cooldownTimer > 0f)
        {
            cooldownTimer -= Time.deltaTime;
        }

        if (visualTimer > 0f)
        {
            visualTimer -= Time.deltaTime;

            if (visualTimer <= 0f && attackVisual != null)
            {
                attackVisual.SetActive(false);
            }
        }
    }

    private void OnAttackPerformed(InputAction.CallbackContext context)
    {
        if (cooldownTimer > 0f || movement == null)
        {
            return;
        }

        // No attacking while being knocked back
        if (knockable != null && knockable.IsStunned)
        {
            return;
        }

        PerformAttack();
    }

    private void PerformAttack()
    {
        cooldownTimer = cooldown;
        ShowVisual();
         if (animator != null) 
        {
            animator.SetTrigger("MVP_Attack_01");
            }

            
        int direction = movement.FacingDirection;
        Vector2 center = GetAttackCenter(direction);
        Collider2D[] hits = Physics2D.OverlapCircleAll(center, attackRadius, enemyLayers);

        hitTargets.Clear();

        foreach (Collider2D hit in hits)
        {
            Health targetHealth = hit.GetComponentInParent<Health>();

            // Skip objects without Health and enemies already hit by this swing
            if (targetHealth == null || !hitTargets.Add(targetHealth))
            {
                continue;
            }

            if (!targetHealth.TakeDamage(damage))
            {
                continue;
            }

            Knockable targetKnockable = targetHealth.GetComponent<Knockable>();
            if (targetKnockable != null)
            {
                targetKnockable.Knockback(direction, horizontalForce, verticalForce);
            }
        }

       
    }

    private void ShowVisual()
    {
        if (attackVisual == null)
        {
            return;
        }

        attackVisual.SetActive(true);
        visualTimer = visualDuration;
    }

    private Vector2 GetAttackCenter(int direction)
    {
        Vector2 position = transform.position;
        return position + new Vector2(attackOffset.x * direction, attackOffset.y);
    }

    private void OnDrawGizmosSelected()
    {
        int direction = (Application.isPlaying && movement != null) ? movement.FacingDirection : 1;
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(GetAttackCenter(direction), attackRadius);
    }
}