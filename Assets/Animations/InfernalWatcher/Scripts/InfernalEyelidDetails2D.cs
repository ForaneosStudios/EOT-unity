using UnityEngine;

[DisallowMultipleComponent]
public sealed class InfernalEyelidDetails2D : MonoBehaviour
{
    public SpriteRenderer lid;
    public SpriteRenderer[] details;
    private void LateUpdate()
    {
        if (details == null) return;
        bool closed = lid != null && lid.enabled && lid.gameObject.activeInHierarchy;
        foreach (var detail in details) if (detail != null) detail.enabled = closed;
    }
    private void OnDisable()
    { if (details != null) foreach (var detail in details) if (detail != null) detail.enabled = false; }
}
