using System.Collections;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;

public sealed class ColiseumExitDoor2D : MonoBehaviour
{
    public PrisonColiseum2D arena;
    public Transform destination;
    public TMP_Text hint;
    public float fadeOutSeconds = .65f, blackHoldSeconds = .2f, fadeInSeconds = .85f;
    private static bool busy;
    private bool ownsTravel;
    private Coroutine routine;
    private void OnEnable() { if (arena != null && arena.playerHealth != null) arena.playerHealth.OnDeath += Cancel; }
    private void Update()
    {
        bool canUse = arena != null && arena.player != null && arena.playerHealth != null && !arena.playerHealth.IsDead && arena.IsCleared && !busy && destination != null && Time.timeScale > 0f;
        if (canUse)
        {
            Vector3 p = transform.InverseTransformPoint(arena.player.position);
            canUse = Mathf.Abs(p.x) < 2f && Mathf.Abs(p.y) < 3f;
        }
        if (hint != null) hint.gameObject.SetActive(canUse);
        if (canUse && ColiseumPresentation2D.PressedE()) routine = StartCoroutine(Travel());
    }
    private IEnumerator Travel()
    {
        busy = ownsTravel = true;
        arena.playerLock.Acquire();
        var fade = arena.ui.Fade;
        if (hint != null) hint.gameObject.SetActive(false);
        yield return Fade(fade, 0f, 1f, fadeOutSeconds);
        if (arena.playerHealth.IsDead) { Cancel(); yield break; }
        Vector3 old = arena.player.transform.position;
        Vector3 target = destination.position;
        target.z = old.z;
        arena.player.position = target; arena.player.transform.position = target;
        arena.player.linearVelocity = Vector2.zero;
        foreach (var camera in FindObjectsByType<CinemachineCamera>(FindObjectsSortMode.None))
            camera.OnTargetObjectWarped(arena.player.transform, target - old);
        yield return new WaitForFixedUpdate(); yield return null;
        yield return new WaitForSecondsRealtime(Mathf.Max(0f, blackHoldSeconds));
        yield return Fade(fade, 1f, 0f, fadeInSeconds);
        arena.playerLock.Release(); busy = ownsTravel = false; routine = null;
    }
    private static IEnumerator Fade(CanvasGroup canvas, float from, float to, float duration)
    {
        if (canvas == null) yield break;
        float time = 0f; canvas.alpha = from;
        while (time < Mathf.Max(.01f, duration))
        { time += Time.unscaledDeltaTime; canvas.alpha = Mathf.SmoothStep(from, to, Mathf.Clamp01(time / Mathf.Max(.01f, duration))); yield return null; }
        canvas.alpha = to;
    }
    private void Cancel()
    {
        if (!ownsTravel) return;
        if (routine != null) StopCoroutine(routine); routine = null;
        if (arena != null)
        {
            if (arena.ui != null && arena.ui.Fade != null) arena.ui.Fade.alpha = 0f;
            if (arena.playerLock != null) arena.playerLock.Release();
        }
        ownsTravel = busy = false;
    }
    private void OnDisable()
    {
        if (arena != null && arena.playerHealth != null) arena.playerHealth.OnDeath -= Cancel;
        Cancel(); if (hint != null) hint.gameObject.SetActive(false);
    }
}
