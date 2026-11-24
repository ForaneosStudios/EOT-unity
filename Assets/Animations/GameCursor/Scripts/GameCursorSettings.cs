using UnityEngine;

public sealed class GameCursorSettings : ScriptableObject
{
    public bool policyEnabled = true;
    [Tooltip("Optional: keep the hidden mouse inside the game window during gameplay.")]
    public bool confineDuringGameplay;
    public string[] menuSceneNames = { "Menu", "MainMenu" };
}
