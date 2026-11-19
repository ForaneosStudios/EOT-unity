using System.Collections.Generic;
using UnityEngine;

namespace Echoes.GluttonyArena
{
    public sealed class ArenaHealingSoulSpawner2D : MonoBehaviour
    {
        public TemporaryPlatformSet2D platformSet;
        [Tooltip("Assign YOUR existing RedSoul prefab with its healing-only configuration and animation.")]
        public GameObject redSoulPrefab;
        public Transform[] dropPoints;
        public Transform soulContainer;
        public bool HasSpawned { get; private set; }
        readonly List<GameObject> spawned = new List<GameObject>();
        void Start() { if (platformSet != null) platformSet.onActivated.AddListener(SpawnHealingSouls); }
        public void SpawnHealingSouls()
        {
            if (HasSpawned) return;
            if (redSoulPrefab == null)
            { Debug.LogWarning("Arena: assign Red Soul Prefab on Arena Healing Soul Spawner 2D to spawn your healing souls.", this); return; }
            if (dropPoints == null || dropPoints.Length == 0) return;
            HasSpawned = true;
            foreach (Transform point in dropPoints)
                if (point != null)
                {
                    // An anchor preserves each spawn position even if the prefab animates its root's local position.
                    GameObject anchor = new GameObject("RedSoul_ArenaRewardAnchor");
                    anchor.transform.SetParent(soulContainer, false); anchor.transform.position = point.position;
                    GameObject soul = Instantiate(redSoulPrefab, point.position, Quaternion.identity, anchor.transform);
                    soul.name = "RedSoul_ArenaReward";
                    soul.transform.localPosition = Vector3.zero; soul.SetActive(true);
                    spawned.Add(anchor);
                }
        }
        public void ResetDrops()
        {
            foreach (GameObject soul in spawned) if (soul != null) Destroy(soul);
            spawned.Clear(); HasSpawned = false;
        }
        void OnDisable() { ResetDrops(); }
        void OnDestroy() { if (platformSet != null) platformSet.onActivated.RemoveListener(SpawnHealingSouls); }
    }
}
