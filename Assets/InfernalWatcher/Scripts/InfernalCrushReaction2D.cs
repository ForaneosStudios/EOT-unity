using UnityEngine;

// A visual-only anticipation, reusing the heavy attack's raised-weapon frames.
// It never plays attack Animation Events or changes the player's Animator asset.
[DisallowMultipleComponent]
public sealed class InfernalCrushReaction2D : MonoBehaviour
{
    public Animator playerAnimator;
    public SpriteRenderer playerSprite;
    public Sprite[] guardFrames;
    [Min(.02f)] public float raiseSeconds = .12f;
    [Range(0f, 12f)] public float leanBackDegrees = 5f;
    private bool playing, animatorWasEnabled;
    private float elapsed;
    private Sprite previousSprite;
    private Quaternion previousRotation;
    private Transform drawing;
    public void BeginReaction()
    {
        if (!isActiveAndEnabled || playing || playerSprite == null || guardFrames == null || guardFrames.Length == 0) return;
        bool any = false; foreach (var f in guardFrames) if (f != null) { any = true; break; }
        if (!any) return;
        playing = true; elapsed = 0f;
        drawing = playerSprite.transform;
        previousSprite = playerSprite.sprite; previousRotation = drawing.localRotation;
        animatorWasEnabled = playerAnimator != null && playerAnimator.enabled;
        if (playerAnimator != null) playerAnimator.enabled = false;
        Draw();
    }
    private void LateUpdate()
    {
        if (!playing || Time.timeScale <= 0f) return;
        elapsed += Time.deltaTime; Draw();
    }
    private void Draw()
    {
        if (playerSprite == null || drawing == null) { EndReaction(); return; }
        float t = Mathf.Clamp01(elapsed / Mathf.Max(.02f, raiseSeconds));
        int index = Mathf.Min(guardFrames.Length - 1, Mathf.FloorToInt(t * guardFrames.Length));
        if (guardFrames[index] != null) playerSprite.sprite = guardFrames[index];
        // Small whole-sprite anticipation; this is not a newly drawn head turn.
        float sign = playerSprite.flipX ? -1f : 1f;
        drawing.localRotation = previousRotation * Quaternion.Euler(0f, 0f, leanBackDegrees * sign * Mathf.SmoothStep(0f, 1f, t));
    }
    public void EndReaction()
    {
        if (!playing) return;
        playing = false;
        if (drawing != null) drawing.localRotation = previousRotation;
        if (playerSprite != null) playerSprite.sprite = previousSprite;
        if (playerAnimator != null) playerAnimator.enabled = animatorWasEnabled;
    }
    private void OnDisable() { EndReaction(); }
}
