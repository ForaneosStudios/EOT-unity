using UnityEngine;

public sealed class ColiseumAudio2D : MonoBehaviour
{
    public PrisonColiseum2D arena;
    public AudioClip gateClose, gateOpen, spawnWarning, jailerStinger, escapeFootsteps, lastSeconds;
    [Range(0f, 1f)] public float volume = .55f;
    [Header("Combat Music")]
    [Tooltip("The existing AudioSource that plays the normal level music. This source is paused during combat and resumed afterward.")]
    public AudioSource normalMusicSource;
    [Tooltip("Drop your action music AudioClip here. No clip leaves the existing music behavior unchanged.")]
    public AudioClip combatTrack;
    [Range(0f, 1f)] public float combatVolume = .65f;
    private AudioSource effects, steps, actionMusic, pausedNormal;
    private AudioClip pausedNormalClip;
    private bool musicActive, normalWasPlaying;
    private int previousSecond = -1;
    private bool paused;
    private void EnsureSources()
    {
        if (effects == null) { effects = gameObject.AddComponent<AudioSource>(); effects.playOnAwake = false; effects.spatialBlend = 0f; effects.priority = 64; }
        if (steps == null) { steps = gameObject.AddComponent<AudioSource>(); steps.playOnAwake = false; steps.spatialBlend = 0f; steps.loop = true; steps.priority = 70; }
    }
    private void Play(AudioClip clip)
    { if (clip == null || !isActiveAndEnabled) return; EnsureSources(); effects.PlayOneShot(clip, volume); }
    public void Gates(bool closed) { Play(closed ? gateClose : gateOpen); }
    public void Spawn() { Play(spawnWarning); }
    public void Jailer() { Play(jailerStinger); }
    public void BeginEscape()
    { EnsureSources(); if (escapeFootsteps != null) { steps.clip = escapeFootsteps; steps.volume = volume * .6f; steps.Play(); } }
    public void StopEscape() { if (steps != null) steps.Stop(); }
    public void StopAll()
    { if (effects != null) effects.Stop(); if (steps != null) steps.Stop(); previousSecond = -1; }
    public bool StartCombatMusic()
    {
        if (combatTrack == null) return false;
        if (musicActive) return true;
        if (actionMusic == null)
        {
            actionMusic = gameObject.AddComponent<AudioSource>();
            actionMusic.playOnAwake = false; actionMusic.spatialBlend = 0f;
            actionMusic.loop = true; actionMusic.priority = 32;
        }
        pausedNormal = normalMusicSource;
        pausedNormalClip = pausedNormal != null ? pausedNormal.clip : null;
        normalWasPlaying = pausedNormal != null && pausedNormal.isPlaying;
        if (normalWasPlaying) pausedNormal.Pause();
        actionMusic.outputAudioMixerGroup = pausedNormal != null ? pausedNormal.outputAudioMixerGroup : null;
        actionMusic.clip = combatTrack; actionMusic.volume = combatVolume;
        musicActive = true; actionMusic.Play();
        return true;
    }
    public void EndCombatMusic()
    {
        if (!musicActive) return;
        musicActive = false;
        if (actionMusic != null) actionMusic.Stop();
        // Resume only the source we actually paused, and only its original clip.
        if (normalWasPlaying && pausedNormal != null && pausedNormal.isActiveAndEnabled
            && pausedNormal.clip == pausedNormalClip) pausedNormal.UnPause();
        pausedNormal = null; pausedNormalClip = null; normalWasPlaying = false;
    }
    private void Update()
    {
        bool nowPaused = Time.timeScale <= 0f;
        if (paused != nowPaused)
        {
            paused = nowPaused;
            if (effects != null) { if (paused) effects.Pause(); else effects.UnPause(); }
            if (steps != null) { if (paused) steps.Pause(); else steps.UnPause(); }
            if (musicActive && actionMusic != null) { if (paused) actionMusic.Pause(); else actionMusic.UnPause(); }
        }
        if (paused || arena == null || !arena.IsFighting) { previousSecond = -1; return; }
        int s = Mathf.CeilToInt(arena.Remaining);
        if (s <= 10 && s > 0 && s != previousSecond) Play(lastSeconds);
        previousSecond = s;
    }
    private void OnDisable() { StopAll(); EndCombatMusic(); }
    private void OnDestroy() { if (effects != null) Destroy(effects); if (steps != null) Destroy(steps); if (actionMusic != null) Destroy(actionMusic); }
}
