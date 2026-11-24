using System.Collections.Generic;
using UnityEngine;

// Dedicated source: never use the Watcher's one-shot effect source here.
[DisallowMultipleComponent, RequireComponent(typeof(AudioSource))]
public sealed class WatcherZoneMusic2D : MonoBehaviour
{
    public InfernalGazeZone2D watcher;
    public AudioClip zoneMusic;
    [Tooltip("Only background music sources. Do not include ambience, footsteps or Watcher SFX.")]
    public AudioSource[] normalMusicSources;
    [Range(0f, 1f)] public float musicVolume = .45f;
    [Min(.05f)] public float fadeSeconds = .8f;
    private AudioSource voice;
    private float mix;
    private bool managing;
    private sealed class SourceState
    {
        public AudioSource source;
        public float volume;
        public bool wasPlaying, pausedByUs;
    }
    private readonly List<SourceState> sources = new List<SourceState>();
    private void Awake()
    {
        voice = GetComponent<AudioSource>();
        voice.playOnAwake = false; voice.Stop(); voice.loop = true; voice.spatialBlend = 0f;
    }
    private void Update()
    {
        if (Time.timeScale <= 0f) return;
        bool inside = ShouldPlay();
        if (inside && !managing) BeginMusic();
        if (!managing) return;
        mix = Mathf.MoveTowards(mix, inside ? 1f : 0f, Time.unscaledDeltaTime / Mathf.Max(.05f, fadeSeconds));
        voice.volume = Mathf.Clamp01(musicVolume) * mix;
        foreach (var state in sources)
        {
            if (state.source == null) continue;
            if (mix < 1f && state.pausedByUs)
            { state.source.UnPause(); state.pausedByUs = false; }
            state.source.volume = state.volume * (1f - mix);
            if (mix >= 1f && state.wasPlaying && state.source.isPlaying)
            { state.source.Pause(); state.pausedByUs = true; }
        }
        if (!inside && mix <= 0f) RestoreMusic();
    }
    private bool ShouldPlay()
    {
        if (watcher == null || !watcher.isActiveAndEnabled || watcher.player == null || zoneMusic == null
            || watcher.playerHealth == null || watcher.playerHealth.IsDead) return false;
        Vector3 local = watcher.transform.InverseTransformPoint(watcher.player.position);
        return local.x >= 0f && local.x <= watcher.length && local.y > -6f && local.y < 28f;
    }
    private void BeginMusic()
    {
        sources.Clear();
        if (normalMusicSources != null) foreach (var source in normalMusicSources)
        {
            if (source == null || source == voice) continue;
            bool duplicate = false;
            foreach (var state in sources) if (state.source == source) { duplicate = true; break; }
            if (duplicate) continue;
            sources.Add(new SourceState { source = source, volume = source.volume, wasPlaying = source.isPlaying });
        }
        voice.clip = zoneMusic; voice.loop = true; voice.volume = 0f;
        // Inherit the music mixer bus; no SFX routing is changed.
        if (sources.Count > 0) voice.outputAudioMixerGroup = sources[0].source.outputAudioMixerGroup;
        managing = true; mix = 0f; voice.Play();
    }
    private void RestoreMusic()
    {
        if (voice != null) voice.Stop();
        foreach (var state in sources)
        {
            if (state.source == null) continue;
            state.source.volume = state.volume;
            if (state.pausedByUs) state.source.UnPause();
        }
        sources.Clear(); managing = false; mix = 0f;
    }
    private void OnDisable() { RestoreMusic(); }
    private void OnDestroy() { RestoreMusic(); }
}
