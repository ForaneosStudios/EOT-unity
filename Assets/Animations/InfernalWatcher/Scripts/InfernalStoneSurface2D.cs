using UnityEngine;

[DisallowMultipleComponent]
public sealed class InfernalStoneSurface2D : MonoBehaviour
{
    public SpriteRenderer source;
    public MeshFilter surface;
    public MeshRenderer drawing;
    private void OnEnable()
    {
        if (drawing != null) drawing.enabled = true;
        if (source != null && drawing != null) source.enabled = false;
    }
    private void OnDisable()
    {
        if (drawing != null) drawing.enabled = false;
        if (source != null) source.enabled = true;
    }
}
