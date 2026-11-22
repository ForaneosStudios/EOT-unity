using System.Collections;
using UnityEngine;

public sealed class ColiseumGate2D : MonoBehaviour
{
    public Collider2D blocker;
    public Transform shutter, cameraFocus;
    public Vector3 closedLocalPosition = new Vector3(0f, 3.75f, 0f);
    public float liftDistance = 18f;
    public float cameraSize = 10.4f;
    public float closeSeconds = .95f, openSeconds = 1.1f;
    public ColiseumAudio2D sounds;
    public bool IsClosed { get; private set; }
    public void SetImmediate(bool closed)
    {
        IsClosed = closed;
        if (blocker != null) blocker.enabled = closed;
        if (shutter != null) shutter.localPosition = closedLocalPosition + Vector3.up * (closed ? 0f : liftDistance);
    }
    public IEnumerator Slide(bool close)
    {
        if (shutter == null) { SetImmediate(close); yield break; }
        if (close && blocker != null) blocker.enabled = true;
        if (sounds != null) sounds.Gates(close);
        Vector3 from = shutter.localPosition;
        Vector3 to = closedLocalPosition + Vector3.up * (close ? 0f : liftDistance);
        float time = 0f, duration = Mathf.Max(.1f, close ? closeSeconds : openSeconds);
        while (time < duration)
        {
            time += Time.deltaTime;
            float t = Mathf.Clamp01(time / duration);
            float eased = close ? t * t : Mathf.SmoothStep(0f, 1f, t);
            shutter.localPosition = Vector3.Lerp(from, to, eased);
            yield return null;
        }
        SetImmediate(close);
    }
}
