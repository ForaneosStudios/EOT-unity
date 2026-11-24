using UnityEngine;

/// <summary>
/// Shows a UI hint when the player gets close to a breakable door.
/// Add this component to a CHILD object with a BoxCollider2D
/// marked Is Trigger. The player already has Rigidbody2D.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class DoorAttackHintTrigger : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private CanvasGroup hintPanel;
    [SerializeField] private Collider2D doorBlockingCollider;

    [Header("Appearance")]
    [SerializeField, Min(0.01f)] private float fadeDuration = 0.2f;

    private bool playerNearby;
    private bool doorDestroyed;

    private void Awake()
    {
        if (hintPanel == null)
        {
            Debug.LogError("DoorAttackHintTrigger: assign DoorAttackHint Canvas Group.", this);
            enabled = false;
            return;
        }

        if (doorBlockingCollider == null)
        {
            BreakableDoor door = GetComponentInParent<BreakableDoor>();
            if (door != null)
                doorBlockingCollider = door.GetComponent<Collider2D>();
        }

        if (doorBlockingCollider == null)
        {
            Debug.LogError("DoorAttackHintTrigger: assign the DOOR blocking Box Collider 2D.", this);
            enabled = false;
            return;
        }

        hintPanel.alpha = 0f;
        hintPanel.interactable = false;
        hintPanel.blocksRaycasts = false;
    }

    private void Update()
    {
        if (Time.timeScale <= 0f) { hintPanel.alpha = 0f; return; }
        // BreakableDoor disables its blocking collider on the fourth hit.
        if (!doorBlockingCollider.enabled)
        {
            doorDestroyed = true;
            playerNearby = false;
        }

        float targetAlpha = playerNearby && !doorDestroyed ? 1f : 0f;
        hintPanel.alpha = Mathf.MoveTowards(
            hintPanel.alpha,
            targetAlpha,
            Time.unscaledDeltaTime / fadeDuration
        );
    }

    // Pause may open after this script's Update; hide before the frame renders.
    private void LateUpdate()
    {
        if (hintPanel != null && Time.timeScale <= 0f) hintPanel.alpha = 0f;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.GetComponentInParent<PlayerMovement>() != null &&
            !doorDestroyed && doorBlockingCollider.enabled)
        {
            playerNearby = true;
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.GetComponentInParent<PlayerMovement>() != null)
            playerNearby = false;
    }

    private void OnDisable()
    {
        playerNearby = false;
        if (hintPanel != null)
            hintPanel.alpha = 0f;
    }
}
