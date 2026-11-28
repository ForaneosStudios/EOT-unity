using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Applies after existing menu scripts, including PlayerRespawn's cursor writes.
[DefaultExecutionOrder(32000)]
public sealed class GameCursorPolicy : MonoBehaviour
{
    const string ResourceName = "GameCursorSettings";
    static GameCursorPolicy instance;
    GameCursorSettings settings;
    bool playerPresent, focused = true, wasEnabled;
    Texture2D appliedTexture;
    Vector2 appliedHotspot;
    CursorMode appliedMode;
    bool cursorApplied;
    struct PanelBinding { public MonoBehaviour owner; public FieldInfo field; }
    struct StateBinding { public MonoBehaviour owner; public PropertyInfo property; }
    readonly List<PanelBinding> bindings = new List<PanelBinding>();
    readonly List<StateBinding> menuStates = new List<StateBinding>();
    readonly List<Selectable> sceneSelectables = new List<Selectable>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        instance = null;
        GameCursorMenuPanel.ActivePanels.Clear();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        var config = Resources.Load<GameCursorSettings>(ResourceName);
        if (config == null || !config.policyEnabled || instance != null) return;
        var root = new GameObject("GameCursorPolicy");
        instance = root.AddComponent<GameCursorPolicy>();
        instance.settings = config;
        DontDestroyOnLoad(root);
        instance.RefreshBindings();
        instance.Apply();
    }

    void Awake()
    {
        if (instance != null && instance != this) { Destroy(gameObject); return; }
        instance = this;
        settings = Resources.Load<GameCursorSettings>(ResourceName);
        focused = Application.isFocused;
        SceneManager.sceneLoaded += SceneLoaded;
        SceneManager.sceneUnloaded += SceneUnloaded;
    }
    void SceneLoaded(Scene scene, LoadSceneMode mode) { RefreshBindings(); Apply(); }
    void SceneUnloaded(Scene scene) { RefreshBindings(); }
    void Start() { RefreshBindings(); Apply(); }
    void LateUpdate() { Apply(); }
    void OnApplicationFocus(bool hasFocus) { focused = hasFocus; Apply(); }

    void RefreshBindings()
    {
        bindings.Clear(); menuStates.Clear(); sceneSelectables.Clear(); playerPresent = false;
        foreach (var owner in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (owner == null) continue;
            string name = owner.GetType().Name;
            if (name == "PlayerMovement") playerPresent = true;
            if (name == "ArenaLever2D")
            {
                var charging = owner.GetType().GetProperty("Charging", BindingFlags.Instance | BindingFlags.Public);
                if (charging != null && charging.PropertyType == typeof(bool))
                    menuStates.Add(new StateBinding { owner = owner, property = charging });
            }
            string[] fields = null;
            switch (name)
            {
                case "PauseMenuController": fields = new[] { "pausePanel" }; break;
                case "UpgradeMenuController": fields = new[] { "menuRoot" }; break;
                case "PlayerRespawn": fields = new[] { "deathMenu" }; break;
                case "PlayerSoulAbsorption": fields = new[] { "promptPanel" }; break;
                case "AccountMenuController": fields = new[] { "panel", "documents", "consentWindow", "notificationWindow" }; break;
                case "ArenaVictoryFlow": fields = new[] { "victoryPanel" }; break;
            }
            if (fields == null) continue;
            foreach (string fieldName in fields)
            {
                FieldInfo field = owner.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (field != null && field.FieldType == typeof(GameObject))
                    bindings.Add(new PanelBinding { owner = owner, field = field });
            }
        }
        sceneSelectables.AddRange(FindObjectsByType<Selectable>(FindObjectsInactive.Include, FindObjectsSortMode.None));
        // Also supports entering Play Mode with scene/domain reload disabled.
        foreach (var marker in FindObjectsByType<GameCursorMenuPanel>(FindObjectsSortMode.None))
            if (marker.isActiveAndEnabled) GameCursorMenuPanel.ActivePanels.Add(marker);
    }

    bool WantsVisibleCursor()
    {

        foreach (var marker in GameCursorMenuPanel.ActivePanels)
            if (marker != null && marker.isActiveAndEnabled && IsShown(marker.gameObject)) return true;
        foreach (var binding in bindings)
            if (binding.owner != null && IsShown(binding.field.GetValue(binding.owner) as GameObject)) return true;
        // Main menu/login scenes: use the actual visible controls, so a cinematic
        // with its menu Canvas hidden does not reveal the cursor.
        bool menuScene = false;
        if (settings.menuSceneNames != null)
            foreach (string sceneName in settings.menuSceneNames)
                if (SceneManager.GetActiveScene().name == sceneName) { menuScene = true; break; }
        if (menuScene || !playerPresent)
            foreach (var control in sceneSelectables)
                if (control != null && control.isActiveAndEnabled && IsShown(control.gameObject)) return true;
        return false;
    }

    internal static bool IsShown(GameObject panel)
    {
        if (panel == null || !panel.activeInHierarchy) return false;
        foreach (var canvas in panel.GetComponentsInParent<Canvas>(true))
            if (!canvas.isActiveAndEnabled) return false;
        float alpha = 1f;
        foreach (var group in panel.GetComponentsInParent<CanvasGroup>(true))
        {
            if (!group.isActiveAndEnabled) continue;
            alpha *= group.alpha;
            if (group.ignoreParentGroups) break;
        }
        return alpha > .01f;
    }

    void Apply()
    {
        if (instance != this) return;
        if (settings == null || !settings.policyEnabled)
        {
            if (wasEnabled) ReleaseCursor();
            wasEnabled = false; return;
        }
        wasEnabled = true;
        bool show = !focused || WantsVisibleCursor();
        Texture2D wanted = focused && show
            ? (MousePressed() && settings.pressedCursor != null ? settings.pressedCursor : settings.normalCursor)
            : null;
        Vector2 hotspot = wanted != null ? settings.cursorHotspot : Vector2.zero;
        if (wanted != null)
            hotspot = new Vector2(Mathf.Clamp(hotspot.x, 0, wanted.width - 1), Mathf.Clamp(hotspot.y, 0, wanted.height - 1));
        if (!cursorApplied || appliedTexture != wanted || appliedHotspot != hotspot || appliedMode != settings.cursorMode)
        {
            Cursor.SetCursor(wanted, hotspot, settings.cursorMode);
            appliedTexture = wanted; appliedHotspot = hotspot; appliedMode = settings.cursorMode; cursorApplied = true;
        }
        CursorLockMode state = !show && settings.confineDuringGameplay ? CursorLockMode.Confined : CursorLockMode.None;
        if (Cursor.lockState != state) Cursor.lockState = state;
        if (Cursor.visible != show) Cursor.visible = show;
    }
    static bool MousePressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null) return Mouse.current.leftButton.isPressed;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetMouseButton(0);
#else
        return false;
#endif
    }
    void ReleaseCursor()
    {
        Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        cursorApplied = false;
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
    }
    void OnDisable() { if (instance == this) ReleaseCursor(); }
    void OnApplicationQuit() { if (instance == this) ReleaseCursor(); }
    void OnDestroy()
    {
        SceneManager.sceneLoaded -= SceneLoaded;
        SceneManager.sceneUnloaded -= SceneUnloaded;
        if (instance == this) { ReleaseCursor(); instance = null; }
    }
}
