using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public sealed class PigeonGuide2D : MonoBehaviour
{
    const string AbilityTutorial = "Más adelante encontrarás almas que pueden concederte habilidades. Primero tendrás que lograr absorber una. Cuando la consigas, podrás usarla mientras te queden usos.\n\n(F para usar la habilidad que hayas absorbido).";
    const string PreviousAbilityTutorial = "¿Has absorbido una habilidad? Entonces ya llevas un pequeño secreto dentro de ti. Úsalo cuando lo necesites… mientras te queden usos.\n\n(F para usar la habilidad absorbida).";
    public Rigidbody2D player;
    public SpriteRenderer visual;
    public Sprite[] idleFrames;
    public Material spriteMaterial;
    public TMP_FontAsset headingFont, bodyFont;
    [HideInInspector] public Sprite dialogueFrame; // Kept for compatibility with already-installed scenes.
    public string speakerName = "PALOMINO";
    public float characterHeight = .75f;
    public float talkRadius = 2.7f;
    public float idleFps = 5f;
    public float lettersPerSecond = 38f;
    public bool automaticWelcome = true;
    [Header("Pigeon Voice")]
    public AudioClip cooSound;
    [Range(0f, 1f)] public float cooVolume = .28f;
    public float cooRadius = 6f;
    public Vector2 idleCooInterval = new Vector2(9f, 16f);
    [TextArea(2, 5)] public string[] dialogue =
    {
        "¡Holaaa! ¡Has escapado! Cu, cu… Por un momento pensé que esas rejas iban a tragarte para siempre. Soy Palomino. Sí, tengo cuernos. No, no pienso picarte.",
        "Estás en la prisión del pecado de la Gula. Aquí, hasta las paredes parecen tener hambre… y su dueño nunca está satisfecho.",
        "Si quieres salir de esta prisión, tendrás que llegar hasta la Gula y acabar con él. No será fácil… pero tú ya hiciste lo que muchos no pudieron: escapar de tu celda.",
        "Hay algo extraño en tu espíritu. Las almas que encuentres podrían ayudarte a recuperar parte de tu fuerza. No las desperdicies.\n\n(I para abrir las mejoras y gastar tus puntos de alma).",
        "Tu mazo también puede ayudarte en el aire: salta y golpea hacia abajo. Si conectas con un enemigo y le haces daño, rebotarás.\n\n(Espacio para saltar; S durante el salto para atacar hacia abajo).",
        AbilityTutorial,
        "Y si necesitas un impulso para esquivar, usa tu dash.\n\n(Q para hacer dash).",
        "Bueno… ¡mucha suerte, huesitos! Que la Gula se atragante con su propia soberbia. Yo te esperaré aquí. Cu, cu."
    };

    Health health;
    PlayerMovement movement;
    PlayerDash dash;
    Animator playerAnimator;
    GameObject canvasObject, dialoguePanel, hintPanel;
    TMP_Text message, pageLabel, advanceLabel;
    CanvasGroup dialogueFade;
    readonly List<Behaviour> lockedControls = new List<Behaviour>();
    bool talking, spoken, suppressedUntilExit;
    float previousScale, availableAt, letters, nearFor;
    int line, openedFrame, lastFrame = -1;
    Vector3 visualHome;
    Material ownedMaterial;
    AudioSource pigeonVoice;
    float nextCooAt;
    static PigeonGuide2D activeGuide;

    public void UpdateLegacyName()
    {
        if (speakerName == "BRASA" || speakerName == "Brasa") speakerName = "PALOMINO";
        if (gameObject.name == "PigeonGuide_Brasa") gameObject.name = "PigeonGuide_Palomino";
        if (dialogue != null)
            for (int i = 0; i < dialogue.Length; i++)
                if (dialogue[i] != null) dialogue[i] = dialogue[i].Replace("Soy Brasa.", "Soy Palomino.");
    }

    void Awake()
    {
        UpdateLegacyName();
        if (player == null || visual == null || idleFrames == null || idleFrames.Length == 0)
        { Debug.LogError("Pigeon Guide: install the guide and assign Player / idle frames.", this); enabled = false; return; }
        // Existing scene instances keep serialized lines: migrate only the exact old tutorial.
        if (dialogue != null)
            for (int i = 0; i < dialogue.Length; i++)
                if (dialogue[i] == PreviousAbilityTutorial) dialogue[i] = AbilityTutorial;
        health = player.GetComponent<Health>();
        movement = player.GetComponent<PlayerMovement>();
        dash = player.GetComponent<PlayerDash>();
        var absorption = player.GetComponentInChildren<PlayerSoulAbsorption>(true);
        playerAnimator = absorption != null ? absorption.GetComponent<Animator>() : player.GetComponentInChildren<Animator>();
        visualHome = visual.transform.localPosition;
        if (spriteMaterial != null)
        {
            ownedMaterial = new Material(spriteMaterial) { name = "Pigeon Guide Runtime", enableInstancing = false };
            visual.sharedMaterial = ownedMaterial;
        }
        if (health != null) health.OnDeath += PlayerDied;
        BuildVoice();
        BuildUI();
    }

    void Update()
    {
        AnimateBird();
        if (health == null || health.IsDead || player == null) { Close(false); return; }
        if (talking)
        {
            if (Time.timeScale != 0f) { Close(false); return; }
            dialogueFade.alpha = Mathf.MoveTowards(dialogueFade.alpha, 1f, Time.unscaledDeltaTime * 8f);
            letters += Time.unscaledDeltaTime * Mathf.Max(1f, lettersPerSecond);
            message.maxVisibleCharacters = Mathf.FloorToInt(letters);
            if (Time.frameCount <= openedFrame) return;
            if (CancelPressed()) { Close(false); return; }
            if (!TalkPressed()) return;
            if (message.maxVisibleCharacters < message.textInfo.characterCount)
            { letters = message.textInfo.characterCount; message.maxVisibleCharacters = int.MaxValue; return; }
            line++;
            if (line >= dialogue.Length) Close(true); else ShowLine();
            return;
        }
        bool near = Vector2.Distance(player.position, transform.position) <= talkRadius;
        if (Time.timeScale > 0f && Time.unscaledTime >= nextCooAt &&
            Vector2.Distance(player.position, transform.position) <= Mathf.Max(0f, cooRadius)) PlayCoo();
        if (!near) { suppressedUntilExit = false; nearFor = 0f; }
        bool ready = near && CanTalk();
        hintPanel.SetActive(ready && (spoken || suppressedUntilExit || !automaticWelcome));
        nearFor = ready ? nearFor + Time.deltaTime : 0f;
        if (ready && Time.unscaledTime >= availableAt &&
            (TalkPressed() || (automaticWelcome && !spoken && !suppressedUntilExit && nearFor > .3f))) Open();
    }

    bool CanTalk()
    {
        if (activeGuide != null || Time.timeScale <= 0f || dialogue == null || dialogue.Length == 0 ||
            movement == null || !movement.isActiveAndEnabled || !movement.IsGrounded ||
            (dash != null && dash.IsDashing)) return false;
        var knock = player.GetComponent<Knockable>();
        var paralysis = player.GetComponent<PlayerParalysis>();
        var absorption = player.GetComponentInChildren<PlayerSoulAbsorption>(true);
        var down = player.GetComponent<PlayerDownStrike2D>();
        return (knock == null || !knock.IsStunned) && (paralysis == null || !paralysis.IsParalyzed)
            && (absorption == null || !absorption.IsInteractionActive) && (down == null || !down.IsActive);
    }

    void Open()
    {
        if (!CanTalk()) return;
        activeGuide = this;
        DialogueEscapeGate.Block(this);
        talking = true; line = 0; openedFrame = Time.frameCount;
        lockedControls.Clear();
        // Dash can restore movement when disabled: only enter dialogue when no dash is active.
        Lock(player.GetComponent<PlayerDash>());
        Lock(movement);
        Lock(player.GetComponent<PlayerAttack>());
        Lock(player.GetComponent<PlayerDownStrike2D>());
        foreach (var c in player.GetComponentsInChildren<PlayerSoulAbsorption>(true)) Lock(c);
        foreach (var c in player.GetComponentsInChildren<PlayerParalysisCast>(true)) Lock(c);
        foreach (var c in FindObjectsByType<UpgradeMenuController>(FindObjectsSortMode.None)) Lock(c);
        foreach (var c in FindObjectsByType<PauseMenuController>(FindObjectsSortMode.None)) Lock(c);
        player.linearVelocity = Vector2.zero;
        if (playerAnimator != null && playerAnimator.isActiveAndEnabled)
        {
            foreach (var parameter in playerAnimator.parameters)
                if (parameter.type == AnimatorControllerParameterType.Bool &&
                    (parameter.name == "Walking" || parameter.name == "MVP_Running")) playerAnimator.SetBool(parameter.nameHash, false);
            int idle = Animator.StringToHash("Base Layer.MVP_Idle");
            if (playerAnimator.HasState(0, idle)) playerAnimator.Play(idle, 0, 0f);
        }
        previousScale = Time.timeScale;
        Time.timeScale = 0f;
        dialogueFade.alpha = 0f;
        dialoguePanel.SetActive(true); hintPanel.SetActive(false);
        PlayCoo();
        ShowLine();
    }

    void BuildVoice()
    {
        if (cooSound == null) cooSound = Resources.Load<AudioClip>("PalominoCoo");
        var voiceObject = new GameObject("PalominoVoice");
        voiceObject.transform.SetParent(transform, false);
        pigeonVoice = voiceObject.AddComponent<AudioSource>();
        pigeonVoice.playOnAwake = false; pigeonVoice.loop = false;
        pigeonVoice.spatialBlend = 0f; pigeonVoice.dopplerLevel = 0f;
        ScheduleCoo();
    }

    void ScheduleCoo()
    {
        float minimum = Mathf.Max(3f, idleCooInterval.x);
        float maximum = Mathf.Max(minimum, idleCooInterval.y);
        nextCooAt = Time.unscaledTime + Random.Range(minimum, maximum);
    }

    void PlayCoo()
    {
        ScheduleCoo();
        if (pigeonVoice == null || cooSound == null || pigeonVoice.isPlaying) return;
        pigeonVoice.pitch = Random.Range(.97f, 1.04f);
        pigeonVoice.volume = Mathf.Clamp01(cooVolume);
        pigeonVoice.clip = cooSound; pigeonVoice.Play();
    }

    void Lock(Behaviour control)
    {
        if (control == null || !control.enabled || lockedControls.Contains(control)) return;
        lockedControls.Add(control); control.enabled = false;
    }

    void ShowLine()
    {
        message.text = dialogue[line] ?? "";
        message.maxVisibleCharacters = 0;
        message.ForceMeshUpdate();
        letters = 0f;
        pageLabel.text = (line + 1) + " / " + dialogue.Length;
        advanceLabel.text = line == dialogue.Length - 1 ? "[E / Enter] Terminar     [Esc] Cerrar" : "[E / Enter] Continuar     [Esc] Cerrar";
    }

    void Close(bool completed)
    {
        if (!talking) return;
        talking = false;
        DialogueEscapeGate.Unblock(this);
        if (activeGuide == this) activeGuide = null;
        if (Time.timeScale == 0f) Time.timeScale = previousScale;
        bool alive = health != null && !health.IsDead && health.CurrentHealth > 0;
        if (alive)
            foreach (Behaviour control in lockedControls) if (control != null) control.enabled = true;
        lockedControls.Clear();
        spoken |= completed;
        suppressedUntilExit = true;
        availableAt = Time.unscaledTime + .4f;
        if (dialoguePanel != null) dialoguePanel.SetActive(false);
        if (hintPanel != null) hintPanel.SetActive(false);
    }

    void PlayerDied() { Close(false); }
    void OnDisable() { Close(false); if (pigeonVoice != null) pigeonVoice.Stop(); if (canvasObject != null) canvasObject.SetActive(false); }
    void OnEnable() { if (canvasObject != null) canvasObject.SetActive(true); }
    void OnDestroy()
    {
        Close(false);
        if (health != null) health.OnDeath -= PlayerDied;
        if (ownedMaterial != null) Destroy(ownedMaterial);
        if (canvasObject != null) Destroy(canvasObject);
    }

    void AnimateBird()
    {
        int index = Mathf.FloorToInt(Time.unscaledTime * Mathf.Max(1f, idleFps)) % idleFrames.Length;
        Sprite frame = idleFrames[index];
        if (frame != null && index != lastFrame)
        {
            lastFrame = index; visual.sprite = frame;
            float scale = Mathf.Max(.1f, characterHeight) / Mathf.Max(.01f, frame.bounds.size.y);
            visual.transform.localScale = Vector3.one * scale;
            if (ownedMaterial != null) ownedMaterial.mainTexture = frame.texture;
        }
        visual.transform.localPosition = visualHome + Vector3.up * Mathf.Sin(Time.unscaledTime * 2.2f) * .035f;
        if (player != null) visual.flipX = player.position.x < transform.position.x;
    }

    static bool TalkPressed()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current; return k != null && (k.eKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame);
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Return);
#else
        return false;
#endif
    }
    static bool CancelPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.Escape);
#else
        return false;
#endif
    }

    void BuildUI()
    {
        canvasObject = new GameObject("PigeonGuideCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(canvasObject, gameObject.scene);
        var canvas = canvasObject.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 170;
        var scaler = canvasObject.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .5f;
        if (bodyFont == null) bodyFont = TMP_Settings.defaultFontAsset;
        if (headingFont == null) headingFont = bodyFont;
        // Match the prisoner's InfernalStealthUI2D: dimensions, palette, portrait frame and borders.
        Color gold = new Color(.76f, .61f, .39f);
        Color ivory = new Color(.91f, .85f, .74f);
        Color dark = new Color(.035f, .029f, .045f, .96f);
        RectTransform box = UI(canvasObject.transform, "GuideDialogue", new Vector2(0, 182), new Vector2(1300, 280));
        box.anchorMin = box.anchorMax = new Vector2(.5f, 0f);
        var background = box.gameObject.AddComponent<UnityEngine.UI.Image>();
        background.color = dark; background.raycastTarget = false;
        Border(box, new Vector2(1300, 280));
        dialogueFade = box.gameObject.AddComponent<CanvasGroup>();
        dialoguePanel = box.gameObject;
        Panel(box, "PortraitFrame", new Vector2(-515, 0), new Vector2(210, 245), new Color(.12f, .075f, .09f, 1f));
        var portrait = UI(box, "Portrait", new Vector2(-515, 0), new Vector2(190, 230)).gameObject.AddComponent<UnityEngine.UI.Image>();
        portrait.sprite = idleFrames[0]; portrait.preserveAspect = true; portrait.raycastTarget = false;
        var title = Text(box, "Speaker", speakerName, new Vector2(95, 96), new Vector2(950, 34), 25, true);
        title.color = gold; title.characterSpacing = 4f; title.alignment = TextAlignmentOptions.Left;
        var subtitle = Text(box, "Subtitle", "Una pequeña guía entre las sombras del calabozo...", new Vector2(95, 64), new Vector2(950, 25), 17, false);
        subtitle.color = new Color(.64f, .48f, .47f); subtitle.alignment = TextAlignmentOptions.Left;
        message = Text(box, "DialogueText", "", new Vector2(95, -15), new Vector2(950, 110), 31, false);
        message.color = ivory;
        // Tutorials are longer than the prisoner's lines; fit them without cutting off controls.
        message.enableAutoSizing = true; message.fontSizeMin = 23; message.fontSizeMax = 31;
        pageLabel = Text(box, "Page", "", new Vector2(-515, -105), new Vector2(190, 25), 16, false);
        pageLabel.color = gold; pageLabel.alignment = TextAlignmentOptions.Center;
        advanceLabel = Text(box, "Continue", "", new Vector2(95, -105), new Vector2(950, 28), 18, false);
        advanceLabel.color = gold;
        advanceLabel.alignment = TextAlignmentOptions.Right;
        RectTransform hint = UI(canvasObject.transform, "TalkHint", new Vector2(0, 70), new Vector2(510, 52));
        hint.anchorMin = hint.anchorMax = new Vector2(.5f, 0f);
        var hintImage = hint.gameObject.AddComponent<UnityEngine.UI.Image>(); hintImage.color = dark; hintImage.raycastTarget = false;
        Border(hint, new Vector2(510, 52));
        var hintText = Text(hint, "Label", "[E] Hablar con " + speakerName, Vector2.zero, new Vector2(485, 42), 22, false);
        hintText.color = ivory; hintText.alignment = TextAlignmentOptions.Center;
        hintPanel = hint.gameObject;
        dialoguePanel.SetActive(false); hintPanel.SetActive(false);
    }
    static void Panel(Transform parent, string name, Vector2 position, Vector2 size, Color color)
    {
        var drawing = UI(parent, name, position, size).gameObject.AddComponent<UnityEngine.UI.Image>();
        drawing.color = color; drawing.raycastTarget = false;
    }
    static void Border(Transform parent, Vector2 size)
    {
        Color gold = new Color(.76f, .61f, .39f), crimson = new Color(.57f, .12f, .15f);
        Panel(parent, "UpperGold", new Vector2(0, size.y * .5f), new Vector2(size.x, 2), gold);
        Panel(parent, "LowerGold", new Vector2(0, -size.y * .5f), new Vector2(size.x, 2), gold);
        Panel(parent, "LeftCrimson", new Vector2(-size.x * .5f, 0), new Vector2(4, size.y), crimson);
        Panel(parent, "RightCrimson", new Vector2(size.x * .5f, 0), new Vector2(4, size.y), crimson);
    }
    TMP_Text Text(Transform parent, string name, string value, Vector2 position, Vector2 size, float fontSize, bool heading)
    {
        var text = UI(parent, name, position, size).gameObject.AddComponent<TextMeshProUGUI>();
        text.font = heading ? headingFont : bodyFont; text.fontSize = fontSize; text.text = value;
        text.color = heading ? new Color32(220, 177, 115, 255) : new Color32(239, 222, 198, 255);
        text.textWrappingMode = TextWrappingModes.Normal; text.raycastTarget = false; text.richText = false;
        text.alignment = TextAlignmentOptions.TopLeft;
        return text;
    }
    static RectTransform UI(Transform parent, string name, Vector2 position, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f); rect.anchoredPosition = position; rect.sizeDelta = size;
        return rect;
    }
}
