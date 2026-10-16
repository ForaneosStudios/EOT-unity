using System;
using UnityEngine;

public class Health : MonoBehaviour
{
    [Header("Health")]
    [SerializeField] private int maxHealth = 5;

    [Header("Invulnerability")]
    [SerializeField] private float invulnerabilityDuration = 0.8f;
    [SerializeField] private float blinkInterval = 0.1f;
    [SerializeField] private SpriteRenderer[] blinkRenderers;

    // Other components react to these events instead of polling Health
    public event Action OnDeath;
    public event Action<int, int> OnHealthChanged; // current, max

    public int CurrentHealth { get; private set; }
    public int MaxHealth => maxHealth;
    public bool IsInvulnerable => invulnerabilityTimer > 0f;
    public bool IsDead { get; private set; }

    private float invulnerabilityTimer;

    private void Awake()
    {
        CurrentHealth = maxHealth;

        // Fallback: if no renderers were assigned, blink every sprite in the children
        if (blinkRenderers == null || blinkRenderers.Length == 0)
        {
            blinkRenderers = GetComponentsInChildren<SpriteRenderer>(true);
        }
    }

    private void Start()
    {
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
    }

    private void Update()
    {
        if (invulnerabilityTimer <= 0f)
        {
            return;
        }

        invulnerabilityTimer -= Time.deltaTime;

        if (invulnerabilityTimer > 0f)
        {
            bool visible = Mathf.Repeat(invulnerabilityTimer, blinkInterval * 2f) > blinkInterval;
            SetRenderersVisible(visible);
        }
        else
        {
            SetRenderersVisible(true);
        }
    }

    // Returns true only if the damage was actually applied
    public bool TakeDamage(int amount)
    {
        if (IsDead || IsInvulnerable || amount <= 0)
        {
            return false;
        }

        CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);

        if (CurrentHealth == 0)
        {
            Die();
        }
        else
        {
            SetInvulnerable(invulnerabilityDuration);
        }

        return true;
    }

    public void Heal(int amount)
    {
        if (IsDead || amount <= 0)
        {
            return;
        }

        CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
    }

       // Instant death that ignores invulnerability (used by KillZone)
   public void Kill()
   {
       if (IsDead)
       {
           return;
       }

       CurrentHealth = 0;
       OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
       Die();
   }

   private void Die()
   {
       IsDead = true;
       invulnerabilityTimer = 0f;
       SetRenderersVisible(true);
       OnDeath?.Invoke();
   }

    // Used by the dash and by respawn to grant temporary invulnerability
    public void SetInvulnerable(float duration)
    {
        invulnerabilityTimer = Mathf.Max(invulnerabilityTimer, duration);
    }

    // Used by respawn (stage 6) to bring the character back to full health
    public void ResetHealth()
    {
        IsDead = false;
        CurrentHealth = maxHealth;
        invulnerabilityTimer = 0f;
        SetRenderersVisible(true);
        OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
    }

    private void SetRenderersVisible(bool visible)
    {
        foreach (SpriteRenderer spriteRenderer in blinkRenderers)
        {
            if (spriteRenderer != null)
            {
                spriteRenderer.enabled = visible;
            }
        }
    }

    // Right-click the component header in Play mode to test damage without an attack
    [ContextMenu("Debug/Take 1 Damage")]
    private void DebugTakeDamage()
    {
        TakeDamage(1);
    }
}