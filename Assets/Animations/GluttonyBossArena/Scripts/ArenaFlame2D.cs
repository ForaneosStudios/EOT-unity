using UnityEngine;

namespace Echoes.GluttonyArena
{
    // Actual animation: independent scale, sway, color and glow variation. No sprite-sheet dependency.
    public sealed class ArenaFlame2D : MonoBehaviour
    {
        public SpriteRenderer flame;
        public SpriteRenderer glow;
        public float speed = 7;
        public float strength = 0.17f;
        Vector3 baseScale;
        float seed;
        void Awake() { baseScale = transform.localScale; seed = Random.Range(0, 1000f); }
        void Update()
        {
            float t = Time.time * speed;
            float n = Mathf.PerlinNoise(seed, t) * 2 - 1;
            transform.localScale = Vector3.Scale(baseScale, new Vector3(1 - n * strength * 0.5f, 1 + n * strength, 1));
            transform.localRotation = Quaternion.Euler(0, 0, n * 9);
            if (flame != null) flame.color = Color.Lerp(new Color(1, 0.68f, 0.35f), Color.white, (n + 1) * 0.5f);
            if (glow != null) { Color c = glow.color; c.a = 0.10f + (n + 1) * 0.045f; glow.color = c; }
        }
    }
}
