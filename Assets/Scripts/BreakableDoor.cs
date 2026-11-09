using UnityEngine;

/// <summary>
/// Four successive hits change the visible door sprite.
/// On the fourth hit, show debris and remove the blocking collider.
/// Place this component on the door GameObject alongside its SpriteRenderer
/// and BoxCollider2D (or assign those references in the Inspector).
/// </summary>
[DisallowMultipleComponent]
public class BreakableDoor : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private SpriteRenderer doorRenderer;
    [SerializeField] private Collider2D blockingCollider;

    [Header("Sprites - one change per attack hit")]
    [SerializeField] private Sprite intactSprite;
    [SerializeField] private Sprite doorHit01;
    [SerializeField] private Sprite doorHit02;
    [SerializeField] private Sprite doorHit03;
    [SerializeField] private Sprite doorBroken;

    [Header("Sonidos - un sonido por golpe")]
    [SerializeField] private AudioSource doorAudioSource;
    [SerializeField] private AudioClip hit01Sound;
    [SerializeField] private AudioClip hit02Sound;
    [SerializeField] private AudioClip hit03Sound;
    [SerializeField] private AudioClip brokenSound;
    [SerializeField, Range(0f, 1f)] private float hitVolume = 0.75f;

    private int hitCount;
    private bool isBroken;

    private void Awake()
    {
        if (doorRenderer == null)
            doorRenderer = GetComponent<SpriteRenderer>();
        if (blockingCollider == null)
            blockingCollider = GetComponent<Collider2D>();

        // Reuse whichever intact sprite is currently visible if no
        // explicit intact sprite was provided.
        if (intactSprite == null && doorRenderer != null)
            intactSprite = doorRenderer.sprite;

        if (doorRenderer == null || blockingCollider == null)
        {
            Debug.LogError(
                "BreakableDoor: assign a SpriteRenderer and a blocking Collider2D.",
                this
            );
            enabled = false;
            return;
        }

        doorRenderer.sprite = intactSprite;

        if (doorAudioSource == null)
            doorAudioSource = GetComponent<AudioSource>();
    }

    public void ReceiveHit()
    {
        if (!enabled || isBroken)
            return;

        hitCount++;

        // Reproduce un sonido distinto por cada golpe registrado.
        AudioClip hitSound = hitCount == 1 ? hit01Sound
            : hitCount == 2 ? hit02Sound
            : hitCount == 3 ? hit03Sound
            : brokenSound;
        if (doorAudioSource != null && hitSound != null)
            doorAudioSource.PlayOneShot(hitSound, hitVolume);

        if (hitCount == 1)
            SetSprite(doorHit01, "Door_Hit01");
        else if (hitCount == 2)
            SetSprite(doorHit02, "Door_Hit02");
        else if (hitCount == 3)
            SetSprite(doorHit03, "Door_Hit03");
        else
        {
            isBroken = true;
            SetSprite(doorBroken, "Door_Broken");
            blockingCollider.enabled = false; // Player can now pass through.
        }
    }

    private void SetSprite(Sprite sprite, string label)
    {
        if (sprite != null)
            doorRenderer.sprite = sprite;
        else
            Debug.LogWarning("BreakableDoor: missing sprite " + label, this);
    }
}
