using UnityEngine;
namespace Echoes.RunStatistics
{
    [CreateAssetMenu(menuName="Echoes/Run Statistics Settings")]
    public sealed class DemoRunSettings : ScriptableObject
    {
        public string[] gameplayScenes = {"Chapter01"};
        public string[] menuScenes = {"Menu"};
        public bool exportOnCompletion = true;
        public bool exportOnAbandon = true;
    }
}
