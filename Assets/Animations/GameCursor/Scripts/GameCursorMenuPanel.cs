using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class GameCursorMenuPanel : MonoBehaviour
{
    internal static readonly HashSet<GameCursorMenuPanel> ActivePanels = new HashSet<GameCursorMenuPanel>();
    void OnEnable() { ActivePanels.Add(this); }
    void OnDisable() { ActivePanels.Remove(this); }
    void OnDestroy() { ActivePanels.Remove(this); }
}
