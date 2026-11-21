using UnityEngine;

// Optional: leaves all existing camera scripts and audio listeners untouched.
public sealed class InfernalRoomCamera2D : MonoBehaviour
{
    public Rigidbody2D player;
    public Camera roomCamera;
    public float roomLength = 160f;
    public float height = 5f;
    public float smoothing = 5f;
    private bool wasInside;
    private void LateUpdate()
    {
        if (player == null || roomCamera == null) return;
        Vector3 p = transform.InverseTransformPoint(player.position);
        bool inside = p.x >= 0f && p.x <= roomLength && p.y > -6f && p.y < 22f;
        roomCamera.enabled = inside;
        if (!inside) { wasInside = false; return; }
        float halfWidth = roomCamera.orthographicSize * roomCamera.aspect;
        float x = Mathf.Clamp(p.x, Mathf.Min(halfWidth, roomLength * 0.5f), Mathf.Max(roomLength - halfWidth, roomLength * 0.5f));
        Vector3 target = transform.TransformPoint(new Vector3(x, height));
        target.z = roomCamera.transform.position.z;
        roomCamera.transform.position = wasInside ? Vector3.Lerp(roomCamera.transform.position, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime * smoothing)) : target;
        wasInside = true;
    }
    private void OnDisable() { if (roomCamera != null) roomCamera.enabled = false; }
}
