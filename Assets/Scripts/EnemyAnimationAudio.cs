using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class EnemyAnimationAudio : MonoBehaviour
{
    [SerializeField] private AudioClip[] footsteps = new AudioClip[0];
    [SerializeField] private AudioClip sniff;
    [SerializeField] private AudioClip clawSwing;
    [SerializeField] private AudioClip clawSlam;

    private AudioSource audioSource;

    private void Awake()
    {
        audioSource = GetComponent<AudioSource>();
    }

    public void PlayFootstep()
    {
        if (footsteps.Length == 0)
            return;

        PlayClip(footsteps[Random.Range(0, footsteps.Length)]);
    }

    public void PlaySniff()
    {
        PlayClip(sniff);
    }

    public void PlayClawSwing()
    {
        PlayClip(clawSwing);
    }

    public void PlayClawSlam()
    {
        PlayClip(clawSlam);
    }

    private void PlayClip(AudioClip clip)
    {
        if (clip != null)
            audioSource.PlayOneShot(clip);
    }
}
