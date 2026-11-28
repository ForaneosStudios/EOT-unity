using UnityEngine;

// Serialized authoring data only. No Update, physics, audio, or gameplay changes.
[DisallowMultipleComponent]
public sealed class RedPrisonBackdropState : MonoBehaviour
{
    public Transform backgroundGroup;
    public SpriteRenderer[] originalRenderers;
    public bool[] originalEnabled;
    public Vector4 clipArea;
    public string sourceSceneGuid;
}
