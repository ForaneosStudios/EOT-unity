using UnityEngine;

// Preserve cycle progress only when changing directly between walk and run.
// Idle, combat, jumping, dash, cutscenes and death keep their normal timing.
[DisallowMultipleComponent]
[RequireComponent(typeof(Animator))]
public sealed class PlayerLocomotionContinuity : MonoBehaviour
{
    private Animator animator;
    private int previousState;
    private float previousProgress;
    private bool previousWasLocomotion;
    private static readonly int Walk = Animator.StringToHash("Walking");
    private static readonly int Run = Animator.StringToHash("MVP_Running");

    private void Awake() { animator = GetComponent<Animator>(); }
    private void OnEnable() { previousWasLocomotion = false; }
    private void OnDisable() { previousWasLocomotion = false; }

    private void LateUpdate()
    {
        if (animator == null || !animator.isActiveAndEnabled
            || animator.runtimeAnimatorController == null || Time.timeScale <= 0f)
        { previousWasLocomotion = false; return; }
        AnimatorStateInfo current = animator.GetCurrentAnimatorStateInfo(0);
        bool locomotion = current.shortNameHash == Walk || current.shortNameHash == Run;
        float progress = current.normalizedTime;
        if (!animator.IsInTransition(0) && locomotion && previousWasLocomotion
            && previousState != current.fullPathHash)
        {
            // Apply once at the change of state, never restart the clip per frame.
            progress = Mathf.Repeat(previousProgress, 1f);
            animator.Play(current.fullPathHash, 0, progress);
            animator.Update(0f); // Apply the retained pose before rendering this frame.
        }
        previousState = current.fullPathHash;
        previousProgress = progress;
        previousWasLocomotion = locomotion && !animator.IsInTransition(0);
    }
}
