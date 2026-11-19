using UnityEngine;
namespace Echoes.GluttonyBossCombat
{
    public sealed class GluttonyFrameFX : MonoBehaviour
    {
        Sprite[] frames;
        SpriteRenderer visual;
        float born, fps, lifespan;
        public static void Spawn(Sprite[] frames, Vector3 position, float fps, Vector3 scale, SpriteRenderer reference, Material material, AudioClip audio = null, float volume = 0.7f)
        {
            if (frames == null || frames.Length == 0) return;
            var go = new GameObject("Gluttony_Impact_FX"); go.transform.position = position; go.transform.localScale = scale;
            var fx = go.AddComponent<GluttonyFrameFX>(); fx.frames = frames; fx.fps = fps; fx.born = Time.time;
            fx.visual = go.AddComponent<SpriteRenderer>(); fx.visual.sharedMaterial = material;
            fx.visual.sortingLayerID = reference.sortingLayerID; fx.visual.sortingOrder = reference.sortingOrder + 4; fx.visual.sprite = frames[0];
            fx.lifespan = Mathf.Max(frames.Length / fps, audio != null ? audio.length : 0);
            if (audio != null) { var source = go.AddComponent<AudioSource>(); source.spatialBlend = 0; source.playOnAwake = false; source.PlayOneShot(audio, volume); }
        }
        void Update()
        {
            float age = Time.time - born;
            int index = Mathf.FloorToInt(age * fps);
            if (index >= frames.Length) visual.enabled = false; else visual.sprite = frames[index];
            if (age >= lifespan) Destroy(gameObject);
        }
    }
}
