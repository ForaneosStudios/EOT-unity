using UnityEngine;

public sealed class ColiseumRoomCamera2D : MonoBehaviour
{
    public PrisonColiseum2D arena;
    public Camera roomCamera;
    public float gameplaySize = 7.5f;
    public float jailerSize = 5.5f;
    public float followSpeed = 6f;
    private bool insideBefore;
    private Transform shot;
    private float shotSize;
    public void SetShot(Transform target, float size) { shot = target; shotSize = size; }
    public void ClearShot() { shot = null; }
    private void LateUpdate()
    {
        if (arena == null || arena.player == null || roomCamera == null) return;
        if (arena.IsDeathPresentationHeld && roomCamera.enabled) return;
        Vector3 p = arena.transform.InverseTransformPoint(arena.player.position);
        bool inside = p.x >= 0f && p.x <= arena.roomLength && p.y >= -8f && p.y < 30f;
        roomCamera.enabled = inside;
        if (!inside) { insideBefore = false; return; }
        bool cinematic = (arena.IsTalking || arena.IsEscaping) && arena.jailer != null;
        float blend = 1f - Mathf.Exp(-Time.unscaledDeltaTime * Mathf.Max(.1f, followSpeed));
        float size = shot != null ? shotSize : cinematic ? jailerSize : gameplaySize;
        roomCamera.orthographicSize = insideBefore ? Mathf.Lerp(roomCamera.orthographicSize, size, blend) : size;
        float half = roomCamera.orthographicSize * roomCamera.aspect;
        float x = Mathf.Clamp(p.x, Mathf.Min(half, arena.roomLength * .5f), Mathf.Max(half, arena.roomLength - half));
        Vector3 target = arena.transform.TransformPoint(new Vector3(x, Mathf.Max(5f, p.y + 2f), -10f));
        if (cinematic) target = arena.jailer.position - arena.transform.up * .5f;
        if (shot != null) target = shot.position;
        target.z = arena.transform.position.z - 10f;
        roomCamera.transform.position = insideBefore ? Vector3.Lerp(roomCamera.transform.position, target, blend) : target;
        insideBefore = true;
    }
    private void OnDisable() { if (roomCamera != null) roomCamera.enabled = false; }
}
