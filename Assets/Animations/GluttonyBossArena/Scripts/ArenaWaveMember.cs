using UnityEngine;

namespace Echoes.GluttonyArena
{
    public sealed class ArenaWaveMember : MonoBehaviour
    {
        BossArenaController2D arena;
        int waveId;
        bool reported, retired;
        readonly ArenaHealthReader health = new ArenaHealthReader();
        public void Configure(BossArenaController2D owner, int wave)
        {
            arena = owner; waveId = wave;
            health.Bind(ArenaHealthReader.Find(gameObject));
            health.SubscribeDeath(ReportDefeat);
        }
        void Update()
        {
            if (!retired && !reported && health.Read(out _, out _, out bool dead) && dead) ReportDefeat();
        }
        public void ReportDefeat()
        {
            if (reported || retired) return;
            reported = true;
            if (arena != null) arena.NotifyEnemyDefeated(waveId);
        }
        public void Retire() { retired = true; }
        void OnDisable()
        {
            // A pooled corpse may disable itself. Disabling a living enemy is not a kill.
            if (!retired && !reported && health.Read(out _, out _, out bool dead) && dead) ReportDefeat();
        }
        void OnDestroy() { health.UnsubscribeDeath(ReportDefeat); }
    }
}
