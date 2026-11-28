using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(Animator))]
public sealed class PlayerSoulAbsorption : MonoBehaviour
{
    [Header("Player")]
    [SerializeField] private Health playerHealth;
    [SerializeField, Min(0.1f)] private float interactionRadius = 2.5f;

    [Header("Animator States")]
    [SerializeField] private string absorbState = "Base Layer.Player_AbsorbSoul";
    [SerializeField] private string failedAbsorbState;

    [Header("Absorption Timing")]
    [Tooltip("Target duration in seconds for the absorption animation only.")]
    [SerializeField, Min(0.2f)] private float absorptionDuration = .9f;

    [Header("Red Soul Sound")]
    [SerializeField] private AudioClip redSoulAbsorptionSound;
    [SerializeField, Range(0f, 1f)] private float redSoulSoundVolume = .55f;

    [Header("Ability Uses")]
    [SerializeField, Min(0)] private int failedAbsorptionUseLoss = 3;

    private const string AbsorptionSpeedParameter = "SoulAbsorptionSpeed";
    private float savedAnimatorSpeed;
    private bool ownsAnimatorSpeed;
    private bool absorptionSpeedAdjusted;

    [Header("UI")]
    [SerializeField] private GameObject promptPanel;
    [SerializeField] private TMP_Text promptText;
    [SerializeField] private Button confirmButton;
    [SerializeField] private Button cancelButton;
    [SerializeField] private TMP_Text abilityUsesText;
    [SerializeField] private TMP_Text interactionHint;

    private const string DoubleJumpMessage =
        "Doble salto desbloqueado\nPulsa Espacio de nuevo en el aire para saltar otra vez.";

    private const float DoubleJumpMessageDuration = 4f;

    private string savedHintText;
    private float unlockMessageUntil;
    private bool showingUnlockMessage;

    private static readonly Color SelectedColor =
        new Color32(113, 31, 32, 255);

    private static readonly Color UnselectedColor =
        new Color32(39, 35, 35, 255);

    [Header("Rewards")]
    [SerializeField]
    private UnityEvent<int> onSoulPointsEarned = new UnityEvent<int>();

    public string EquippedAbility { get; private set; }
    public int RemainingUses { get; private set; }

    public bool IsInteractionActive =>
        promptSoul != null || absorbing;

    private Animator animator;
    private PlayerMovement movement;
    private PlayerAttack attack;
    private PlayerDash dash;
    private PlayerParalysis paralysis;
    private Knockable knockable;
    private Rigidbody2D body;

    private SpecialSoul nearby;
    private SpecialSoul promptSoul;
    private SpecialSoul pending;

    private bool confirmSelected;
    private bool absorbing;
    private bool controlsLocked;

    private bool restoreMovement;
    private bool restoreAttack;
    private bool restoreDash;

    private bool rolledHeal;
    private string rolledAbilityName;
    private int rolledAbilityUses;

    private bool stateEntered;
    private int activeState;
    private float startedAt;
    private int observedHealth;

    [Header("Damage Cancellation")]
    [SerializeField] private string cancelReturnState = "Base Layer.MVP_Idle";

    // Unity controllers can retain a root machine name after a layer rename.
    // Keep a full-path hash because the existing timing code compares fullPathHash.
    private bool ResolveAbsorptionState(string requested, out int hash)
    {
        hash = 0;
        if (animator == null || animator.runtimeAnimatorController == null || string.IsNullOrWhiteSpace(requested)) return false;
        int dot = requested.IndexOf('.');
        string suffix = dot >= 0 ? requested.Substring(dot + 1) : requested;
        string[] paths = { requested, "Base Layer." + suffix, animator.GetLayerName(0) + "." + suffix };
        foreach (string path in paths)
        {
            int candidate = Animator.StringToHash(path);
            if (animator.HasState(0, candidate)) { hash = candidate; return true; }
        }
        return false;
    }

    private void Awake()
    {
        animator = GetComponent<Animator>();

        if (playerHealth == null)
            playerHealth = GetComponentInParent<Health>();

        if (playerHealth != null)
        {
            movement = playerHealth.GetComponent<PlayerMovement>();
            attack = playerHealth.GetComponent<PlayerAttack>();
            dash = playerHealth.GetComponent<PlayerDash>();
            paralysis = playerHealth.GetComponent<PlayerParalysis>();
            knockable = playerHealth.GetComponent<Knockable>();
            body = playerHealth.GetComponent<Rigidbody2D>();
        }

        SetPromptVisible(false);
        SetHintVisible(false);

        ConfigureChoice(confirmButton);
        ConfigureChoice(cancelButton);

        RefreshAbilityHUD();
    }

    private void OnEnable()
    {
        if (playerHealth != null)
        {
            observedHealth = playerHealth.CurrentHealth;
            playerHealth.OnHealthChanged += HandleHealthChanged;
            playerHealth.OnDeath += HandlePlayerDeath;
        }

        if (confirmButton != null)
            confirmButton.onClick.AddListener(ConfirmAbsorption);

        if (cancelButton != null)
            cancelButton.onClick.AddListener(CancelPrompt);
    }

    private void OnDisable()
    {
        if (playerHealth != null)
        {
            playerHealth.OnHealthChanged -= HandleHealthChanged;
            playerHealth.OnDeath -= HandlePlayerDeath;
        }

        if (confirmButton != null)
            confirmButton.onClick.RemoveListener(ConfirmAbsorption);

        if (cancelButton != null)
            cancelButton.onClick.RemoveListener(CancelPrompt);

        AbortAbsorption();

        promptSoul = null;

        ClearUnlockMessage();
        SetPromptVisible(false);
        SetHintVisible(false);
    }

    private void HandleHealthChanged(int current, int maximum)
    {
        bool lostHealth = current < observedHealth;
        observedHealth = current;
        if (lostHealth && IsInteractionActive)
            CancelInteractionFromDamage(current > 0);
    }

    private void HandlePlayerDeath()
    {
        if (IsInteractionActive)
            CancelInteractionFromDamage(false);
    }

    private void CancelInteractionFromDamage(bool survived)
    {
        bool wasAbsorbing = absorbing;
        bool ownedAnimation = wasAbsorbing && animator != null &&
            (!stateEntered || animator.GetCurrentAnimatorStateInfo(0).fullPathHash == activeState ||
             (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).fullPathHash == activeState));

        if (wasAbsorbing) StopAbsorptionSounds();
        RestoreAbsorptionSpeed();
        // Clear this first: a late FinishAbsorption event cannot award the soul.
        absorbing = false;
        promptSoul = null;
        nearby = null;
        if (pending != null) pending.Release();
        pending = null;
        stateEntered = false;
        rolledHeal = false;
        rolledAbilityName = string.Empty;
        rolledAbilityUses = 0;
        SetPromptVisible(false);
        ClearUnlockMessage();
        SetHintVisible(false);

        // Health emits OnHealthChanged before setting IsDead on a lethal hit.
        // Never enable controls or play Idle when current health has reached zero.
        if (!survived || playerHealth == null || playerHealth.IsDead) return;
        if (ownedAnimation && animator.isActiveAndEnabled &&
            !string.IsNullOrWhiteSpace(cancelReturnState))
        {
            int idle = Animator.StringToHash(cancelReturnState);
            if (animator.HasState(0, idle)) animator.Play(idle, 0, 0f);
        }
        RestoreControlsWhenReady();
    }

    private void StopAbsorptionSounds()
    {
        if (animator == null) return;
        var sounds = new System.Collections.Generic.HashSet<AudioClip>();
        if (animator.GetCurrentAnimatorStateInfo(0).fullPathHash == activeState)
            AddEventSounds(animator.GetCurrentAnimatorClipInfo(0), sounds);
        if (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).fullPathHash == activeState)
            AddEventSounds(animator.GetNextAnimatorClipInfo(0), sounds);
        if (sounds.Count == 0) return;
        // The installed PlayerSfx pool uses clip + Play on dedicated child voices.
        // Stop only absorption event clips, preserving hit sounds and other SFX.
        foreach (AudioSource source in GetComponentsInChildren<AudioSource>(true))
            if (source.clip != null && sounds.Contains(source.clip)) source.Stop();
    }

    private static void AddEventSounds(AnimatorClipInfo[] clips,
        System.Collections.Generic.HashSet<AudioClip> sounds)
    {
        foreach (var clip in clips)
            if (clip.clip != null)
                foreach (AnimationEvent e in clip.clip.events)
                    if (e.functionName == "PlayClip" && e.objectReferenceParameter is AudioClip sound)
                        sounds.Add(sound);
    }

    private void Update()
    {
        if (showingUnlockMessage &&
            Time.unscaledTime >= unlockMessageUntil)
        {
            ClearUnlockMessage();
            SetHintVisible(false);
        }

        if (absorbing)
        {
            WatchAbsorption();
            return;
        }

        if (Time.timeScale <= 0f)
        {
            if (promptSoul != null)
                CancelPrompt();

            SetHintVisible(false);
            return;
        }

        if (promptSoul != null)
        {
            UpdatePrompt();
            return;
        }

        // El alma puede desaparecer mientras el diálogo está abierto.
        SetPromptVisible(false);
        RestoreControlsWhenReady();

        nearby = playerHealth != null && !playerHealth.IsDead
            ? SpecialSoul.FindNearest(
                playerHealth.transform.position,
                interactionRadius
            )
            : null;

        bool canOpen = nearby != null && CanOpenPrompt();

        SetHintVisible(canOpen);

        if (canOpen && ReadInput().Open)
            OpenPrompt();
    }

    private bool CanOpenPrompt()
    {
        return !absorbing &&
               !controlsLocked &&
               playerHealth != null &&
               !playerHealth.IsDead &&
               animator.isActiveAndEnabled &&
               animator.runtimeAnimatorController != null &&
               promptPanel != null &&
               promptText != null &&
               confirmButton != null &&
               cancelButton != null &&
               (movement == null ||
                (movement.isActiveAndEnabled && movement.IsGrounded)) &&
               (dash == null || !dash.IsDashing) &&
               (paralysis == null || !paralysis.IsParalyzed) &&
               (knockable == null || !knockable.IsStunned);
    }

    private void OpenPrompt()
    {
        promptSoul = nearby;

        LockControls();
        SetHintVisible(false);

        if (promptSoul.IsHealingSoul)
        {
            promptText.text =
                $"¿Absorber el alma roja?\nRecupera {promptSoul.HealAmount} punto(s) de vida.";
        }
        else if (promptSoul.UnlocksDoubleJump)
        {
            promptText.text =
                "¿Absorber el alma azul?\nDesbloquea el doble salto.";
        }
        else
        {
            promptText.text =
                "¿Absorber esta alma?\nPodrías obtener su poder… o perder parte del tuyo.";
        }

        SetPromptVisible(true);

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        SelectChoice(false);
    }

    private void UpdatePrompt()
    {
        if (!CanConfirm())
        {
            CancelPrompt();
            return;
        }

        PromptInput input = ReadInput();

        if (input.Left)
            SelectChoice(true);
        else if (input.Right)
            SelectChoice(false);

        if (input.Submit)
        {
            if (confirmSelected)
                ConfirmAbsorption();
            else
                CancelPrompt();
        }
    }

    private bool CanConfirm()
    {
        if (absorbing ||
            promptSoul == null ||
            !promptSoul.isActiveAndEnabled ||
            playerHealth == null ||
            playerHealth.IsDead ||
            (paralysis != null && paralysis.IsParalyzed) ||
            (knockable != null && knockable.IsStunned))
        {
            return false;
        }

        Vector2 offset =
            promptSoul.transform.position - playerHealth.transform.position;

        return offset.sqrMagnitude <=
               interactionRadius * interactionRadius;
    }

    private void SelectChoice(bool yes)
    {
        confirmSelected = yes;

        SetChoiceColor(confirmButton, yes);
        SetChoiceColor(cancelButton, !yes);
    }

    private static void ConfigureChoice(Button button)
    {
        if (button == null)
            return;

        // Evita eventos Submit duplicados.
        Navigation navigation = button.navigation;
        navigation.mode = Navigation.Mode.None;

        button.navigation = navigation;
        button.transition = Selectable.Transition.None;
    }

    private static void SetChoiceColor(
        Button button,
        bool selected)
    {
        if (button != null && button.targetGraphic != null)
        {
            button.targetGraphic.color =
                selected ? SelectedColor : UnselectedColor;
        }
    }

    private struct PromptInput
    {
        public bool Open;
        public bool Left;
        public bool Right;
        public bool Submit;
    }

    private static PromptInput ReadInput()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;

        if (keyboard != null)
        {
            return new PromptInput
            {
                Open = keyboard.eKey.wasPressedThisFrame,

                Left =
                    keyboard.aKey.wasPressedThisFrame ||
                    keyboard.leftArrowKey.wasPressedThisFrame,

                Right =
                    keyboard.dKey.wasPressedThisFrame ||
                    keyboard.rightArrowKey.wasPressedThisFrame,

                Submit =
                    keyboard.enterKey.wasPressedThisFrame ||
                    keyboard.numpadEnterKey.wasPressedThisFrame
            };
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        return new PromptInput
        {
            Open = Input.GetKeyDown(KeyCode.E),

            Left =
                Input.GetKeyDown(KeyCode.A) ||
                Input.GetKeyDown(KeyCode.LeftArrow),

            Right =
                Input.GetKeyDown(KeyCode.D) ||
                Input.GetKeyDown(KeyCode.RightArrow),

            Submit =
                Input.GetKeyDown(KeyCode.Return) ||
                Input.GetKeyDown(KeyCode.KeypadEnter)
        };
#else
        return default;
#endif
    }

    public void CancelPrompt()
    {
        if (absorbing)
            return;

        promptSoul = null;

        SetPromptVisible(false);
        RestoreControlsWhenReady();
    }

    public void ConfirmAbsorption()
    {
        if (!CanConfirm())
            return;

        bool healingSoul = promptSoul.IsHealingSoul;
        bool unlocksDoubleJump = promptSoul.UnlocksDoubleJump;

        if (unlocksDoubleJump && movement == null)
        {
            Debug.LogWarning(
                "PlayerSoulAbsorption: el alma azul requiere PlayerMovement en el jugador.",
                this
            );
            return;
        }

        // Las almas rojas no necesitan un contador de puntos.
        if (!healingSoul &&
            !unlocksDoubleJump &&
            !HasSoulPointsReceiver())
        {
            Debug.LogWarning(
                "PlayerSoulAbsorption: conecta On Soul Points Earned al contador del jugador.",
                this
            );
            return;
        }

        rolledHeal = false;
        rolledAbilityName = string.Empty;
        rolledAbilityUses = 0;

        if (!unlocksDoubleJump)
        {
            promptSoul.RollRewards(
                out rolledHeal,
                out rolledAbilityName,
                out rolledAbilityUses
            );
        }

        if (healingSoul)
        {
            if (!promptSoul.TryReserve()) { CancelPrompt(); return; }
            pending = promptSoul; promptSoul = null;
            absorbing = true; stateEntered = false;
            SetPromptVisible(false);
            PlayRedSoulSound();
            FinishAbsorption();
            return;
        }

        // Non-healing souls keep their success/failure animation.
        bool failed =
            !healingSoul &&
            !unlocksDoubleJump &&
            string.IsNullOrWhiteSpace(rolledAbilityName);

        string state =
            failed && !string.IsNullOrWhiteSpace(failedAbsorbState)
            ? failedAbsorbState
            : absorbState;

        if (!ResolveAbsorptionState(state, out activeState))
        {
            Debug.LogWarning($"PlayerSoulAbsorption: no se encontró el estado '{state}' en la capa 0. Revisa el Animator asignado.", this);
            return;
        }

        if (!promptSoul.TryReserve())
        {
            CancelPrompt();
            return;
        }

        pending = promptSoul;
        promptSoul = null;

        absorbing = true;
        stateEntered = false;
        startedAt = Time.time;

        SetPromptVisible(false);
        ownsAnimatorSpeed = false;
        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.name == AbsorptionSpeedParameter &&
                parameter.type == AnimatorControllerParameterType.Float)
            {
                savedAnimatorSpeed = animator.GetFloat(AbsorptionSpeedParameter);
                animator.SetFloat(AbsorptionSpeedParameter, 1f);
                ownsAnimatorSpeed = true;
                break;
            }
        }
        absorptionSpeedAdjusted = false;
        animator.Play(activeState, 0, 0f);
    }

    private void PlayRedSoulSound()
    {
        AudioClip clip = redSoulAbsorptionSound != null ? redSoulAbsorptionSound :
            Resources.Load<AudioClip>("CombatPolish/RedSoulAbsorb");
        if (clip == null) return;
        var voice = new GameObject("RedSoulAbsorptionSound");
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(voice, gameObject.scene);
        var audio = voice.AddComponent<AudioSource>();
        audio.playOnAwake = false; audio.spatialBlend = 0f;
        audio.volume = redSoulSoundVolume; audio.clip = clip; audio.Play();
        Destroy(voice, clip.length + .1f);
    }

    private bool HasSoulPointsReceiver()
    {
        for (int i = 0;
             i < onSoulPointsEarned.GetPersistentEventCount();
             i++)
        {
            if (onSoulPointsEarned.GetPersistentTarget(i) != null &&
                !string.IsNullOrEmpty(
                    onSoulPointsEarned.GetPersistentMethodName(i)
                ) &&
                onSoulPointsEarned.GetPersistentListenerState(i) !=
                    UnityEventCallState.Off)
            {
                return true;
            }
        }

        return false;
    }

    private void WatchAbsorption()
    {
        if (pending == null ||
            playerHealth == null ||
            playerHealth.IsDead ||
            animator == null || !animator.isActiveAndEnabled ||
            (paralysis != null && paralysis.IsParalyzed) ||
            (knockable != null && knockable.IsStunned))
        {
            AbortAbsorption();
            return;
        }

        AnimatorStateInfo state =
            animator.GetCurrentAnimatorStateInfo(0);

        // A state/transition must never hold the player past the chosen duration.
        if ((stateEntered || state.fullPathHash == activeState) &&
            Time.time - startedAt >= Mathf.Max(.2f, absorptionDuration) + .08f)
        { FinishAbsorption(); return; }

        if (state.fullPathHash == activeState)
        {
            stateEntered = true;
            if (!absorptionSpeedAdjusted)
            {
                // The editor tool binds this multiplier only to the two absorption states.
                // Global Animator.speed remains available to paralysis and other systems.
                float duration = Mathf.Max(0.2f, absorptionDuration);
                if (ownsAnimatorSpeed && state.length > 0f && !float.IsInfinity(state.length))
                    animator.SetFloat(AbsorptionSpeedParameter, state.length / duration);
                absorptionSpeedAdjusted = true;
            }

            if (state.normalizedTime >= 1f)
            {
                // A FinishAbsorption event exactly at clip end can be skipped by a transition.
                FinishAbsorption();
            }

            return;
        }

        if (stateEntered)
        {
            AbortAbsorption();
        }
        else if (Time.time - startedAt > 0.5f)
        {
            AbortAbsorption();
        }
    }

    // Animation Event del clip, colocado antes de su final.
    public void FinishAbsorption()
    {
        if (!absorbing ||
            pending == null ||
            playerHealth == null ||
            playerHealth.IsDead)
        {
            return;
        }

        SpecialSoul soul = pending;

        bool healingSoul = soul.IsHealingSoul;
        bool unlocksDoubleJump = soul.UnlocksDoubleJump;

        bool missingReceiver =
            !healingSoul &&
            !unlocksDoubleJump &&
            !HasSoulPointsReceiver();

        if ((unlocksDoubleJump && movement == null) ||
            missingReceiver ||
            (paralysis != null && paralysis.IsParalyzed))
        {
            AbortAbsorption();
            return;
        }

        pending = null;
        absorbing = false;
        EndAbsorptionAnimation();

        // Alma roja: cura sin modificar la habilidad ni sus usos.
        if (healingSoul)
        {
            playerHealth.Heal(soul.HealAmount);
            Echoes.RunStatistics.DemoRunTracker.NotifySoulAbsorbed(soul, true, 0);

            Destroy(soul.gameObject);
            RestoreControls();
            return;
        }

        // Alma azul: desbloquea el doble salto.
        if (unlocksDoubleJump)
        {
            bool justUnlocked = movement.UnlockDoubleJump();
            Echoes.RunStatistics.DemoRunTracker.NotifySoulAbsorbed(soul, true, 0);

            Destroy(soul.gameObject);
            RestoreControls();

            if (justUnlocked)
                ShowUnlockMessage();

            return;
        }

        // Otras almas: conservan las recompensas originales.
        bool gainedAbility =
            !string.IsNullOrWhiteSpace(rolledAbilityName);

        if (gainedAbility)
        {
            // One shared charge pool; the newly compatible soul equips its ability.
            EquippedAbility = rolledAbilityName;
            RemainingUses = (int)System.Math.Min(int.MaxValue,
                (long)RemainingUses + Mathf.Max(0, rolledAbilityUses));
        }
        else
        {
            RemainingUses = Mathf.Max(0, RemainingUses - Mathf.Max(0, failedAbsorptionUseLoss));
        }
        if (RemainingUses == 0) EquippedAbility = string.Empty;

        if (rolledHeal)
            playerHealth.Heal(soul.HealAmount);

        int points = soul.SoulPoints;
        Echoes.RunStatistics.DemoRunTracker.NotifySoulAbsorbed(soul, gainedAbility, points);

        Destroy(soul.gameObject);

        RefreshAbilityHUD();
        RestoreControls();

        onSoulPointsEarned.Invoke(points);
    }

    public bool TrySpendAbilityUse()
    {
        if (absorbing ||
            promptSoul != null ||
            RemainingUses <= 0 ||
            playerHealth == null ||
            playerHealth.IsDead ||
            (paralysis != null && paralysis.IsParalyzed))
        {
            return false;
        }

        RemainingUses--;

        if (RemainingUses == 0)
            EquippedAbility = string.Empty;

        RefreshAbilityHUD();
        return true;
    }

    private void RestoreAbsorptionSpeed()
    {
        if (!ownsAnimatorSpeed) return;
        ownsAnimatorSpeed = false;
        if (animator != null) animator.SetFloat(AbsorptionSpeedParameter, savedAnimatorSpeed);
    }

    private void EndAbsorptionAnimation()
    {
        RestoreAbsorptionSpeed();
        if (animator == null || !animator.isActiveAndEnabled) return;
        bool ownedState = animator.GetCurrentAnimatorStateInfo(0).fullPathHash == activeState ||
            (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).fullPathHash == activeState);
        if (!ownedState) return;
        if (!string.IsNullOrWhiteSpace(cancelReturnState))
        {
            int idle = Animator.StringToHash(cancelReturnState);
            if (animator.HasState(0, idle)) animator.Play(idle, 0, 0f);
        }
    }

    private void AbortAbsorption()
    {
        EndAbsorptionAnimation();
        if (pending != null)
            pending.Release();

        pending = null;
        absorbing = false;

        RestoreControlsWhenReady();
    }

    private void RestoreControlsWhenReady()
    {
        if (playerHealth != null &&
            !playerHealth.IsDead &&
            playerHealth.CurrentHealth > 0 &&
            (paralysis == null || !paralysis.IsParalyzed))
        {
            RestoreControls();
        }
    }

    private void LockControls()
    {
        controlsLocked = true;

        restoreMovement = movement != null && movement.enabled;
        restoreAttack = attack != null && attack.enabled;
        restoreDash = dash != null && dash.enabled;

        if (movement != null)
            movement.enabled = false;

        if (attack != null)
            attack.enabled = false;

        if (dash != null)
            dash.enabled = false;

        if (body != null)
            body.linearVelocity = new Vector2(0f, body.linearVelocity.y);

        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.type == AnimatorControllerParameterType.Bool &&
                (parameter.name == "Walking" ||
                 parameter.name == "MVP_Running"))
            {
                animator.SetBool(parameter.nameHash, false);
            }
        }
    }

    private void RestoreControls()
    {
        if (!controlsLocked)
            return;

        controlsLocked = false;

        if (movement != null)
            movement.enabled = restoreMovement;

        if (attack != null)
            attack.enabled = restoreAttack;

        if (dash != null)
            dash.enabled = restoreDash;
    }

    private void SetPromptVisible(bool visible)
    {
        if (promptPanel != null &&
            promptPanel.activeSelf != visible)
        {
            promptPanel.SetActive(visible);
        }
    }

    private void SetHintVisible(bool visible)
    {
        bool showHint = visible || showingUnlockMessage;

        if (interactionHint != null &&
            interactionHint.gameObject.activeSelf != showHint)
        {
            interactionHint.gameObject.SetActive(showHint);
        }
    }

    private void ShowUnlockMessage()
    {
        if (interactionHint == null)
            return;

        savedHintText = interactionHint.text;
        interactionHint.text = DoubleJumpMessage;

        unlockMessageUntil =
            Time.unscaledTime + DoubleJumpMessageDuration;

        showingUnlockMessage = true;
        SetHintVisible(true);
    }

    private void ClearUnlockMessage()
    {
        if (!showingUnlockMessage)
            return;

        showingUnlockMessage = false;

        if (interactionHint != null)
            interactionHint.text = savedHintText;
    }

    private void RefreshAbilityHUD()
    {
        if (abilityUsesText == null)
            return;

        abilityUsesText.text = RemainingUses > 0
            ? $"{EquippedAbility} · Usos: {RemainingUses}"
            : "Sin habilidad equipada";
    }
}