using UnityEngine;

namespace Echoes.GluttonyArena
{
    public sealed class ArenaCamera2D : MonoBehaviour
    {
        public Camera arenaCamera;
        public Camera previousCamera;
        public Vector2 arenaSize = new Vector2(44, 24.75f);
        public Transform arenaOrigin;
        public Rigidbody2D followPlayer;
        public bool followWithCloserView = true;
        [Min(3)] public float closerOrthographicSize = 8;
        [Min(0)] public float followSmoothSeconds = 0.25f;
        public float lowestCenterY = 6.8f;
        Vector3 velocity;
        bool engaged, previousEnabled;
        string previousArenaTag;
        AudioListener oldListener, arenaListener;
        bool oldListenerEnabled;
        void Awake() { if (arenaCamera != null) arenaCamera.enabled = false; }
        public void Activate()
        {
            if (arenaCamera == null) return;
            // Retry in the same room: snap the active camera to the respawned player.
            if (engaged) { velocity = Vector3.zero; Fit(true); return; }
            if (previousCamera == null) previousCamera = Camera.main;
            if (previousCamera == arenaCamera) previousCamera = null;
            if (previousCamera != null) { previousEnabled = previousCamera.enabled; previousCamera.enabled = false; }
            previousArenaTag = arenaCamera.gameObject.tag;
            arenaCamera.gameObject.tag = "MainCamera";
            oldListener = previousCamera != null ? previousCamera.GetComponent<AudioListener>() : null;
            if (oldListener != null) { oldListenerEnabled = oldListener.enabled; oldListener.enabled = false; }
            arenaListener = arenaCamera.GetComponent<AudioListener>();
            if (arenaListener == null) arenaListener = arenaCamera.gameObject.AddComponent<AudioListener>();
            arenaListener.enabled = true;
            engaged = true; Fit(true); arenaCamera.enabled = true;
        }
        void LateUpdate() { if (engaged) Fit(false); }
        void Fit(bool snap)
        {
            arenaCamera.orthographic = true;
            if (!followWithCloserView)
            {
                arenaCamera.orthographicSize = Mathf.Max(arenaSize.y * 0.5f, arenaSize.x * 0.5f / Mathf.Max(0.1f, arenaCamera.aspect));
                return;
            }
            arenaCamera.orthographicSize = closerOrthographicSize;
            Transform origin = arenaOrigin != null ? arenaOrigin : transform.parent;
            Vector3 center = origin != null ? origin.position : Vector3.zero;
            float halfW = closerOrthographicSize * arenaCamera.aspect;
            float xLimit = Mathf.Max(0, arenaSize.x * 0.5f - halfW);
            float x = followPlayer != null ? followPlayer.position.x : center.x;
            float y = followPlayer != null ? followPlayer.position.y + 2.5f : center.y + lowestCenterY;
            float maxY = Mathf.Max(lowestCenterY, arenaSize.y - 1 - closerOrthographicSize);
            Vector3 target = new Vector3(Mathf.Clamp(x, center.x - xLimit, center.x + xLimit),
                Mathf.Clamp(y, center.y + lowestCenterY, center.y + maxY), arenaCamera.transform.position.z);
            arenaCamera.transform.position = snap || followSmoothSeconds <= 0 ? target :
                Vector3.SmoothDamp(arenaCamera.transform.position, target, ref velocity, followSmoothSeconds);
        }
        public void Release()
        {
            if (!engaged) return;
            if (arenaCamera != null) arenaCamera.enabled = false;
            if (arenaCamera != null && previousArenaTag != null) arenaCamera.gameObject.tag = previousArenaTag;
            if (arenaListener != null) arenaListener.enabled = false;
            if (oldListener != null) oldListener.enabled = oldListenerEnabled;
            if (previousCamera != null) previousCamera.enabled = previousEnabled;
            engaged = false;
        }
        void OnDisable() { Release(); }
    }
}
