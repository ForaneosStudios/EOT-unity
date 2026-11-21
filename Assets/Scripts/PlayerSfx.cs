using System.Collections.Generic;
using UnityEngine;

public class PlayerSfx : MonoBehaviour
{
    [SerializeField] private AudioSource source;
    [SerializeField, Min(0f)] private float sameClipMinimumInterval = 0.12f;
    [SerializeField, Range(2, 12)] private int maximumVoices = 6;
    private readonly Dictionary<AudioClip, float> nextAllowed = new Dictionary<AudioClip, float>();
    private AudioSource[] voices;
    private float[] started;

    private void Awake()
    {
        if (source == null) source = GetComponent<AudioSource>();
        if (source == null)
        {
            GameObject channel = new GameObject("PlayerSfxChannel");
            channel.transform.SetParent(transform, false);
            source = channel.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
        }
        voices = new AudioSource[Mathf.Clamp(maximumVoices, 2, 12)];
        started = new float[voices.Length];
        voices[0] = source;
        for (int i = 1; i < voices.Length; i++)
        {
            GameObject channel = new GameObject("PlayerSfxVoice" + i);
            channel.transform.SetParent(source.transform, false);
            voices[i] = channel.AddComponent<AudioSource>();
        }
    }

    // Animation Events retain the same public signature and clip references.
    public void PlayClip(AudioClip clip)
    {
        if (clip == null || !isActiveAndEnabled || source == null || !source.isActiveAndEnabled)
            return;
        float now = Time.unscaledTime;
        if (nextAllowed.TryGetValue(clip, out float nextTime) && now < nextTime) return;
        nextAllowed[clip] = now + sameClipMinimumInterval;
        int selected = -1;
        for (int i = 0; i < voices.Length; i++)
            if (!voices[i].isPlaying) { selected = i; break; }
        if (selected < 0)
        {
            selected = 0;
            for (int i = 1; i < voices.Length; i++)
                if (started[i] < started[selected]) selected = i;
        }
        AudioSource voice = voices[selected];
        voice.Stop();
        if (voice != source)
        {
            voice.outputAudioMixerGroup = source.outputAudioMixerGroup;
            voice.volume = source.volume;
            voice.pitch = source.pitch;
            voice.mute = source.mute;
            voice.priority = source.priority;
            voice.spatialBlend = source.spatialBlend;
            voice.ignoreListenerPause = source.ignoreListenerPause;
            voice.ignoreListenerVolume = source.ignoreListenerVolume;
            voice.rolloffMode = source.rolloffMode;
            voice.minDistance = source.minDistance;
            voice.maxDistance = source.maxDistance;
        }
        voice.playOnAwake = false;
        voice.loop = false;
        voice.clip = clip;
        started[selected] = now;
        voice.Play();
    }

    private void OnDisable()
    {
        nextAllowed.Clear();
        if (voices != null)
            foreach (AudioSource voice in voices)
                if (voice != null) voice.Stop();
    }

    private void OnDestroy()
    {
        if (voices == null) return;
        for (int i = 1; i < voices.Length; i++)
            if (voices[i] != null) Destroy(voices[i].gameObject);
    }
}
