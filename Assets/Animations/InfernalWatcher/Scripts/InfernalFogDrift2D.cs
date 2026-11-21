using UnityEngine;
public sealed class InfernalFogDrift2D : MonoBehaviour
{
    public float phase;
    private Vector3 origin;
    private void Awake() { origin = transform.localPosition; }
    private void Update() { transform.localPosition = origin + new Vector3(Mathf.Sin(Time.time * 0.17f + phase) * 1.4f, Mathf.Cos(Time.time * 0.23f + phase) * 0.15f); }
}
