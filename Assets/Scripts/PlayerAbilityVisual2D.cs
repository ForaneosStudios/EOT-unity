using UnityEngine;
using UnityEngine.Rendering;

// Used only by the player's two spawned ability effects.
public static class PlayerAbilityVisual2D
{
    public static void Prepare(SpriteRenderer drawing, Health owner, Material material)
    {
        drawing.enabled = true;
        drawing.drawMode = SpriteDrawMode.Simple;
        drawing.color = Color.white;
        drawing.maskInteraction = SpriteMaskInteraction.None;
        SpriteRenderer body = null;
        if (owner != null)
        {
            PlayerSoulAbsorption absorption = owner.GetComponentInChildren<PlayerSoulAbsorption>(true);
            if (absorption != null)
                body = absorption.GetComponent<SpriteRenderer>();
            if (body == null) body = owner.GetComponentInChildren<SpriteRenderer>();
        }
        if (body != null)
        {
            SortingGroup group = body.GetComponentInParent<SortingGroup>();
            drawing.sortingLayerID = group != null ? group.sortingLayerID : body.sortingLayerID;
            drawing.sortingOrder = Mathf.Min(32767, (group != null ? group.sortingOrder : body.sortingOrder) + 5);
            Vector3 position = drawing.transform.position;
            position.z = body.transform.position.z;
            drawing.transform.position = position;
        }
        // Each animated effect owns its material; never clear sprite property blocks.
        if (material != null) ColiseumSpriteMaterial2D.Bind(drawing, material);
    }
}
