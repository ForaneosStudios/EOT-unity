using System.Collections.Generic;
using UnityEngine;

// Shared by the lever minigame and lift. Existing serialized references are kept.
[DefaultExecutionOrder(20000)]
public sealed class LiftControlLock2D : MonoBehaviour
{
    [SerializeField] private Rigidbody2D player;
    [Tooltip("Movement, attack, dash and interaction scripts. Exclude Health, PlayerRespawn, Animator and lift scripts.")]
    [SerializeField] private MonoBehaviour[] controlsToDisable;
    [SerializeField] private Animator playerAnimator;
    [Header("Passenger Rest Pose")]
    [SerializeField] private string idleState = "Base Layer.MVP_Idle";
    [SerializeField] private bool holdRestPose = true;
    [SerializeField] private SpriteRenderer restRenderer;
    [SerializeField] private Sprite restSprite;
    private bool previousAnimatorEnabled;
    private readonly List<MonoBehaviour> remembered = new List<MonoBehaviour>();
    private readonly List<bool> previousStates = new List<bool>();
    private Object owner;
    private RigidbodyType2D previousBodyType;
    private float previousGravity, previousAnimatorSpeed;
    private bool held, poseHeld;
    private Health health;
    public bool IsHeld => held;

    private void OnEnable()
    {
        if (player != null) health = player.GetComponent<Health>();
        if (health != null) health.OnHealthChanged += HealthChanged;
    }
    private void HealthChanged(int current, int maximum)
    {
        // Release BEFORE OnDeath so PlayerRespawn can capture and lock controls.
        if (current <= 0 && held) Restore();
    }
    private void Remember(MonoBehaviour control)
    {
        if (control == null || remembered.Contains(control) || control == this || control is Health
            || control is PlayerRespawn || control is MechanismLift2D || control is LiftLeverMinigame) return;
        remembered.Add(control); previousStates.Add(control.enabled); control.enabled = false;
    }
    public bool TryAcquire(Object requester)
    {
        if (held || player == null || requester == null || !player.simulated || (health != null && health.IsDead)) return false;
        owner = requester; held = true;
        previousBodyType = player.bodyType; previousGravity = player.gravityScale;
        remembered.Clear(); previousStates.Clear();
        if (controlsToDisable != null)
        {
            // Ability cancellation can enable movement again; snapshot it last.
            foreach (var control in controlsToDisable) if (!(control is PlayerMovement)) Remember(control);
            foreach (var control in controlsToDisable) if (control is PlayerMovement) Remember(control);
        }
        // Discover primary controls too, even if the old Inspector list was incomplete.
        var movement = player.GetComponent<PlayerMovement>();
        foreach (var component in player.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (component == null || component == movement) continue;
            string name = component.GetType().Name;
            if (name == "PlayerDash" || name == "PlayerAttack" || name == "PlayerDownStrike2D") Remember(component);
        }
        Remember(movement);
        // These helpers also write animation parameters/states independently.
        foreach (var helper in player.GetComponentsInChildren<PlayerJumpAnimator>(true)) Remember(helper);
        foreach (var helper in player.GetComponentsInChildren<PlayerLocomotionContinuity>(true)) Remember(helper);
        player.linearVelocity = Vector2.zero; player.angularVelocity = 0f;
        player.bodyType = RigidbodyType2D.Kinematic; player.gravityScale = 0f;
        SetRestPose();
        return true;
    }
    private void SetRestPose()
    {
        poseHeld = false;
        if (playerAnimator == null || !playerAnimator.isActiveAndEnabled || playerAnimator.runtimeAnimatorController == null) return;
        foreach (var parameter in playerAnimator.parameters)
        {
            if (parameter.type == AnimatorControllerParameterType.Trigger) playerAnimator.ResetTrigger(parameter.nameHash);
            else if (parameter.type == AnimatorControllerParameterType.Bool)
            {
                if (parameter.name == "Walking" || parameter.name == "MVP_Running" || parameter.name == "IsJumping")
                    playerAnimator.SetBool(parameter.nameHash, false);
                else if (parameter.name == "IsGrounded") playerAnimator.SetBool(parameter.nameHash, true);
            }
            else if (parameter.type == AnimatorControllerParameterType.Float &&
                (parameter.name == "Speed" || parameter.name == "VerticalSpeed" || parameter.name == "VelocityY"))
                playerAnimator.SetFloat(parameter.nameHash, 0f);
        }
        if (!holdRestPose) return;
        int state = Animator.StringToHash(idleState);
        if (!playerAnimator.HasState(0, state))
        {
            state = Animator.StringToHash("Base Layer.Idle");
            if (!playerAnimator.HasState(0, state))
            { Debug.LogWarning("LiftControlLock2D: assign the Player's layer-0 idle state in Idle State.", this); return; }
        }
        previousAnimatorSpeed = playerAnimator.speed;
        previousAnimatorEnabled = playerAnimator.enabled;
        playerAnimator.Play(state, 0, 0f);
        playerAnimator.Update(0f);
        // The Tool resolves this sprite from the ACTUAL idle state's clip,
        // including controller overrides; generic imported clip names are valid.
        if (restRenderer != null && restSprite != null)
        {
            playerAnimator.enabled = false;
            restRenderer.sprite = restSprite;
        }
        else
        {
            playerAnimator.speed = 0f;
            Debug.LogWarning("LiftControlLock2D: apply FIX PLAYER REST POSE ONLY to assign the idle sprite.", this);
        }
        poseHeld = true;
    }
    private void LateUpdate()
    {
        if (held && poseHeld && restRenderer != null && restSprite != null)
            restRenderer.sprite = restSprite;
    }
    public void Release(Object requester) { if (held && owner == requester) Restore(); }
    private void Restore()
    {
        if (poseHeld && playerAnimator != null)
        {
            playerAnimator.speed = previousAnimatorSpeed;
            playerAnimator.enabled = previousAnimatorEnabled;
        }
        poseHeld = false;
        if (player != null)
        {
            player.bodyType = previousBodyType; player.gravityScale = previousGravity;
            player.linearVelocity = Vector2.zero; player.angularVelocity = 0f;
        }
        for (int index = 0; index < remembered.Count; index++)
            if (remembered[index] != null) remembered[index].enabled = previousStates[index];
        remembered.Clear(); previousStates.Clear(); held = false; owner = null;
    }
    private void OnDisable()
    {
        if (health != null) health.OnHealthChanged -= HealthChanged;
        if (held) Restore();
    }
}
