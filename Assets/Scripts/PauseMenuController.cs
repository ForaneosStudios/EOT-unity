using UnityEngine;
using UnityEngine.SceneManagement;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DisallowMultipleComponent]
public class PauseMenuController : MonoBehaviour
{
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private string menuSceneName = "Menu";
    [SerializeField] private GameObject player;
    [SerializeField] private PlayerSoulAbsorption soulAbsorption;

    [Tooltip("Optional: drag Player Movement and Player Attack components here.")]
    [SerializeField] private Behaviour[] gameplayScripts = new Behaviour[0];

    [Header("Pause Sound")]
    [SerializeField] private AudioSource pauseAudio;
    [SerializeField] private AudioClip pauseOpenSound;

    public bool IsPaused { get; private set; }

    private bool loading;
    private float previousTimeScale = 1f;
    private bool previousAudioPause;
    private bool previousCursorVisible;
    private CursorLockMode previousCursorLock;
    private bool[] previouslyEnabled;

    private void Awake()
    {
        if (pausePanel == null)
        {
            Debug.LogError("Assign Pause Panel on PauseMenuController.", this);
            enabled = false;
            return;
        }

        if (transform == pausePanel.transform || transform.IsChildOf(pausePanel.transform))
        {
            Debug.LogError("Place PauseMenuController on a separate active PauseManager, outside PausePanel.", this);
            enabled = false;
            return;
        }

        if (soulAbsorption == null && player != null)
        {
            soulAbsorption = player.GetComponentInChildren<PlayerSoulAbsorption>(true);
        }

        if (gameplayScripts.Length == 0 && player != null)
        {
            var controls = new System.Collections.Generic.List<Behaviour>();
            foreach (MonoBehaviour script in player.GetComponents<MonoBehaviour>())
            {
                string typeName = script.GetType().Name;
                if (typeName == "PlayerMovement" || typeName == "PlayerAttack")
                    controls.Add(script);
            }

            gameplayScripts = controls.ToArray();
        }

        if (pauseAudio != null)
            pauseAudio.ignoreListenerPause = true;

        pausePanel.SetActive(false);
    }

    private void Update()
    {
        if (loading || DialogueEscapeGate.PauseBlocked) return;

        bool escapePressed = false;

#if ENABLE_INPUT_SYSTEM
        escapePressed = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        escapePressed = Input.GetKeyDown(KeyCode.Escape);
#endif

        if (escapePressed)
        {
            if (IsPaused) ResumeGame();
            else PauseGame();
        }
    }

    public void PauseGame()
    {
        if (IsPaused || loading || pausePanel == null || DialogueEscapeGate.PauseBlocked) return;

        // The soul interaction manages the player controls until it ends.
        if (soulAbsorption != null && soulAbsorption.IsInteractionActive)
            return;

        previousTimeScale = Time.timeScale;
        previousAudioPause = AudioListener.pause;
        previousCursorVisible = Cursor.visible;
        previousCursorLock = Cursor.lockState;
        previouslyEnabled = new bool[gameplayScripts.Length];

        for (int i = 0; i < gameplayScripts.Length; i++)
        {
            Behaviour script = gameplayScripts[i];
            if (script == null || script == this) continue;

            previouslyEnabled[i] = script.enabled;
            script.enabled = false;
        }

        IsPaused = true;
        pausePanel.SetActive(true);
        Time.timeScale = 0f;
        AudioListener.pause = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (pauseAudio != null && pauseOpenSound != null)
            pauseAudio.PlayOneShot(pauseOpenSound);
    }

    public void ResumeGame()
    {
        if (!IsPaused || loading) return;

        RestoreGameplay();

        if (pausePanel != null)
            pausePanel.SetActive(false);
    }

    public void ReturnToMenu()
    {
        if (loading) return;

        if (!Application.CanStreamedLevelBeLoaded(menuSceneName))
        {
            Debug.LogError("Enable scene " + menuSceneName + " in Build Profiles > Scene List.", this);
            return;
        }

        SceneLoadingScreen transition = GetComponent<SceneLoadingScreen>();
        if (transition == null)
        {
            Debug.LogError("Add SceneLoadingScreen to this PauseManager and assign its artwork.", this);
            return;
        }

        // Keep the old scene paused until the transition activates Menu.
        loading = true;
        if (!transition.TryLoadScene(menuSceneName))
            loading = false;
    }

    public void CancelMenuLoading()
    {
        loading = false;
    }

    private void RestoreGameplay()
    {
        Time.timeScale = previousTimeScale;
        AudioListener.pause = previousAudioPause;
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;

        if (previouslyEnabled != null)
        {
            for (int i = 0; i < gameplayScripts.Length && i < previouslyEnabled.Length; i++)
            {
                if (gameplayScripts[i] != null && gameplayScripts[i] != this)
                    gameplayScripts[i].enabled = previouslyEnabled[i];
            }
        }

        IsPaused = false;
    }

    private void OnDisable()
    {
        if (IsPaused)
        {
            RestoreGameplay();

            if (pausePanel != null)
                pausePanel.SetActive(false);
        }
    }
}
