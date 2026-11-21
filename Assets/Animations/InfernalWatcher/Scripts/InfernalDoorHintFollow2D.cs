using UnityEngine;

// DoorPassage still controls visibility and input. This only positions its exit hint.
[DefaultExecutionOrder(2500)]
public sealed class InfernalDoorHintFollow2D : MonoBehaviour
{
    public InfernalDoorLinkData links;
    public InfernalGazeZone2D corridor;
    public Camera fallbackCamera;
    private void LateUpdate()
    {
        if (links == null || links.exitHint == null || links.exitHintRect == null || links.exitHintAnchor == null) return;
        if (links.exitDoor == null) { links.exitHint.alpha = 0f; return; }
        if (links.exitHint.alpha <= 0f) return;
        Camera camera = fallbackCamera;
        if (corridor != null)
        {
            var room = corridor.GetComponent<InfernalRoomCamera2D>();
            if (room != null && room.roomCamera != null && room.roomCamera.enabled) camera = room.roomCamera;
        }
        if (camera == null) camera = Camera.main;
        RectTransform parent = links.exitHintRect.parent as RectTransform;
        if (camera == null || parent == null) return;
        Vector3 point = camera.WorldToScreenPoint(links.exitHintAnchor.position);
        if (point.z <= 0f) return;
        Canvas canvas = links.exitHintRect.GetComponentInParent<Canvas>();
        Camera uiCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, point, uiCamera, out Vector2 local))
            links.exitHintRect.anchoredPosition = local;
    }
}
