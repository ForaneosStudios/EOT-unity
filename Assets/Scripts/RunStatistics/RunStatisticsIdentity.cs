using UnityEngine;
namespace Echoes.RunStatistics
{
    [DisallowMultipleComponent]
    public sealed class RunStatisticsIdentity : MonoBehaviour
    {
        [Tooltip("Auto detects Player, EnemyPatrol, LloronaPatrol and GluttonyBoss2D. Override only for new types or ignored objects.")]
        public RunActorKind actorKind = RunActorKind.Auto;
    }
}
