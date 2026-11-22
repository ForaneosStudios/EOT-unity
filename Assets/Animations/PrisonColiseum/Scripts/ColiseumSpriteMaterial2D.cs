using UnityEngine;

// A runtime-only material instance per animated renderer. Never edits an asset
// and never clears SpriteRenderer's internally managed property data.
[DisallowMultipleComponent, RequireComponent(typeof(SpriteRenderer))]
[DefaultExecutionOrder(10000)]
public sealed class ColiseumSpriteMaterial2D : MonoBehaviour
{
    private SpriteRenderer drawing;
    private Material basis, owned;
    private Material[] original;
    private Texture lastTexture, lastAlpha;

    public static ColiseumSpriteMaterial2D Bind(SpriteRenderer renderer, Material source)
    {
        var binding = renderer.GetComponent<ColiseumSpriteMaterial2D>();
        if (binding == null) binding = renderer.gameObject.AddComponent<ColiseumSpriteMaterial2D>();
        binding.Configure(source);
        return binding;
    }
    private void Configure(Material source)
    {
        if (source == null) return;
        if (basis != source) Release();
        basis = source;
        enabled = true;
        Install();
    }
    private void OnEnable() { if (basis != null) Install(); }
    private void Install()
    {
        if (owned != null || basis == null) return;
        drawing = GetComponent<SpriteRenderer>();
        original = drawing.sharedMaterials;
        owned = new Material(basis) { name = "Coliseum Sprite (Runtime)", hideFlags = HideFlags.DontSave, enableInstancing = false };
        owned.mainTextureScale = Vector2.one;
        owned.mainTextureOffset = Vector2.zero;
        drawing.sharedMaterial = owned;
        UpdateTexture();
        // Refresh Unity's own sprite binding after the material switch. Do not
        // replace its property block: Unity owns texture/atlas data there.
        Sprite sprite = drawing.sprite;
        if (sprite != null) { drawing.sprite = null; drawing.sprite = sprite; }
    }
    private void LateUpdate() { UpdateTexture(); }
    private void UpdateTexture()
    {
        if (owned == null || drawing == null || drawing.sprite == null) return;
        Texture texture = drawing.sprite.texture;
        Texture alpha = drawing.sprite.associatedAlphaSplitTexture;
        if (lastTexture != texture) { owned.mainTexture = texture; lastTexture = texture; }
        if (lastAlpha != alpha)
        {
            if (owned.HasProperty("_AlphaTex")) owned.SetTexture("_AlphaTex", alpha);
            if (owned.HasProperty("_EnableExternalAlpha")) owned.SetFloat("_EnableExternalAlpha", alpha != null ? 1f : 0f);
            lastAlpha = alpha;
        }
    }
    private void Release()
    {
        if (owned == null) return;
        if (drawing != null && drawing.sharedMaterial == owned) drawing.sharedMaterials = original;
        Destroy(owned);
        owned = null; original = null; lastTexture = lastAlpha = null;
    }
    private void OnDisable() { Release(); }
    private void OnDestroy() { Release(); }
}
