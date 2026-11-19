using System.Collections;
using UnityEngine;

public class PlayerWakeUpController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Animator animator;
    [SerializeField] private LevelAudio levelAudio;
    [SerializeField] private MonoBehaviour[] controlsToDisable;

    [Header("Animation States")]
    [SerializeField] private string wakeUpState = "Player_WakeUp";
    [SerializeField] private string idleState = "MVP_Idle";

    private bool controlsLocked;

    private void Awake()
    {
        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        LockControls();
    }

    private void LockControls()
    {
        controlsLocked = true;

        foreach (MonoBehaviour control in controlsToDisable)
        {
            if (control != null && control != this)
                control.enabled = false;
        }
    }

    private void UnlockControls()
    {
        if (!controlsLocked)
            return;

        controlsLocked = false;

        foreach (MonoBehaviour control in controlsToDisable)
        {
            if (control != null && control != this)
                control.enabled = true;
        }

        Debug.Log("Wake up finished. Player controls enabled.");
    }

    private IEnumerator Start()
    {
        if (animator == null)
        {
            Debug.LogError(
                "PlayerWakeUpController: Animator is missing.",
                this
            );

            UnlockControls();
            yield break;
        }

        // Wait for the Animator to enter the wake-up state.
        float startTime = Time.time;
        bool wakeUpStarted = false;

        while (Time.time - startTime < 2f)
        {
            AnimatorStateInfo state =
                animator.GetCurrentAnimatorStateInfo(0);

            if (state.IsName(wakeUpState))
            {
                wakeUpStarted = true;
                break;
            }

            yield return null;
        }

        if (!wakeUpStarted)
        {
            Debug.LogError(
                "Wake-up animation did not start. " +
                "Check the Animator default state.",
                this
            );

            UnlockControls();
            yield break;
        }

        // Keep controls locked until the transition to Idle finishes.
        float waitStart = Time.time;

        while (true)
        {
            AnimatorStateInfo state =
                animator.GetCurrentAnimatorStateInfo(0);

            if (state.IsName(idleState) &&
                !animator.IsInTransition(0))
            {
                break;
            }

            if (Time.time - waitStart > 20f)
            {
                Debug.LogError(
                    "Wake-up animation did not reach Idle. " +
                    "Check the Animator transition.",
                    this
                );

                UnlockControls();
                yield break;
            }

            yield return null;
        }

        UnlockControls();

        if (levelAudio != null)
            levelAudio.StartLevelAudio();
    }
}