using UnityEngine;
using UnityEngine.Events;

namespace Echoes.GluttonyArena
{
    public sealed class TemporaryPlatformSet2D : MonoBehaviour
    {
        public Transform[] platforms;
        [Tooltip("No automatic time expiry. The arena still switches platforms off when the boss returns or the encounter ends.")]
        public bool permanentAfterActivation = true;
        [Min(1)] public float activeSeconds = 12;
        [Min(0)] public float warningSeconds = 3;
        public UnityEvent onActivated = new UnityEvent();
        public UnityEvent onExpired = new UnityEvent();
        public bool IsActive { get; private set; }
        public float Remaining { get; private set; }
        public bool Warning => !permanentAfterActivation && IsActive && Remaining <= warningSeconds;
        void Awake() { Deactivate(true); }
        void Update()
        {
            if (!IsActive || permanentAfterActivation) return;
            Remaining = Mathf.Max(0, Remaining - Time.deltaTime);
            float alpha = Warning ? (Mathf.Sin(Time.time * 16f) > 0 ? 1f : 0.28f) : 1f;
            SetAlpha(alpha);
            if (Remaining <= 0) { Deactivate(); onExpired.Invoke(); }
        }
        public bool Activate()
        {
            if (IsActive) return false;
            IsActive = true;
            Remaining = activeSeconds;
            foreach (Transform p in platforms) if (p != null) p.gameObject.SetActive(true);
            SetAlpha(1);
            onActivated.Invoke();
            return true;
        }
        public void Deactivate() { Deactivate(false); }
        public void Deactivate(bool force)
        {
            if (IsActive && permanentAfterActivation && !force) return;
            IsActive = false; Remaining = 0;
            if (platforms == null) return;
            SetAlpha(1);
            foreach (Transform p in platforms) if (p != null) p.gameObject.SetActive(false);
        }
        void SetAlpha(float alpha)
        {
            if (platforms == null) return;
            foreach (Transform p in platforms)
            {
                if (p == null) continue;
                foreach (SpriteRenderer sr in p.GetComponentsInChildren<SpriteRenderer>(true))
                { Color c = sr.color; c.a = alpha; sr.color = c; }
            }
        }
        void OnDisable() { Deactivate(true); }
    }
}
