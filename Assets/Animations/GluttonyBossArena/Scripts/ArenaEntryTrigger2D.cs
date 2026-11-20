using UnityEngine;

namespace Echoes.GluttonyArena
{
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class ArenaEntryTrigger2D : MonoBehaviour
    {
        public BossArenaController2D arena;
        void OnTriggerEnter2D(Collider2D other)
        {
            if (!ArenaEntrancePortal2D.IsBusy && arena != null && !arena.EntryTransitionInProgress && arena.player != null && other.attachedRigidbody == arena.player) arena.BeginFight();
        }
    }
}
