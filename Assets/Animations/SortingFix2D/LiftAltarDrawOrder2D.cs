using UnityEngine;
using UnityEngine.Rendering;

namespace Echoes.SortingFix2D
{
    [DefaultExecutionOrder(9000)]
    public sealed class LiftAltarDrawOrder2D : MonoBehaviour
    {
        public SpriteRenderer playerVisual;
        public SortingGroup playerGroup;
        public Collider2D playerCollider;
        public Collider2D deck;
        public SpriteRenderer platform;
        public SortingGroup platformGroup;
        public SpriteRenderer[] altarVisuals;
        public SortingGroup[] altarGroups;

        void LateUpdate() { Refresh(); }
        public void Refresh()
        {
            if (playerVisual == null) return;
            int layer = playerGroup != null && playerGroup.enabled ? playerGroup.sortingLayerID : playerVisual.sortingLayerID;
            int order = playerGroup != null && playerGroup.enabled ? playerGroup.sortingOrder : playerVisual.sortingOrder;
            if (platform != null)
            {
                bool below = deck != null && playerCollider != null && playerCollider.bounds.max.y <= deck.bounds.min.y + .05f;
                int targetOrder = Mathf.Clamp(order + (below ? 5 : -5), -32768, 32767);
                if (platformGroup != null && platformGroup.enabled)
                { platformGroup.sortingLayerID = layer; platformGroup.sortingOrder = targetOrder; }
                else { platform.sortingLayerID = layer; platform.sortingOrder = targetOrder; }
            }
            if (altarVisuals != null) foreach (var r in altarVisuals)
                if (r != null) { r.sortingLayerID = layer; r.sortingOrder = Mathf.Max(-32768, order - 10); }
            if (altarGroups != null) foreach (var g in altarGroups)
                if (g != null) { g.sortingLayerID = layer; g.sortingOrder = Mathf.Max(-32768, order - 10); }
        }
    }
}
