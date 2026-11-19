using System.Collections;
using UnityEngine;

public class LevelAudio : MonoBehaviour
{
    [SerializeField] private AudioSource music;
    [SerializeField] private AudioSource ambience;
    [SerializeField, Min(0)] private float minWait = 20f;
    [SerializeField, Min(0)] private float maxWait = 45f;
    [SerializeField, Range(0f, 1f)] private float musicVolume = 0.35f;
    [SerializeField, Range(0f, 1f)] private float ambienceVolume = 0.55f;
    [SerializeField, Range(0f, 1f)] private float musicDuringAmbience = 0f;

    private Coroutine playback;

    public void StartLevelAudio()
    {
        if (playback != null || !isActiveAndEnabled)
            return;

        if (music == null || ambience == null ||
            music.clip == null || ambience.clip == null)
        {
            Debug.LogWarning("Assign both Audio Sources and their clips.", this);
            return;
        }

        music.volume = musicVolume;
        music.Play();
        playback = StartCoroutine(AlternateAudio());
    }

    private IEnumerator AlternateAudio()
    {
        float fade = Mathf.Min(1.5f, ambience.clip.length * 0.5f);

        while (true)
        {
            yield return new WaitForSeconds(Random.Range(minWait, Mathf.Max(minWait, maxWait)));

            ambience.volume = 0f;
            ambience.Play();

            while (ambience.isPlaying)
            {
                float elapsed = (float)ambience.timeSamples / ambience.clip.frequency;
                float remaining = ambience.clip.length - elapsed;
                float blend = Mathf.Clamp01(Mathf.Min(elapsed, remaining) / fade);

                ambience.volume = ambienceVolume * blend;
                music.volume = Mathf.Lerp(musicVolume, musicVolume * musicDuringAmbience, blend);

                yield return null;
            }

            music.volume = musicVolume;
        }
    }

    private void OnDisable()
    {
        if (playback == null)
            return;

        StopCoroutine(playback);
        playback = null;
        music.Stop();
        ambience.Stop();
    }
}