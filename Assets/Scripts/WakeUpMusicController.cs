
using System.Collections;
using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class WakeUpMusicController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Animator animator;

    [Header("Animation States")]
    [SerializeField] private string wakeUpState = "Player_WakeUp";
    [SerializeField] private string idleState = "MVP_Idle";

    [Header("Music Settings")]
    [SerializeField] private float fadeOutDuration = 2f;

    private AudioSource music;

    private void Awake()
    {
        music = GetComponent<AudioSource>();
    }

    private IEnumerator Start()
    {
        if (animator == null)
        {
            Debug.LogWarning(
                "WakeUpMusicController: Animator missing.",
                this
            );
            yield break;
        }

        // Wait until the wake-up animation starts.
        while (!animator.GetCurrentAnimatorStateInfo(0)
                   .IsName(wakeUpState))
        {
            yield return null;
        }

        // Wait until the character reaches Idle.
        while (!animator.GetCurrentAnimatorStateInfo(0)
                   .IsName(idleState) ||
               animator.IsInTransition(0))
        {
            yield return null;
        }

        // Fade out smoothly.
        float originalVolume = music.volume;
        float elapsed = 0f;

        while (elapsed < fadeOutDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            float progress = Mathf.Clamp01(
                elapsed / Mathf.Max(0.01f, fadeOutDuration)
            );

            music.volume = Mathf.Lerp(
                originalVolume, 0f, progress
            );

            yield return null;
        }

        music.Stop();
        music.volume = originalVolume;
    }
}
