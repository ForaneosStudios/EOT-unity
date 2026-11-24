
using System.Collections;
using TMPro;
using UnityEngine;

public class AnimationDialogueTrigger : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Animator animator;
    [SerializeField] private CanvasGroup dialoguePanel;
    [SerializeField] private TMP_Text dialogueText;

    [Header("Dialogue")]
    [TextArea(3, 6)]
    [SerializeField] private string message =
        "Me arrebataron la corona... pero no pudieron " +
        "extinguir mi alma. Volvere por todo lo que " +
        "me quitaron. Y cada traidor pagara.";

    [Header("Timing")]
    [SerializeField] private float letterDelay = 0.035f;
    [SerializeField] private float holdDuration = 1.5f;
    [SerializeField] private float fadeDuration = 0.3f;
    [SerializeField] private bool pauseAnimation = true;

    private Coroutine dialogueRoutine;
    private float savedAnimatorSpeed;
    private bool animatorPaused;
    private PauseMenuController pauseMenu;
    private float presentationAlpha;
    private bool IsSuspended => !isActiveAndEnabled || Time.timeScale <= 0f ||
        (pauseMenu != null && pauseMenu.IsPaused);

    private void Awake()
    {
        if (animator == null)
            animator = GetComponent<Animator>();
        pauseMenu = FindFirstObjectByType<PauseMenuController>();

        if (dialoguePanel != null)
        {
            dialoguePanel.alpha = 0f;
            dialoguePanel.interactable = false;
            dialoguePanel.blocksRaycasts = false;
        }

        if (dialogueText != null)
            dialogueText.text = "";
    }

    // Called from the Animation Event.
    public void ShowDialogue()
    {
        if (dialogueRoutine != null)
            return;

        if (dialoguePanel == null || dialogueText == null)
        {
            Debug.LogError(
                "AnimationDialogueTrigger: Missing UI references.",
                this
            );
            return;
        }

        dialogueRoutine = StartCoroutine(PlayDialogue());
    }

    private IEnumerator PlayDialogue()
    {
        if (pauseAnimation && animator != null)
        {
            savedAnimatorSpeed = animator.speed;
            animator.speed = 0f;
            animatorPaused = true;
        }

        dialogueText.text = message;
        dialogueText.maxVisibleCharacters = 0;
        dialogueText.ForceMeshUpdate();

        int totalCharacters =
            dialogueText.textInfo.characterCount;

        yield return FadePanel(0f, 1f);

        for (int i = 1; i <= totalCharacters; i++)
        {
            while (IsSuspended) { ApplyVisibility(); yield return null; }
            dialogueText.maxVisibleCharacters = i;

            yield return WaitWhilePlaying(Mathf.Max(0.001f, letterDelay));
        }

        yield return WaitWhilePlaying(Mathf.Max(0f, holdDuration));

        yield return FadePanel(1f, 0f);

        ResumeAnimation();
        dialogueRoutine = null;
    }

    private IEnumerator FadePanel(float from, float to)
    {
        float duration = Mathf.Max(
            0.01f, fadeDuration
        );

        float elapsed = 0f;

        while (elapsed < duration)
        {
            if (IsSuspended) { ApplyVisibility(); yield return null; continue; }
            elapsed += Time.unscaledDeltaTime;

            presentationAlpha = Mathf.Lerp(
                from,
                to,
                Mathf.Clamp01(elapsed / duration)
            );

            ApplyVisibility();
            yield return null;
        }

        while (IsSuspended) { ApplyVisibility(); yield return null; }
        presentationAlpha = to;
        ApplyVisibility();
    }

    private void ResumeAnimation()
    {
        if (!animatorPaused)
            return;

        if (animator != null)
            animator.speed = savedAnimatorSpeed;

        animatorPaused = false;
    }

    // Every phase, including letter delay and hold, suspends with the pause menu.
    private IEnumerator WaitWhilePlaying(float seconds)
    {
        float elapsed = 0f;
        while (elapsed < seconds || IsSuspended)
        {
            if (!IsSuspended) elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
    }

    private void LateUpdate() { ApplyVisibility(); }
    private void ApplyVisibility()
    {
        if (dialoguePanel != null)
            dialoguePanel.alpha = IsSuspended ? 0f : presentationAlpha;
    }
    private void CancelPlayback()
    {
        if (dialogueRoutine != null) StopCoroutine(dialogueRoutine);
        dialogueRoutine = null; presentationAlpha = 0f;
        ResumeAnimation();
        if (dialoguePanel != null) dialoguePanel.alpha = 0f;
    }
    private void OnDisable()
    {
        if (dialoguePanel != null) dialoguePanel.alpha = 0f;
        // If a pause setup disables this component, retain the coroutine position.
        // Disabling a Behaviour does not stop its coroutines; IsSuspended guards them.
        if (Application.isPlaying && gameObject.activeInHierarchy && dialogueRoutine != null) return;
        CancelPlayback();
    }
    private void OnDestroy() { CancelPlayback(); }
}
