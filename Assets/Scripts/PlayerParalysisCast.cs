using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DisallowMultipleComponent]
[RequireComponent(typeof(Animator), typeof(PlayerSoulAbsorption))]
public sealed class PlayerParalysisCast : MonoBehaviour
{
    [SerializeField] private ParalysisWave wavePrefab;
    [SerializeField] private Transform waveSpawn;
    [SerializeField] private string abilityName = "Onda de La Llorona";
    [SerializeField] private string idleState = "Base Layer.MVP_Idle";
    [SerializeField] private string castState = "Base Layer.Player_ParalysisCast";

    [Header("Rupture Echo")]
    [SerializeField] private RuptureEcho rupturePrefab;
    [SerializeField] private Transform ruptureOrigin;
    [SerializeField] private string ruptureAbilityName = "Eco de Ruptura";
    [SerializeField] private string ruptureCastState = "Base Layer.Player_RuptureEcho";

    private Animator animator;
    private PlayerSoulAbsorption soul;
    private Health health;
    private PlayerMovement movement;
    private PlayerAttack attack;
    private PlayerDash dash;
    private PlayerParalysis paralysis;
    private Knockable knockable;
    private Rigidbody2D body;
    private bool casting;
    private bool released;
    private bool enteredCastState;
    private bool attackWasEnabled;
    private bool dashWasEnabled;
    private int idleHash;
    private int castHash;
    private int ruptureHash;
    private int activeCastHash;
    private bool castingRupture;
    private int direction;
    private float requestedAt;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        soul = GetComponent<PlayerSoulAbsorption>();
        health = GetComponentInParent<Health>();
        if (health != null)
        {
            movement = health.GetComponent<PlayerMovement>();
            attack = health.GetComponent<PlayerAttack>();
            dash = health.GetComponent<PlayerDash>();
            paralysis = health.GetComponent<PlayerParalysis>();
            knockable = health.GetComponent<Knockable>();
            body = health.GetComponent<Rigidbody2D>();
        }
        idleHash = Animator.StringToHash(idleState);
        castHash = Animator.StringToHash(castState);
        ruptureHash = Animator.StringToHash(ruptureCastState);
    }

    private void Update()
    {
        if (Time.timeScale <= 0f) return;

        if (casting)
        {
            if (IsParalyzed || health == null || health.IsDead)
            {
                released = true;
                return;
            }
            if (!animator.isActiveAndEnabled || animator.runtimeAnimatorController == null)
            {
                FinishCast();
                return;
            }

            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            bool inCastState = state.fullPathHash == activeCastHash;
            if (inCastState) enteredCastState = true;
            if (!enteredCastState && Time.time - requestedAt < 0.25f) return;
            if (!inCastState || state.normalizedTime >= 1f)
            {
                if (!released)
                    Debug.LogWarning($"PlayerParalysisCast: revisa el evento {(castingRupture ? nameof(ReleaseRuptureEcho) : nameof(ReleaseParalysisWave))} en el clip.", this);
                if (state.fullPathHash == activeCastHash && !animator.IsInTransition(0))
                    animator.Play(idleHash, 0, 0f);
                FinishCast();
            }
            return;
        }

        if (!CastPressed()) return;
        bool useRupture = soul != null && soul.EquippedAbility == ruptureAbilityName;
        string reason = GetCastBlockReason(useRupture);
        if (reason != null)
        {
            Debug.LogWarning($"PlayerParalysisCast (F): {reason}", this);
            return;
        }

        castingRupture = useRupture;
        activeCastHash = useRupture ? ruptureHash : castHash;
        casting = true;
        released = false;
        enteredCastState = false;
        requestedAt = Time.time;
        direction = movement.FacingDirection;
        attackWasEnabled = attack != null && attack.enabled;
        dashWasEnabled = dash != null && dash.enabled;
        if (attack != null) attack.enabled = false;
        if (dash != null) dash.enabled = false;
        movement.enabled = false;
        if (body != null) body.linearVelocity = new Vector2(0f, body.linearVelocity.y);
        animator.Play(activeCastHash, 0, 0f);
    }

    private bool IsParalyzed => paralysis != null && paralysis.IsParalyzed;

    private string GetCastBlockReason(bool useRupture)
    {
        if (health == null) return "No se encontró Health en el protagonista.";
        if (health.IsDead) return "El protagonista está muerto.";
        if (IsParalyzed || (knockable != null && knockable.IsStunned))
            return "El protagonista está paralizado o aturdido.";
        if (soul == null || !soul.isActiveAndEnabled)
            return "Player Soul Absorption está desactivado o no está en este objeto.";
        if (soul.IsInteractionActive) return "La interacción con el alma sigue abierta.";
        if (soul.RemainingUses <= 0) return "El protagonista tiene 0 usos.";
        if (!useRupture && soul.EquippedAbility != abilityName)
            return $"La habilidad equipada '{soul.EquippedAbility}' no está configurada en este componente.";
        if (dash != null && dash.IsDashing) return "Espera a que termine el dash.";
        if (movement == null || !movement.isActiveAndEnabled)
            return "Player Movement está desactivado o no se encontró en el objeto con Health.";
        if (!movement.IsGrounded) return "Player Movement indica que el protagonista no está en el suelo.";
        if (!animator.isActiveAndEnabled || animator.runtimeAnimatorController == null)
            return "El Animator está desactivado o no tiene Controller.";
        if (!animator.HasState(0, idleHash)) return $"Idle State no existe: '{idleState}'.";
        if (!animator.HasState(0, useRupture ? ruptureHash : castHash))
            return $"No se encontró el estado '{(useRupture ? ruptureCastState : castState)}'.";
        if (animator.IsInTransition(0) || animator.GetCurrentAnimatorStateInfo(0).fullPathHash != idleHash)
            return $"El Animator debe estar en '{idleState}', sin transición activa.";
        if (useRupture)
        {
            if (rupturePrefab == null || ruptureOrigin == null)
                return "Asigna Rupture Prefab y Rupture Origin.";
            if (!rupturePrefab.enabled || !rupturePrefab.gameObject.activeSelf || !rupturePrefab.HasFrames)
                return "Activa Rupture Echo en el prefab y asigna sus 6 Frames.";
            return null;
        }
        // Un prefab de Project todavía no está activo en la jerarquía de la escena.
        if (wavePrefab == null) return "Asigna el prefab en Wave Prefab.";
        if (!wavePrefab.enabled || !wavePrefab.gameObject.activeSelf)
            return "Activa el GameObject y el componente Paralysis Wave del prefab.";
        if (waveSpawn == null) return "Asigna el objeto de salida en Wave Spawn.";
        return null;
    }

    // Animation Event en Player_ParalysisCast_06.
    public void ReleaseParalysisWave()
    {
        if (castingRupture || wavePrefab == null || waveSpawn == null || !SpendCast(abilityName))
            return;

        ParalysisWave wave = Instantiate(wavePrefab, waveSpawn.position, Quaternion.identity);
        wave.Initialize(direction, health);
    }

    // Animation Event en Player_RuptureEcho_05.
    public void ReleaseRuptureEcho()
    {
        if (!castingRupture || rupturePrefab == null || ruptureOrigin == null || !SpendCast(ruptureAbilityName))
            return;

        RuptureEcho echo = Instantiate(rupturePrefab, ruptureOrigin.position, Quaternion.identity);
        echo.Initialize(health);
    }

    private bool SpendCast(string expectedAbility)
    {
        if (!isActiveAndEnabled || !casting || released || Time.timeScale <= 0f ||
            health == null || health.IsDead || IsParalyzed ||
            (knockable != null && knockable.IsStunned) ||
            soul.EquippedAbility != expectedAbility || !soul.TrySpendAbilityUse())
            return false;

        released = true;
        return true;
    }

    private void FinishCast()
    {
        casting = false;
        if (dash != null) dash.enabled = dashWasEnabled;
        if (attack != null) attack.enabled = attackWasEnabled;
        if (movement != null) movement.enabled = true;
    }

    private void OnDisable()
    {
        if (casting && health != null && !health.IsDead && !IsParalyzed && Time.timeScale > 0f)
            FinishCast();
    }

    private static bool CastPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
            return Keyboard.current.fKey.wasPressedThisFrame;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.F);
#else
        return false;
#endif
    }
}
