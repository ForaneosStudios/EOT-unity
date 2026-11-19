using System.Collections.Generic;
using UnityEngine;

public class PlayerSfx : MonoBehaviour
{
    [SerializeField] private AudioSource source;

    [Header("Duplicate Protection")]
    [SerializeField, Min(0f)]
    private float sameClipMinimumInterval = 0.12f;

    private readonly Dictionary<AudioClip, float> nextAllowed =
        new Dictionary<AudioClip, float>();

    private bool warnedMissingSource;

    private void Awake()
    {
        if (source == null)
            source = GetComponent<AudioSource>();
    }

    public void PlayClip(AudioClip clip)
    {
        if (clip == null)
            return;

        if (source == null)
        {
            if (!warnedMissingSource)
            {
                Debug.LogWarning(
                    "PlayerSfx: asigna Source en el Inspector.",
                    this
                );

                warnedMissingSource = true;
            }

            return;
        }

        if (!source.isActiveAndEnabled)
            return;

        float now = Time.unscaledTime;

        // Limitar únicamente repeticiones del MISMO clip.
        // Un sonido distinto puede reproducirse simultáneamente.
        if (nextAllowed.TryGetValue(clip, out float nextTime) &&
            now < nextTime)
        {
            return;
        }

        nextAllowed[clip] =
            now + sameClipMinimumInterval;

        source.PlayOneShot(clip);
    }

    [ContextMenu("Debug/Log Audio State")]
    private void LogAudioState()
    {
        if (source == null)
        {
            Debug.LogWarning(
                "PlayerSfx: Source no está asignado.",
                this
            );
            return;
        }

        string mixer = source.outputAudioMixerGroup != null
            ? source.outputAudioMixerGroup.name
            : "None";

        Debug.Log(
            "[PlayerSfx] " +
            "ObjectActive=" + source.gameObject.activeInHierarchy +
            " | SourceEnabled=" + source.enabled +
            " | Mute=" + source.mute +
            " | Volume=" + source.volume +
            " | IsPlaying=" + source.isPlaying +
            " | IsVirtual=" + source.isVirtual +
            " | Priority=" + source.priority +
            " | SpatialBlend=" + source.spatialBlend +
            " | ListenerPause=" + AudioListener.pause +
            " | ListenerVolume=" + AudioListener.volume +
            " | Mixer=" + mixer,
            this
        );
    }

    private void OnDisable()
    {
        nextAllowed.Clear();
    }
}