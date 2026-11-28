using UnityEngine;

public sealed class GameCursorSettings : ScriptableObject
{
    public bool policyEnabled = true;
    public Texture2D normalCursor;
    public Texture2D pressedCursor;
    public Vector2 cursorHotspot = new Vector2(6f, 4f);
    public CursorMode cursorMode = CursorMode.Auto;
    [Tooltip("Optional: keep the hidden mouse inside the game window during gameplay.")]
    public bool confineDuringGameplay;
    public string[] menuSceneNames = { "Menu", "MainMenu" };
}
