using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public sealed class InfernalGazeZone2D : MonoBehaviour
{
    [Header("Player")]
    public Rigidbody2D player;
    public Health playerHealth;
    public Collider2D playerCollider;
    public Transform entranceSpawn;
    public bool saveEntranceCheckpoint = true;
    [Header("Room - local coordinates")]
    [Min(40f)] public float length = 160f;
    [Min(0.1f)] public float safeEntranceLength = 8f;
    public InfernalCover2D[] covers;
    [Header("Eye rhythm - direct tracking")]
    [Tooltip("Keep the eye cycle independent of noise and pattern completion speed.")]
    public bool fixedEyeRhythm = true;
    [Min(0.2f)] public float restSeconds = 4f;
    [Min(0.2f)] public float warningSeconds = 3f;
    [Min(0.2f)] public float searchSeconds = 2.5f;
    [Min(0.2f)] public float gazeHalfWidth = 1.1f;
    [Header("Breath challenge - optional upgrade")]
    public InfernalBreathChallenge2D breathChallenge;
    [Tooltip("Seconds to hold the player after completing the breathing pattern. Zero releases immediately and closes the eye.")]
    [Min(0f)] public float breathSuccessHoldSeconds = .15f;
    private float breathSuccessElapsed;
    private bool breathLocked;
    [Header("Noise")]
    public LayerMask noiseGroundLayers;
    [Min(0.1f)] public float runningSpeedThreshold = 6f;
    [Min(0f)] public float runningNoisePerSecond = 0.32f;
    [Min(0f)] public float dashNoise = 0.70f;
    [Min(0f)] public float jumpNoise = 0.30f;
    [Min(0f)] public float landingNoise = 0.10f;
    [Min(0f)] public float noiseDecayPerSecond = 0.14f;
    [Range(0.1f, 1f)] public float noiseWakeThreshold = 0.60f;
    [Min(0f)] public float noiseChargeMultiplier = 1.2f;
    [Header("Immediate noise detection")]
    public bool detectAtFullNoise = true;
    public bool quickCrush = true;
    [Min(.02f)] public float quickWindupSeconds = .07f;
    [Min(.02f)] public float quickFallSeconds = .14f;
    public InfernalCrushReaction2D crushReaction;
    private bool detectionLatched, awaitingRespawn;
    public string detectedText = "TE HA DETECTADO";
    [Header("Crush")]
    [Min(0.05f)] public float fistWindup = 0.45f;
    [Min(0.05f)] public float fistFallSeconds = 0.28f;
    public MonoBehaviour[] controlsToDisable;
    [Header("Visuals")]
    public Transform giant;
    public Transform eyeAnchor;
    public SpriteRenderer eyeGlow;
    public SpriteRenderer fist;
    public SpriteRenderer impactFlash;
    public SpriteRenderer groundSpot;
    public SpriteRenderer eyeLid;
    public SpriteRenderer chargeGlow;
    public InfernalStealthUI2D ui;
    public bool showStealthHUD = true;
    [Header("Optional sound clips")]
    public AudioSource audioSource;
    public AudioClip warningSound;
    public AudioClip detectedSound;
    public AudioClip impactSound;
    [Header("Events")]
    public UnityEvent onEntered = new UnityEvent();
    public UnityEvent onDetected = new UnityEvent();
    public UnityEvent onCrushed = new UnityEvent();
    public UnityEvent onCleared = new UnityEvent();

    public bool IsHidden { get; private set; }
    public bool PlayerInRoom { get; private set; }
    public bool IsCaught => caught;
    public bool IsCleared => cleared;
    public bool EyeIsOpen => active && phase == Phase.Searching && !InSafeEntrance;
    public bool InSafeEntrance { get; private set; }
    public float Noise01 => detectionLatched ? 1f : noise;
    public float EyeProgress01 => detectionLatched ? 1f : phase == Phase.Warning ? Mathf.Clamp01(phaseTime / Mathf.Max(.2f, warningSeconds)) : phase == Phase.Searching ? 1f : 0f;
    public string StatusText => detectionLatched || caught ? detectedText : InSafeEntrance ? "REFUGIO DEL PRISIONERO" : phase == Phase.Searching ? "EL OJO ESTÁ ABIERTO" : phase == Phase.Warning ? "EL OJO ESTÁ DESPERTANDO" : "EL OJO ESTÁ CERRADO";
    private enum Phase { Rest, Warning, Searching }
    private Phase phase;
    private float phaseTime, noise;
    private bool active, caught, cleared, wasGrounded, wasDashing;
    private float lastVerticalSpeed;
    private PlayerMovement movement;
    private PlayerDash dash;
    public Animator playerAnimator;
    private bool hasRunParameter;
    private InfernalGazeBeam2D beam;
    private Coroutine crush;
    private readonly List<MonoBehaviour> lockedControls = new List<MonoBehaviour>();
    private readonly List<bool> enabledBefore = new List<bool>();
    private RigidbodyConstraints2D oldConstraints;
    private bool bodyLocked;
    private Vector3 eyeBase;
    private Vector3 giantBase;
    private readonly Color warningColor = new Color(1f, 0.57f, 0.12f);
    private readonly Color dangerColor = new Color(1f, 0.12f, 0.09f);

    private void Awake()
    {
        if (crushReaction == null) crushReaction = GetComponent<InfernalCrushReaction2D>();
        if (breathChallenge == null) breathChallenge = GetComponent<InfernalBreathChallenge2D>();
        if (player != null)
        {
            if (playerHealth == null) playerHealth = player.GetComponent<Health>();
            if (playerCollider == null)
                foreach (Collider2D c in player.GetComponents<Collider2D>())
                    if (!c.isTrigger) { playerCollider = c; break; }
        }
        if (player != null)
        {
            movement = player.GetComponent<PlayerMovement>();
            dash = player.GetComponent<PlayerDash>();
            if (playerAnimator == null) playerAnimator = player.GetComponentInChildren<Animator>();
        }
        if (noiseGroundLayers.value == 0) noiseGroundLayers = LayerMask.GetMask("Ground");
        if (playerAnimator != null)
            foreach (var parameter in playerAnimator.parameters)
                if (parameter.name == "MVP_Running" && parameter.type == AnimatorControllerParameterType.Bool) hasRunParameter = true;
        if (eyeGlow != null) eyeBase = eyeGlow.transform.localPosition;
        if (giant != null) giantBase = giant.localPosition;
        var beamObject = new GameObject("MovingGazeCone");
        beamObject.transform.SetParent(transform, false);
        beam = beamObject.AddComponent<InfernalGazeBeam2D>();
        beam.Initialize(eyeGlow != null ? eyeGlow.sortingLayerID : 0,
            eyeGlow != null ? eyeGlow.sortingOrder + 110 : 30);
        HideVisuals();
    }
    private void OnEnable()
    {
        if (playerHealth != null)
        {
            playerHealth.OnDeath += PlayerDied;
            playerHealth.OnHealthChanged += HealthChanged;
        }
    }
    private void OnDisable()
    {
        if (playerHealth != null)
        {
            playerHealth.OnDeath -= PlayerDied;
            playerHealth.OnHealthChanged -= HealthChanged;
        }
        if (crush != null) StopCoroutine(crush);
        crush = null;
        EndBreath();
        ReleasePlayer();
        active = caught = false;
        detectionLatched = awaitingRespawn = false;
        if (crushReaction != null) crushReaction.EndReaction();
        HideVisuals();
    }
    private void HealthChanged(int current, int maximum)
    {
        // Health signals zero before OnDeath. Release first so PlayerRespawn can
        // record and disable the normal controls, even on an unrelated lethal hit.
        if (current <= 0)
        {
            awaitingRespawn = true;
            if (crushReaction != null) crushReaction.EndReaction();
            EndBreath(); if (bodyLocked) ReleasePlayer();
        }
        else if (awaitingRespawn)
        {
            // Health.ResetHealth signals after the respawn position was restored.
            detectionLatched = awaitingRespawn = false; caught = active = cleared = false;
            phase = Phase.Rest; phaseTime = noise = 0f;
            InSafeEntrance = false; PlayerInRoom = false;
            HideVisuals();
        }
    }
    private void PlayerDied()
    {
        if (crush != null) StopCoroutine(crush);
        crush = null;
        EndBreath();
        ReleasePlayer();
        if (crushReaction != null) crushReaction.EndReaction();
        active = cleared = false;
        if (!detectionLatched) { caught = false; noise = 0f; }
        // Keep the detection latch through death; clear only on restored health.
        HideVisuals();
    }
    private void Update()
    {
        if (player == null || playerHealth == null || playerCollider == null || playerHealth.IsDead || Time.timeScale <= 0f) return;
        if (caught || detectionLatched) return;
        Vector3 p = transform.InverseTransformPoint(player.position);
        PlayerInRoom = p.x >= 0f && p.x <= length && p.y > -6f && p.y < 28f;
        if (!PlayerInRoom)
        {
            EndBreath();
            active = false; noise = 0f;
            if (!caught) HideVisuals();
            return;
        }
        if (caught) return;
        if (p.x >= length - 4f)
        {
            if (!cleared)
            {
                EndBreath();
                cleared = true; active = false;
                HideVisuals(); onCleared.Invoke();
            }
            return;
        }
        if (cleared && p.x > safeEntranceLength) return;
        if (!active)
        {
            cleared = false; active = true; phase = Phase.Rest;
            phaseTime = noise = 0f;
            wasGrounded = movement != null && movement.IsGrounded;
            wasDashing = dash != null && dash.IsDashing;
            lastVerticalSpeed = player.linearVelocity.y;
            if (saveEntranceCheckpoint && entranceSpawn != null)
                player.GetComponent<PlayerRespawn>()?.SetCheckpoint(entranceSpawn.position);
            onEntered.Invoke();
        }
        InSafeEntrance = p.x < safeEntranceLength;
        IsHidden = InSafeEntrance || ProtectedByCover();
        if (giant != null)
        {
            float x = Mathf.Clamp(p.x + 3f, safeEntranceLength + 7f, length - 9f);
            giant.localPosition = new Vector3(Mathf.Lerp(giant.localPosition.x, x, 1f - Mathf.Exp(-Time.deltaTime * .8f)), giantBase.y + Mathf.Sin(Time.time * .7f) * .045f, giantBase.z);
        }
        if (InSafeEntrance || (ui != null && ui.IsDialogueOpen))
        {
            EndBreath();
            phase = Phase.Rest; phaseTime = 0f;
            // Safety prevents the giant from opening, but does not erase the noise meter.
            UpdateNoise();
            UpdateVisuals(); return;
        }
        UpdateNoise();
        if (NoiseCanCatchNow && noise >= 1f)
        { noise = 1f; CatchPlayer(); return; }
        phaseTime += Time.deltaTime * (!fixedEyeRhythm && phase == Phase.Warning ? 1f + noise * noiseChargeMultiplier : 1f);
        if (phase == Phase.Rest && (phaseTime >= Mathf.Max(.2f, restSeconds) || (!fixedEyeRhythm && noise >= noiseWakeThreshold)))
        { phase = Phase.Warning; phaseTime = 0f; Play(warningSound); }
        else if (phase == Phase.Warning && phaseTime >= Mathf.Max(.2f, warningSeconds))
        {
            phase = Phase.Searching; phaseTime = 0f;
            if (IsHidden && breathChallenge != null && breathChallenge.isActiveAndEnabled)
            {
                LockPlayer(); breathLocked = true;
                SetPlayerIdle();
                breathChallenge.BeginChallenge();
            }
        }
        else if (phase == Phase.Searching && phaseTime >= SearchDuration)
        { EndBreath(); phase = Phase.Rest; phaseTime = 0f; }
        if (breathLocked && breathChallenge != null)
        {
            breathChallenge.TickChallenge(Time.deltaTime);
            if (breathChallenge.Failed) { CatchPlayer(); return; }
            if (breathChallenge.Succeeded)
            {
                breathSuccessElapsed += Time.deltaTime;
                if (breathSuccessElapsed >= Mathf.Max(0f, breathSuccessHoldSeconds))
                {
                    // Release promptly, but keep the next opening on its original schedule.
                    float remainingSearch = fixedEyeRhythm ? Mathf.Max(0f, SearchDuration - phaseTime) : 0f;
                    EndBreath(); phase = Phase.Rest; phaseTime = -remainingSearch;
                }
            }
        }
        UpdateVisuals();
        // No exposure grace period and no moving scan to outrun.
        if (phase == Phase.Searching && !IsHidden)
        { CatchPlayer(); }
    }
    public void AddNoise(float amount)
    { if (PlayerInRoom && !caught && !detectionLatched) noise = Mathf.Clamp01(noise + Mathf.Max(0f, amount)); }
    private void UpdateNoise()
    {
        if (caught || detectionLatched) return;
        if (noise >= 1f && !fixedEyeRhythm && detectAtFullNoise && !InSafeEntrance) return;
        bool grounded = (movement != null && movement.IsGrounded) ||
            (playerCollider != null && noiseGroundLayers.value != 0 && playerCollider.IsTouchingLayers(noiseGroundLayers));
        bool dashing = dash != null && dash.IsDashing;
        float speed = Mathf.Abs(player.linearVelocity.x);
        bool animationRunning = hasRunParameter && playerAnimator != null && playerAnimator.GetBool("MVP_Running");
        bool running = animationRunning || ShiftHeld() || speed >= runningSpeedThreshold;
        if (dashing && !wasDashing) AddNoise(dashNoise);
        if (wasGrounded && !grounded && player.linearVelocity.y > 1f) AddNoise(jumpNoise);
        if (!grounded && !wasGrounded && !dashing && player.linearVelocity.y > 1f && player.linearVelocity.y > lastVerticalSpeed + 3f)
            AddNoise(jumpNoise); // Double jump or another upward impulse while airborne.
        if (!wasGrounded && grounded) AddNoise(landingNoise);
        if (noise >= 1f && !fixedEyeRhythm && detectAtFullNoise && !InSafeEntrance) return;
        if (running && grounded && speed > .35f && !dashing)
            noise = Mathf.Clamp01(noise + runningNoisePerSecond * Time.deltaTime);
        else noise = Mathf.Max(0f, noise - noiseDecayPerSecond * Time.deltaTime);
        wasGrounded = grounded; wasDashing = dashing; lastVerticalSpeed = player.linearVelocity.y;
    }
    private static bool ShiftHeld()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        return k != null && (k.leftShiftKey.isPressed || k.rightShiftKey.isPressed);
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
#else
        return false;
#endif
    }
    private bool ProtectedByCover()
    {
        if (covers != null)
            foreach (var cover in covers)
                if (cover != null && cover.IsProtected(playerCollider)) return true;
        return false;
    }
    private void UpdateVisuals()
    {
        bool open = EyeIsOpen;
        Color color = open ? dangerColor : warningColor;
        if (eyeLid != null) eyeLid.enabled = !open;
        if (eyeGlow != null)
        {
            eyeGlow.enabled = open;
            float shift = Mathf.Clamp((player.position.x - eyeAnchor.position.x) / 16f, -1f, 1f) * .20f;
            eyeGlow.transform.localPosition = eyeBase + Vector3.right * shift;
            eyeGlow.color = dangerColor;
        }
        if (chargeGlow != null)
        {
            chargeGlow.enabled = phase == Phase.Warning && !InSafeEntrance;
            chargeGlow.color = new Color(1f, .55f, .15f, .25f + .55f * EyeProgress01);
        }
        // The target always follows the actual player, including elevated platforms.
        Vector3 target = new Vector3(player.position.x, playerCollider.bounds.min.y + .04f, 0f);
        if (beam != null && eyeAnchor != null)
            beam.Draw(eyeAnchor.position, target, gazeHalfWidth, new Color(color.r, color.g, color.b, .17f), open);
        if (groundSpot != null)
        {
            groundSpot.enabled = open;
            groundSpot.transform.position = target;
            groundSpot.color = new Color(color.r, color.g, color.b, .45f);
        }
    }
    private bool NoiseCanCatchNow => detectAtFullNoise &&
        (!fixedEyeRhythm || (phase == Phase.Searching && !breathLocked));
    private float SearchDuration => breathChallenge != null &&
        (breathLocked || (fixedEyeRhythm && breathChallenge.isActiveAndEnabled))
        ? Mathf.Max(.2f, Mathf.Max(searchSeconds, breathChallenge.responseSeconds + breathChallenge.readySeconds + .8f))
        : Mathf.Max(.2f, searchSeconds);
    private void CatchPlayer()
    {
        if (caught) return;
        EndBreath();
        caught = detectionLatched = true;
        noise = 1f; phase = Phase.Searching; phaseTime = 0f;
        LockPlayer();
        SetPlayerIdle();
        if (crushReaction != null) crushReaction.BeginReaction();
        UpdateVisuals();
        crush = StartCoroutine(CrushPlayer());
    }
    public void CancelBreathChallenge()
    {
        if (breathLocked) EndBreath();
    }
    private void EndBreath()
    {
        breathSuccessElapsed = 0f;
        if (breathChallenge != null && breathChallenge.IsRunning) breathChallenge.EndChallenge();
        if (breathLocked) { breathLocked = false; ReleasePlayer(); }
    }
    private void RememberAndDisable(MonoBehaviour control)
    {
        if (control == null || lockedControls.Contains(control)) return;
        lockedControls.Add(control); enabledBefore.Add(control.enabled); control.enabled = false;
    }
    private void SetPlayerIdle()
    {
        if (playerAnimator == null) return;
        foreach (var parameter in playerAnimator.parameters)
        {
            if (parameter.type == AnimatorControllerParameterType.Trigger) playerAnimator.ResetTrigger(parameter.nameHash);
            else if (parameter.type == AnimatorControllerParameterType.Bool &&
                (parameter.name == "Walking" || parameter.name == "MVP_Running" || parameter.name == "IsJumping"))
                playerAnimator.SetBool(parameter.nameHash, false);
        }
        int idle = Animator.StringToHash("Base Layer.MVP_Idle");
        if (playerAnimator.HasState(0, idle)) playerAnimator.Play(idle, 0, 0f);
    }
    private void LockPlayer()
    {
        if (bodyLocked) return;
        // Cancel abilities before snapshotting controls their OnDisable can restore.
        foreach (var ability in player.GetComponentsInChildren<PlayerParalysisCast>(true))
            RememberAndDisable(ability);
        var souls = player.GetComponentsInChildren<PlayerSoulAbsorption>(true);
        foreach (var soul in souls)
            if (soul.enabled)
            { lockedControls.Add(soul); enabledBefore.Add(true); soul.enabled = false; }
        var activeDash = player.GetComponent<PlayerDash>();
        if (activeDash != null && !lockedControls.Contains(activeDash))
        { lockedControls.Add(activeDash); enabledBefore.Add(activeDash.enabled); activeDash.enabled = false; }
        if (controlsToDisable != null)
            foreach (var control in controlsToDisable)
                if (control != null && control != this && !lockedControls.Contains(control))
                { lockedControls.Add(control); enabledBefore.Add(control.enabled); control.enabled = false; }
        oldConstraints = player.constraints;
        bodyLocked = true;
        player.linearVelocity = Vector2.zero;
        player.constraints = RigidbodyConstraints2D.FreezeAll;

    }
    private IEnumerator CrushPlayer()
    {
        LockPlayer();
        Vector3 victim = transform.InverseTransformPoint(player.position);
        float feet = transform.InverseTransformPoint(new Vector3(player.position.x, playerCollider.bounds.min.y)).y;
        Vector3 down = transform.TransformPoint(new Vector3(victim.x, feet + 7f));
        Vector3 up = down + transform.up * 18f;
        Play(detectedSound);
        onDetected.Invoke();
        if (!isActiveAndEnabled || playerHealth == null || playerHealth.IsDead) { ReleasePlayer(); yield break; }
        if (fist != null) { fist.transform.position = up; fist.enabled = true; }
        yield return new WaitForSeconds(quickCrush ? Mathf.Max(.02f, quickWindupSeconds) : Mathf.Max(.05f, fistWindup));
        float fallDuration = quickCrush ? Mathf.Max(.02f, quickFallSeconds) : Mathf.Max(.05f, fistFallSeconds);
        float elapsed = 0f;
        while (elapsed < fallDuration)
        {
            if (playerHealth == null || playerHealth.IsDead) yield break;
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / fallDuration);
            if (fist != null) fist.transform.position = Vector3.Lerp(up, down, t * t);
            yield return null;
        }
        if (fist != null) fist.transform.position = down;
        if (impactFlash != null)
        {
            impactFlash.transform.position = transform.TransformPoint(new Vector3(victim.x, feet + .8f));
            impactFlash.enabled = true;
        }
        Play(impactSound);
        onCrushed.Invoke();
        if (!quickCrush) yield return new WaitForSeconds(.12f);
        if (crushReaction != null) crushReaction.EndReaction();
        ReleasePlayer();
        // Use the existing death path, including death UI and run statistics.
        crush = null;
        if (playerHealth != null && !playerHealth.IsDead) playerHealth.Kill();
    }
    private void ReleasePlayer()
    {
        if (player != null && bodyLocked)
        { player.constraints = oldConstraints; player.linearVelocity = Vector2.zero; }
        bodyLocked = false;
        for (int i = 0; i < lockedControls.Count; i++)
            if (lockedControls[i] != null) lockedControls[i].enabled = enabledBefore[i];
        lockedControls.Clear(); enabledBefore.Clear();
    }
    private void HideVisuals()
    {
        IsHidden = false;
        if (eyeGlow != null) eyeGlow.enabled = false;
        if (eyeLid != null) eyeLid.enabled = true;
        if (chargeGlow != null) chargeGlow.enabled = false;
        if (fist != null) fist.enabled = false;
        if (impactFlash != null) impactFlash.enabled = false;
        if (groundSpot != null) groundSpot.enabled = false;
        if (beam != null) beam.Draw(Vector3.zero, Vector3.zero, 1f, Color.clear, false);
    }
    private void Play(AudioClip clip) { if (audioSource != null && clip != null) audioSource.PlayOneShot(clip); }
}
