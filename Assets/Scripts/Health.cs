using System;
using System.Collections.Generic;
using UnityEngine;

public class Health : MonoBehaviour
{
    [Header("Health")]
    [SerializeField] private int maxHealth = 5;

    [Header("Invulnerability")]
    [SerializeField] private float invulnerabilityDuration = 0.8f;
    [SerializeField] private float blinkInterval = 0.1f;
    [SerializeField] private SpriteRenderer[] blinkRenderers;

    [Header("Damage Sound")]
    [SerializeField] private AudioSource damageAudioSource;
    [SerializeField] private AudioClip damageSound;

    // Other components react to these events instead of polling Health.
    public event Action OnDeath;
    public event Action<int, int> OnHealthChanged; // current, max

    public int CurrentHealth { get; private set; }
    public int MaxHealth => maxHealth + (upgrades != null ? upgrades.MaxHealthBonus : 0);
    public bool IsInvulnerable => invulnerabilityTimer > 0f;
    public bool IsDead { get; private set; }

    private PlayerUpgrades upgrades;
    private float invulnerabilityTimer;
    private readonly HashSet<SpriteRenderer> hiddenByBlink = new HashSet<SpriteRenderer>();

    private void Awake()
    {
        upgrades = GetComponent<PlayerUpgrades>();
        CurrentHealth = MaxHealth;

        if (blinkRenderers == null || blinkRenderers.Length == 0)
        {
            blinkRenderers = GetComponentsInChildren<SpriteRenderer>(true);
        }
    }

    private void Start()
    {
        OnHealthChanged?.Invoke(CurrentHealth, MaxHealth);
    }

    private void OnDisable()
    {
        SetRenderersVisible(true);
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

    // Returns true only if the damage was actually applied.
    public bool TakeDamage(int amount)
    {
        return ApplyDamage(amount, false);
    }

    public bool TakeFallDamage()
    {
        return ApplyDamage(1, true);
    }

    private bool ApplyDamage(int amount, bool ignoreInvulnerability)
    {
        if (IsDead || amount <= 0 || (!ignoreInvulnerability && IsInvulnerable))
        {
            return false;
        }

        CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
        OnHealthChanged?.Invoke(CurrentHealth, MaxHealth);

        if (CurrentHealth == 0)
        {
            Die();
        }
        else
        {
            SetInvulnerable(invulnerabilityDuration);

            if (damageAudioSource != null && damageSound != null)
            {
                damageAudioSource.PlayOneShot(damageSound);
            }
        }

        return true;
    }

    public void Heal(int amount)
    {
        if (IsDead || amount <= 0)
        {
            return;
        }

        int bonus = upgrades != null ? upgrades.RecoveryBonus : 0;
        CurrentHealth += (int)Math.Min(MaxHealth - CurrentHealth, (long)amount + bonus);
        OnHealthChanged?.Invoke(CurrentHealth, MaxHealth);
    }

    public void ApplyMaxHealthUpgrade(int gained)
    {
        if (!IsDead)
            CurrentHealth = Mathf.Clamp(CurrentHealth + gained, 0, MaxHealth);

        OnHealthChanged?.Invoke(CurrentHealth, MaxHealth);
    }

    // Instant death that ignores invulnerability (used by KillZone).
    public void Kill()
    {
        if (IsDead)
        {
            return;
        }

        CurrentHealth = 0;
        OnHealthChanged?.Invoke(CurrentHealth, MaxHealth);
        Die();
    }

    private void Die()
    {
        if (IsDead) return;
        IsDead = true;
        invulnerabilityTimer = 0f;
        SetRenderersVisible(true);
        Echoes.RunStatistics.DemoRunTracker.NotifyHealthDeath(this);
        OnDeath?.Invoke();
    }

    // Used by the dash and by respawn to grant temporary invulnerability.
    public void SetInvulnerable(float duration)
    {
        invulnerabilityTimer = Mathf.Max(invulnerabilityTimer, duration);
    }

    // Used by respawn to bring the character back to full health.
    public void ResetHealth()
    {
        IsDead = false;
        CurrentHealth = MaxHealth;
        invulnerabilityTimer = 0f;
        SetRenderersVisible(true);
        OnHealthChanged?.Invoke(CurrentHealth, MaxHealth);
    }

    private void SetRenderersVisible(bool visible)
    {
        if (visible)
        {
            foreach (SpriteRenderer spriteRenderer in hiddenByBlink)
            {
                if (spriteRenderer != null)
                    spriteRenderer.forceRenderingOff = false;
            }

            hiddenByBlink.Clear();
            return;
        }

        // Temporarily suppress drawing without changing any renderer's enabled state.
        foreach (SpriteRenderer spriteRenderer in blinkRenderers)
        {
            if (spriteRenderer != null && spriteRenderer.enabled &&
                spriteRenderer.gameObject.activeInHierarchy && !spriteRenderer.forceRenderingOff)
            {
                spriteRenderer.forceRenderingOff = true;
                hiddenByBlink.Add(spriteRenderer);
            }
        }
    }

    // Right-click the component header in Play mode to test damage without an attack.
    [ContextMenu("Debug/Take 1 Damage")]
    private void DebugTakeDamage()
    {
        TakeDamage(1);
    }
}
