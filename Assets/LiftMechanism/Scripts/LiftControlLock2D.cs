using UnityEngine;

// Shared by the minigame and the lift. Does not depend on PlayerMovement.cs.
public sealed class LiftControlLock2D : MonoBehaviour
{
    [SerializeField] private Rigidbody2D player;
    [Tooltip("Movement, attack, dash and interaction scripts. Do not include Health, Animator, or these lift scripts.")]
    [SerializeField] private MonoBehaviour[] controlsToDisable;
    [SerializeField] private Animator playerAnimator;

    private bool[] previousStates;
    private Object owner;
    private RigidbodyType2D previousBodyType;
    private float previousGravity;
    private bool held;
    public bool IsHeld => held;

    public bool TryAcquire(Object requester)
    {
        if (held || player == null || requester == null || !player.simulated)
            return false;
        owner = requester;
        held = true;
        previousBodyType = player.bodyType;
        previousGravity = player.gravityScale;
        previousStates = new bool[controlsToDisable == null ? 0 : controlsToDisable.Length];
        for (int i = 0; i < previousStates.Length; i++)
        {
            MonoBehaviour control = controlsToDisable[i];
            if (control == null || control == this || control is MechanismLift2D ||
                control is LiftLeverMinigame)
                continue;
            previousStates[i] = control.enabled;
            control.enabled = false;
        }
        player.linearVelocity = Vector2.zero;
        player.angularVelocity = 0f;
        player.bodyType = RigidbodyType2D.Kinematic;
        player.gravityScale = 0f;
        if (playerAnimator != null)
        {
            foreach (AnimatorControllerParameter parameter in playerAnimator.parameters)
            {
                if (parameter.type == AnimatorControllerParameterType.Bool &&
                    (parameter.name == "Walking" || parameter.name == "MVP_Running"))
                    playerAnimator.SetBool(parameter.nameHash, false);
            }
        }
        return true;
    }

    public void Release(Object requester)
    {
        if (!held || owner != requester) return;
        Restore();
    }

    private void Restore()
    {
        if (player != null)
        {
            player.bodyType = previousBodyType;
            player.gravityScale = previousGravity;
            player.linearVelocity = Vector2.zero;
            player.angularVelocity = 0f;
        }
        if (controlsToDisable != null && previousStates != null)
        {
            for (int i = 0; i < previousStates.Length && i < controlsToDisable.Length; i++)
            {
                MonoBehaviour control = controlsToDisable[i];
                if (control != null && control != this && !(control is MechanismLift2D) &&
                    !(control is LiftLeverMinigame))
                    control.enabled = previousStates[i];
            }
        }
        held = false;
        owner = null;
    }

    private void OnDisable() { if (held) Restore(); }
}
