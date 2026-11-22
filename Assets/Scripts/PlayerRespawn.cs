using System;
using System.Collections;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(Health))]
[RequireComponent(typeof(Rigidbody2D))]
public class PlayerRespawn : MonoBehaviour
{
    [Header("Checkpoint")]
    [SerializeField] private Transform initialSpawnPoint;
    [SerializeField, Min(0f)] private float respawnDelay = 1f;
    [SerializeField, Min(0f)] private float respawnInvulnerability = 1.5f;
    [SerializeField] private Behaviour[] disableWhileDead = Array.Empty<Behaviour>();

    [Header("Death animation")]
    [SerializeField] private Animator playerAnimator;
    [SerializeField] private string deathState = "Base Layer.Player_Death";
    [SerializeField] private string idleState = "Base Layer.MVP_Idle";
    [SerializeField, Min(0.1f)] private float deathAnimationTimeout = 5f;

    [Header("Death menu")]
    [SerializeField] private GameObject deathMenu;
    [SerializeField] private UnityEngine.UI.Button restartButton;
    [SerializeField] private UnityEngine.UI.Button exitButton;
    [SerializeField] private string menuSceneName = "Menu";
    [SerializeField] private AudioSource deathMenuAudio;

    public event Action OnRespawned;
    public Vector2 CurrentRespawnPosition { get; private set; }
    public bool IsDead { get; private set; }

    private readonly List<Behaviour> disabledControls = new List<Behaviour>();
    private readonly List<UnityEngine.UI.GraphicRaycaster> disabledMenuRaycasters =
        new List<UnityEngine.UI.GraphicRaycaster>();
    private GameObject lastSelectedDeathOption;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;
    private Health health;
    private PlayerDash playerDash;
    private Rigidbody2D rb;
    private Coroutine deathSequence;
    private bool menuOpen;
    private bool loadingMenu;
    private float previousTimeScale;
    private bool previousAudioPause;

    private void Awake()
    {
        health = GetComponent<Health>();
        playerDash = GetComponentInChildren<PlayerDash>(true);
        rb = GetComponent<Rigidbody2D>();

        CurrentRespawnPosition = initialSpawnPoint != null
            ? (Vector2)initialSpawnPoint.position
            : (Vector2)transform.position;

        if (initialSpawnPoint == null)
            Debug.LogWarning($"{name}: PlayerRespawn has no Initial Spawn Point. Using the starting position.", this);

        if (HasDeathMenu())
            deathMenu.SetActive(false);
    }

    private void OnEnable()
    {
        health.OnDeath += HandleDeath;
        if (restartButton != null)
            restartButton.onClick.AddListener(RestartFromCheckpoint);
        if (exitButton != null)
            exitButton.onClick.AddListener(ExitToMenu);

        if (IsDead && !loadingMenu)
            deathSequence = StartCoroutine(ShowMenuAfterDeath());
    }

    private void OnDisable()
    {
        health.OnDeath -= HandleDeath;
        if (restartButton != null)
            restartButton.onClick.RemoveListener(RestartFromCheckpoint);
        if (exitButton != null)
            exitButton.onClick.RemoveListener(ExitToMenu);

        if (deathSequence != null)
        {
            StopCoroutine(deathSequence);
            deathSequence = null;
        }

        CloseDeathMenu();
    }

    private void LateUpdate()
    {
        if (menuOpen)
            KeepDeathMenuSelection();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus && menuOpen)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    public void SetCheckpoint(Vector2 position)
    {
        CurrentRespawnPosition = position;
    }

    private void HandleDeath()
    {
        if (IsDead)
            return;

        IsDead = true;

        // Ending an active dash may re-enable movement. Do it before locking controls.
        if (playerDash != null && playerDash.enabled)
        {
            disabledControls.Add(playerDash);
            playerDash.enabled = false;
        }

        foreach (Behaviour control in disableWhileDead)
        {
            if (control == null || !control.enabled || control == this ||
                control == health || control == playerAnimator)
                continue;

            disabledControls.Add(control);
            control.enabled = false;
        }

        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;
        rb.simulated = false;
        deathSequence = StartCoroutine(ShowMenuAfterDeath());
    }

    private IEnumerator ShowMenuAfterDeath()
    {
        int stateHash = Animator.StringToHash(deathState);
        if (playerAnimator != null && playerAnimator.isActiveAndEnabled &&
            playerAnimator.runtimeAnimatorController != null &&
            playerAnimator.HasState(0, stateHash))
        {
            if (playerDash != null)
                playerAnimator.ResetTrigger("Dash");

            playerAnimator.Play(stateHash, 0, 0f);
            float deadline = Time.realtimeSinceStartup + deathAnimationTimeout;
            do
            {
                yield return null;
                AnimatorStateInfo state = playerAnimator.GetCurrentAnimatorStateInfo(0);
                if (state.fullPathHash == stateHash && state.normalizedTime >= 1f)
                    break;
            } while (playerAnimator.isActiveAndEnabled && Time.realtimeSinceStartup < deadline);
        }
        else
        {
            Debug.LogWarning($"PlayerRespawn could not play {deathState}. Check Player Animator and Death State.", this);
            yield return new WaitForSecondsRealtime(respawnDelay);
        }

        deathSequence = null;
        if (!HasDeathMenu())
        {
            Debug.LogWarning("PlayerRespawn needs a separate Death Menu with both buttons. Respawning automatically.", this);
            Respawn();
            yield break;
        }

        previousTimeScale = Time.timeScale;
        previousAudioPause = AudioListener.pause;
        menuOpen = true;
        Time.timeScale = 0f;
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        // Keep EventSystem navigation active and disable pointer hits on this menu.
        foreach (var raycaster in deathMenu.GetComponentsInChildren<UnityEngine.UI.GraphicRaycaster>(true))
        {
            if (!raycaster.enabled)
                continue;

            disabledMenuRaycasters.Add(raycaster);
            raycaster.enabled = false;
        }

        if (deathMenuAudio != null)
            deathMenuAudio.ignoreListenerPause = true;

        AudioListener.pause = true;

        lastSelectedDeathOption = restartButton.gameObject;
        deathMenu.SetActive(true);
        KeepDeathMenuSelection();
    }

    private void KeepDeathMenuSelection()
    {
        var events = EventSystem.current;
        if (events == null || restartButton == null || exitButton == null)
            return;

        GameObject selected = events.currentSelectedGameObject;
        if (selected == restartButton.gameObject || selected == exitButton.gameObject)
        {
            lastSelectedDeathOption = selected;
            return;
        }

        events.SetSelectedGameObject(lastSelectedDeathOption != null
            ? lastSelectedDeathOption
            : restartButton.gameObject);
    }

    public void RestartFromCheckpoint()
    {
        if (menuOpen && !loadingMenu)
            Respawn();
    }

    public void ExitToMenu()
    {
        if (!menuOpen || loadingMenu)
            return;

        if (string.IsNullOrWhiteSpace(menuSceneName) ||
            !Application.CanStreamedLevelBeLoaded(menuSceneName))
        {
            Debug.LogError($"Add the '{menuSceneName}' scene to the active Build Profile.", this);
            return;
        }

        var load = SceneManager.LoadSceneAsync(menuSceneName, LoadSceneMode.Single);
        if (load == null)
            return;

        // Quitting from the death menu ends the run as "player_death" (uploaded), unlike quitting from pause.
        Echoes.RunStatistics.DemoRunTracker.AbandonCurrentRun("player_death");
        loadingMenu = true;
        CloseDeathMenu();
    }

    private bool HasDeathMenu()
    {
        return deathMenu != null && restartButton != null && exitButton != null &&
            !transform.IsChildOf(deathMenu.transform) &&
            restartButton.transform.IsChildOf(deathMenu.transform) &&
            exitButton.transform.IsChildOf(deathMenu.transform);
    }

    private void CloseDeathMenu()
    {
        if (!menuOpen)
            return;

        menuOpen = false;
        Time.timeScale = previousTimeScale;
        if (deathMenu != null)
            deathMenu.SetActive(false);

        AudioListener.pause = previousAudioPause;

        foreach (var raycaster in disabledMenuRaycasters)
        {
            if (raycaster != null)
                raycaster.enabled = true;
        }
        disabledMenuRaycasters.Clear();
        lastSelectedDeathOption = null;
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
    }

    private void Respawn()
    {
        CloseDeathMenu();

        Vector3 oldPosition = transform.position;
        Vector3 newPosition = new Vector3(
            CurrentRespawnPosition.x, CurrentRespawnPosition.y, oldPosition.z);

        rb.position = CurrentRespawnPosition;
        transform.position = newPosition;
        rb.simulated = true;
        rb.linearVelocity = Vector2.zero;
        rb.angularVelocity = 0f;
        CinemachineCore.OnTargetObjectWarped(transform, newPosition - oldPosition);

        int idleHash = Animator.StringToHash(idleState);
        if (playerAnimator != null && playerAnimator.isActiveAndEnabled &&
            playerAnimator.runtimeAnimatorController != null &&
            playerAnimator.HasState(0, idleHash))
        {
            playerAnimator.Play(idleHash, 0, 0f);
        }

        health.ResetHealth();
        health.SetInvulnerable(respawnInvulnerability);
        IsDead = false;
        foreach (Behaviour control in disabledControls)
        {
            if (control != null)
                control.enabled = true;
        }
        disabledControls.Clear();
        Echoes.RunStatistics.DemoRunTracker.NotifyRespawn(this);
        OnRespawned?.Invoke();
    }
}