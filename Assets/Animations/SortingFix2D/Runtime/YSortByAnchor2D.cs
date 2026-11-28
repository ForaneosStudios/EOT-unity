using UnityEngine;
using UnityEngine.Rendering;

namespace Echoes.SortingFix2D
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SortingGroup))]
    public sealed class YSortByAnchor2D : MonoBehaviour
    {
        [Tooltip("Place this Transform at the character's feet or at the elevator platform's front edge.")]
        public Transform sortPoint;

        [Min(1f)]
        [Tooltip("Higher values create more sorting steps per Unity world unit.")]
        public float orderPrecision = 100f;

        [Tooltip("Use a small positive value for the player so they render in front when both anchors share the same height.")]
        public int orderOffset;

        private SortingGroup sortingGroup;

        private void Awake()
        {
            sortingGroup = GetComponent<SortingGroup>();
        }

        private void LateUpdate()
        {
            if (sortingGroup == null)
                sortingGroup = GetComponent<SortingGroup>();

            if (sortingGroup == null || sortPoint == null)
                return;

            float precision = Mathf.Max(1f, orderPrecision);
            sortingGroup.sortingOrder = Mathf.RoundToInt(-sortPoint.position.y * precision) + orderOffset;
        }
    }
}
