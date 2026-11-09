using UnityEngine;

/// <summary>
/// Keeps a screen-space dialogue hint above the player.
/// Add to DoorAttackHint (the UI Panel), not to the door trigger.
/// DoorAttackHintTrigger continues to control the CanvasGroup alpha.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class DoorHintFollowPlayer : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform player;
    [SerializeField] private Camera worldCamera;

    [Header("Position Above Player")]
    [SerializeField] private Vector3 worldOffset = new Vector3(0f, 2.5f, 0f);
    [SerializeField] private Vector2 screenOffset = new Vector2(0f, 20f);

    [Header("Motion")]
    [SerializeField, Min(0f)] private float followSpeed = 14f;
    [SerializeField, Min(0f)] private float edgePadding = 20f;

    private RectTransform hintRect;
    private RectTransform parentRect;
    private Canvas parentCanvas;
    private bool positioned;

    private void Awake()
    {
        hintRect = GetComponent<RectTransform>();
        parentRect = transform.parent as RectTransform;
        parentCanvas = GetComponentInParent<Canvas>();

        if (worldCamera == null)
            worldCamera = Camera.main;

        if (player == null)
        {
            PlayerMovement movement = FindFirstObjectByType<PlayerMovement>();
            if (movement != null)
                player = movement.transform;
        }

        if (parentRect == null || parentCanvas == null)
        {
            Debug.LogError("DoorHintFollowPlayer: place DoorAttackHint directly under a UI Canvas.", this);
            enabled = false;
            return;
        }

        if (player == null || worldCamera == null)
        {
            Debug.LogError("DoorHintFollowPlayer: assign Player and Main Camera.", this);
            enabled = false;
        }
    }

    private void LateUpdate()
    {
        Vector3 screenPoint = worldCamera.WorldToScreenPoint(player.position + worldOffset);
        if (screenPoint.z <= 0f)
            return;

        Camera uiCamera = parentCanvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null
            : (parentCanvas.worldCamera != null ? parentCanvas.worldCamera : worldCamera);

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
            parentRect, new Vector2(screenPoint.x, screenPoint.y), uiCamera,
            out Vector2 localPoint))
            return;

        // This UI panel should have centered anchors and a centered pivot.
        Vector2 target = localPoint + screenOffset;
        float halfWidth = hintRect.rect.width * Mathf.Abs(hintRect.localScale.x) * 0.5f;
        float halfHeight = hintRect.rect.height * Mathf.Abs(hintRect.localScale.y) * 0.5f;
        Rect bounds = parentRect.rect;

        if (bounds.width > 2f * (halfWidth + edgePadding))
            target.x = Mathf.Clamp(target.x,
                bounds.xMin + halfWidth + edgePadding,
                bounds.xMax - halfWidth - edgePadding);

        if (bounds.height > 2f * (halfHeight + edgePadding))
            target.y = Mathf.Clamp(target.y,
                bounds.yMin + halfHeight + edgePadding,
                bounds.yMax - halfHeight - edgePadding);

        if (!positioned || followSpeed <= 0f)
        {
            hintRect.anchoredPosition = target;
            positioned = true;
            return;
        }

        float blend = 1f - Mathf.Exp(-followSpeed * Time.unscaledDeltaTime);
        hintRect.anchoredPosition = Vector2.Lerp(hintRect.anchoredPosition, target, blend);
    }
}
