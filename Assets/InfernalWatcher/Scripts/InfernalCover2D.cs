using UnityEngine;

[RequireComponent(typeof(BoxCollider2D))]
public sealed class InfernalCover2D : MonoBehaviour
{
    [Tooltip("The player must fit completely inside this rectangle to be hidden.")]
    public BoxCollider2D safeArea;
    public bool IsProtected(Collider2D player)
    {
        if (!isActiveAndEnabled || player == null || safeArea == null || !safeArea.enabled) return false;
        Bounds p = player.bounds;
        Bounds s = safeArea.bounds;
        return p.min.x >= s.min.x && p.max.x <= s.max.x && p.min.y >= s.min.y && p.max.y <= s.max.y;
    }
    private void Reset() { safeArea = GetComponent<BoxCollider2D>(); safeArea.isTrigger = true; }
    private void OnDrawGizmosSelected()
    {
        var box = safeArea != null ? safeArea : GetComponent<BoxCollider2D>();
        Gizmos.color = new Color(0.15f, 0.8f, 0.6f, 0.5f);
        Gizmos.matrix = box.transform.localToWorldMatrix;
        Gizmos.DrawWireCube(box.offset, box.size);
    }
}
