using UnityEngine;
namespace Echoes.GluttonyBossCombat
{
    public sealed class GluttonyAnimationRelay : MonoBehaviour
    {
        public GluttonyBoss2D boss;
        public void BossFootstep() { if (boss != null) boss.AnimationFootstep(); }
        public void BossClawOpen() { if (boss != null) boss.AnimationClawOpen(); }
        public void BossClawClose() { if (boss != null) boss.AnimationClawClose(); }
        public void BossBellyWindup() { if (boss != null) boss.AnimationBellyWindup(); }
        public void BossBellyOpen() { if (boss != null) boss.AnimationBellyOpen(); }
        public void BossBellyClose() { if (boss != null) boss.AnimationBellyClose(); }
        public void BossLaunch() { if (boss != null) boss.AnimationLaunch(); }
        public void BossAcidRelease() { if (boss != null) boss.AnimationAcidRelease(); }
        public void BossActionEnd() { if (boss != null) boss.AnimationActionEnd(); }
    }
}
