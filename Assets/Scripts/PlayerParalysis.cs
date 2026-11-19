using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
[DefaultExecutionOrder(1000)]
public class PlayerParalysis : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerMovement movement;
    [SerializeField] private PlayerAttack attack;
    [SerializeField] private PlayerDash dash;
    [SerializeField] private Animator animator;
    [Tooltip("Un hijo vacio dedicado al temblor. No asignar el Player ni un objeto animado por curvas Transform.")]
    [SerializeField] private Transform shakePivot;
    [Tooltip("Opcional: scripts de habilidades que tambien deban bloquearse.")]
    [SerializeField] private MonoBehaviour[] additionalControls;

    [Header("Shake")]
    [SerializeField, Min(0f)] private float shakeAmplitude = 0.035f;
    [SerializeField, Min(0f)] private float shakeFrequency = 25f;

    public bool IsParalyzed { get; private set; }

    private Rigidbody2D rb;
    private Health health;
    private float endTime;
    private bool movementWasEnabled;
    private bool attackWasEnabled;
    private bool dashWasEnabled;
    private bool[] additionalWereEnabled;
    private float animatorSpeed;
    private Vector3 pivotPosition;
    private bool restoreAfterRespawn;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        health = GetComponent<Health>();
        if (movement == null) movement = GetComponent<PlayerMovement>();
        if (attack == null) attack = GetComponent<PlayerAttack>();
        if (dash == null) dash = GetComponent<PlayerDash>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
    }

    public void Apply(float duration)
    {
        if (!isActiveAndEnabled || duration <= 0f || (health != null && health.IsDead)) return;
        endTime = Mathf.Max(endTime, Time.time + duration);
        if (IsParalyzed) return;

        // Cancelar dash primero: su OnDisable restaura gravedad y movimiento.
        dashWasEnabled = dash != null && dash.enabled;
        if (dashWasEnabled) dash.enabled = false;
        // Capturar movimiento DESPUES de cancelar dash, para no dejarlo bloqueado.
        movementWasEnabled = movement != null && movement.enabled;
        attackWasEnabled = attack != null && attack.enabled;
        if (movement != null) movement.enabled = false;
        if (attack != null) attack.enabled = false;

        int count = additionalControls != null ? additionalControls.Length : 0;
        additionalWereEnabled = new bool[count];
        // Capturar todos antes de desactivarlos (sus OnDisable pueden interactuar).
        for (int i = 0; i < count; i++)
            additionalWereEnabled[i] = IsExtraControl(additionalControls[i]) && additionalControls[i].enabled;
        for (int i = 0; i < count; i++)
            if (IsExtraControl(additionalControls[i])) additionalControls[i].enabled = false;

        if (animator != null)
        {
            animatorSpeed = animator.speed;
            animator.speed = 0f;
        }
        if (shakePivot != null && shakePivot != transform)
            pivotPosition = shakePivot.localPosition;
        IsParalyzed = true;
        StopHorizontalMovement();
    }

    private bool IsExtraControl(MonoBehaviour control)
    {
        return control != null && control != this && control != movement
            && control != attack && control != dash && control != health;
    }

    private void Update()
    {
        if (restoreAfterRespawn && health != null && !health.IsDead)
        {
            restoreAfterRespawn = false;
            RestoreControls();
        }
        if (!IsParalyzed) return;
        if (Time.time >= endTime || (health != null && health.IsDead)) Release();
    }

    private void FixedUpdate()
    {
        if (IsParalyzed) StopHorizontalMovement();
    }

    private void StopHorizontalMovement()
    {
        // La gravedad y la caida siguen funcionando.
        rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
    }

    private void LateUpdate()
    {
        if (!IsParalyzed) return;
        if (dash != null) dash.enabled = false;
        if (movement != null) movement.enabled = false;
        if (attack != null) attack.enabled = false;
        if (additionalControls != null)
            foreach (MonoBehaviour control in additionalControls)
                if (IsExtraControl(control)) control.enabled = false;
        if (animator != null) animator.speed = 0f;

        if (shakePivot == null || shakePivot == transform) return;
        float phase = Time.time * shakeFrequency * Mathf.PI * 2f;
        Vector3 offset = new Vector3(Mathf.Sin(phase), Mathf.Cos(phase * 1.37f) * 0.5f, 0f) * shakeAmplitude;
        shakePivot.localPosition = pivotPosition + offset;
    }

    private void Release()
    {
        if (!IsParalyzed) return;
        IsParalyzed = false;
        endTime = 0f;
        if (shakePivot != null && shakePivot != transform) shakePivot.localPosition = pivotPosition;
        if (animator != null) animator.speed = animatorSpeed;
        // No reactivar controles si el jugador murio durante la paralisis.
        restoreAfterRespawn = health != null && health.IsDead;
        if (!restoreAfterRespawn) RestoreControls();
    }

    private void RestoreControls()
    {
        // Restaurar primero habilidades/dash y al final el estado de movimiento.
        if (additionalControls != null && additionalWereEnabled != null)
            for (int i = 0; i < Mathf.Min(additionalControls.Length, additionalWereEnabled.Length); i++)
                if (IsExtraControl(additionalControls[i])) additionalControls[i].enabled = additionalWereEnabled[i];
        if (dash != null) dash.enabled = dashWasEnabled;
        if (attack != null) attack.enabled = attackWasEnabled;
        if (movement != null) movement.enabled = movementWasEnabled;
    }

    private void OnDisable() { Release(); }
}
