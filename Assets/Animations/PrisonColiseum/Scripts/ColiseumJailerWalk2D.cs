using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public sealed class ColiseumJailerWalk2D : MonoBehaviour
{
    public Sprite[] walkFrames;
    public float framesPerSecond = 10f, walkSpeed = 2.4f;
    private SpriteRenderer drawing;
    private Sprite originalSprite;
    private Vector3 originalScale;
    private bool originalFlip, walking;
    private float age, height, originalPivot;
    public void BeginWalk(bool left)
    {
        if (walking || walkFrames == null || walkFrames.Length == 0) return;
        drawing = GetComponent<SpriteRenderer>();
        originalSprite = drawing.sprite; originalScale = transform.localScale; originalFlip = drawing.flipX;
        height = drawing.bounds.size.y;
        float floor = drawing.bounds.min.y; originalPivot = transform.position.y - floor;
        Vector3 point = transform.position; point.y = floor; transform.position = point;
        drawing.flipX = left; age = 0f; walking = true; SetFrame(0);
    }
    private void LateUpdate()
    {
        if (!walking || Time.timeScale <= 0f) return;
        age += Time.deltaTime;
        SetFrame(Mathf.FloorToInt(age * framesPerSecond) % walkFrames.Length);
    }
    private void SetFrame(int index)
    {
        var frame = walkFrames[index]; if (frame == null) return;
        drawing.sprite = frame;
        Vector3 parentScale = transform.parent != null ? transform.parent.lossyScale : Vector3.one;
        float scale = height / Mathf.Max(.001f, frame.bounds.size.y);
        transform.localScale = new Vector3(scale / Mathf.Max(.001f, Mathf.Abs(parentScale.x)), scale / Mathf.Max(.001f, Mathf.Abs(parentScale.y)), originalScale.z);
    }
    public void StopWalk()
    {
        if (!walking) return;
        walking = false;
        Vector3 point = transform.position; point.y += originalPivot; transform.position = point;
        drawing.sprite = originalSprite; drawing.flipX = originalFlip; transform.localScale = originalScale;
    }
    private void OnDisable() { StopWalk(); }
}
