using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public sealed class InfernalStealthUI2D : MonoBehaviour
{
    public InfernalGazeZone2D zone;
    public TMP_FontAsset font;
    public Sprite portrait;
    public Vector2 hudBottomRightMargin = new Vector2(24f, 24f);
    public float lettersPerSecond = 40f;
    public bool IsDialogueOpen { get; private set; }
    private GameObject canvasObject, hud, dialogue, hint;
    private TMP_Text status, cover, noiseLabel, dialogueText, advanceText, hintText;
    private RectTransform noiseFill, eyeFill;
    private CanvasGroup dialogueFade;
    private string[] lines;
    private int line, openedFrame;
    private float letters;
    private Action onClosed;
    private Color gold = new Color(.76f, .61f, .39f), ivory = new Color(.91f, .85f, .74f);
    private Color crimson = new Color(.57f, .12f, .15f), dark = new Color(.035f, .029f, .045f, .96f);

    private void Awake() { Build(); }
    private void Build()
    {
        canvasObject = new GameObject("WatcherCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(canvasObject, gameObject.scene);
        var canvas = canvasObject.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 150;
        var scaler = canvasObject.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f); scaler.matchWidthOrHeight = .5f;
        if (font == null) font = TMP_Settings.defaultFontAsset;
        hud = Panel(canvasObject.transform, "EyeAndNoiseHUD", new Vector2(1f, 0f), new Vector2(-330f - hudBottomRightMargin.x, 75f + hudBottomRightMargin.y), new Vector2(660f, 150f), dark);
        Border(hud.transform, new Vector2(660f, 150f));
        status = Text(hud.transform, "Status", new Vector2(0f, 40f), new Vector2(620f, 30f), 25f, gold, TextAlignmentOptions.Center);
        cover = Text(hud.transform, "CoverState", new Vector2(0f, 5f), new Vector2(620f, 28f), 21f, ivory, TextAlignmentOptions.Center);
        noiseLabel = Text(hud.transform, "NoiseLabel", new Vector2(-155f, -36f), new Vector2(270f, 24f), 16f, gold, TextAlignmentOptions.Left);
        noiseFill = Bar(hud.transform, "NoiseMeter", new Vector2(-155f, -57f), new Vector2(270f, 6f), crimson);
        Text(hud.transform, "EyeLabel", new Vector2(155f, -36f), new Vector2(270f, 24f), 16f, gold, TextAlignmentOptions.Left).text = "APERTURA DEL OJO";
        eyeFill = Bar(hud.transform, "EyeCharge", new Vector2(155f, -57f), new Vector2(270f, 6f), gold);
        dialogue = Panel(canvasObject.transform, "PrisonerDialogue", new Vector2(.5f, 0f), new Vector2(0f, 182f), new Vector2(1300f, 280f), dark);
        dialogueFade = dialogue.AddComponent<CanvasGroup>();
        Border(dialogue.transform, new Vector2(1300f, 280f));
        Panel(dialogue.transform, "PortraitFrame", new Vector2(.5f, .5f), new Vector2(-515f, 0f), new Vector2(210f, 245f), new Color(.12f, .075f, .09f, 1f));
        var portraitImage = Panel(dialogue.transform, "PrisonerPortrait", new Vector2(.5f, .5f), new Vector2(-515f, 0f), new Vector2(190f, 230f), Color.white).GetComponent<UnityEngine.UI.Image>();
        portraitImage.sprite = portrait; portraitImage.preserveAspect = true;
        var title = Text(dialogue.transform, "Speaker", new Vector2(95f, 96f), new Vector2(950f, 34f), 25f, gold, TextAlignmentOptions.Left);
        title.text = "EL PEQUEÑO PRISIONERO"; title.characterSpacing = 4f;
        Text(dialogue.transform, "Subtitle", new Vector2(95f, 64f), new Vector2(950f, 25f), 17f, new Color(.64f, .48f, .47f), TextAlignmentOptions.Left).text = "Su voz apenas consigue atravesar el silencio...";
        dialogueText = Text(dialogue.transform, "DialogueText", new Vector2(95f, -15f), new Vector2(950f, 110f), 31f, ivory, TextAlignmentOptions.TopLeft);
        advanceText = Text(dialogue.transform, "ContinuePrompt", new Vector2(95f, -105f), new Vector2(950f, 28f), 18f, gold, TextAlignmentOptions.Right);
        hint = Panel(canvasObject.transform, "TalkHint", new Vector2(.5f, 0f), new Vector2(0f, 70f), new Vector2(510f, 52f), dark);
        Border(hint.transform, new Vector2(510f, 52f));
        hintText = Text(hint.transform, "HintText", Vector2.zero, new Vector2(485f, 42f), 22f, ivory, TextAlignmentOptions.Center);
        hintText.text = "[E] Hablar con el prisionero";
        dialogue.SetActive(false); hint.SetActive(false); hud.SetActive(false);
    }
    public void SetTalkHint(bool visible) { if (hint != null) hint.SetActive(visible && !IsDialogueOpen); }
    public void OpenDialogue(string[] content, Action closed)
    {
        if (IsDialogueOpen || content == null || content.Length == 0) return;
        DialogueEscapeGate.Block(this);
        IsDialogueOpen = true; lines = content; line = 0; letters = 0f; openedFrame = Time.frameCount; onClosed = closed;
        dialogueFade.alpha = 0f; dialogue.SetActive(true); hint.SetActive(false); ShowLine();
    }
    private void ShowLine()
    {
        letters = 0f; dialogueText.text = lines[line]; dialogueText.maxVisibleCharacters = 0;
        advanceText.text = "[E / ENTER] Continuar     ·     [ESC] Cerrar";
    }
    public void CloseDialogue()
    {
        if (!IsDialogueOpen) return;
        DialogueEscapeGate.Unblock(this);
        IsDialogueOpen = false; if (dialogue != null) dialogue.SetActive(false);
        Action callback = onClosed; onClosed = null; callback?.Invoke();
    }
    private void Update()
    {
        if (zone != null)
        {
            bool alive = zone.playerHealth != null && !zone.playerHealth.IsDead;
            hud.SetActive(zone.showStealthHUD && zone.PlayerInRoom && !zone.IsCleared && alive && !IsDialogueOpen);
            status.text = zone.StatusText;
            status.color = zone.IsCaught || zone.EyeIsOpen ? new Color(1f, .38f, .28f) : gold;
            cover.text = zone.IsCaught ? "No hay escapatoria" : zone.InSafeEntrance ? "Zona segura · aquí el gigante no ataca" : zone.IsHidden ? "OCULTO · mantente detrás del refugio" : zone.EyeIsOpen ? "EXPUESTO" : "Camina despacio · espera para saltar";
            noiseLabel.text = "RUIDO  " + Mathf.FloorToInt(zone.Noise01 * 100f) + "%";
            noiseFill.localScale = new Vector3(zone.Noise01, 1f, 1f);
            eyeFill.localScale = new Vector3(zone.EyeProgress01, 1f, 1f);
            if (!alive) { SetTalkHint(false); if (IsDialogueOpen) CloseDialogue(); }
        }
        if (!IsDialogueOpen) return;
        dialogueFade.alpha = Mathf.MoveTowards(dialogueFade.alpha, 1f, Time.unscaledDeltaTime * 8f);
        letters += Time.unscaledDeltaTime * Mathf.Max(1f, lettersPerSecond);
        dialogueText.maxVisibleCharacters = Mathf.FloorToInt(letters);
        if (Time.frameCount <= openedFrame) return;
        if (PressedCancel()) { CloseDialogue(); return; }
        if (!PressedAdvance()) return;
        if (dialogueText.maxVisibleCharacters < dialogueText.text.Length)
        { letters = dialogueText.text.Length; dialogueText.maxVisibleCharacters = int.MaxValue; return; }
        line++;
        if (line >= lines.Length) CloseDialogue(); else ShowLine();
    }
    public static bool PressedTalk()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.E);
#else
        return false;
#endif
    }
    private static bool PressedAdvance()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current; return k != null && (k.eKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame);
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Return);
#else
        return false;
#endif
    }
    private static bool PressedCancel()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.Escape);
#else
        return false;
#endif
    }
    private GameObject Panel(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color color)
    {
        var g = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image)); g.transform.SetParent(parent, false);
        var r = (RectTransform)g.transform; r.anchorMin = r.anchorMax = anchor; r.pivot = new Vector2(.5f, .5f); r.anchoredPosition = position; r.sizeDelta = size;
        var image = g.GetComponent<UnityEngine.UI.Image>(); image.color = color; image.raycastTarget = false; return g;
    }
    private TMP_Text Text(Transform parent, string name, Vector2 position, Vector2 size, float fontSize, Color color, TextAlignmentOptions alignment)
    {
        var g = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)); g.transform.SetParent(parent, false);
        var r = (RectTransform)g.transform; r.anchorMin = r.anchorMax = new Vector2(.5f, .5f); r.sizeDelta = size; r.anchoredPosition = position;
        var text = g.GetComponent<TextMeshProUGUI>(); if (font != null) text.font = font; text.fontSize = fontSize; text.color = color; text.alignment = alignment; text.raycastTarget = false;
        text.enableAutoSizing = false; return text;
    }
    private RectTransform Bar(Transform parent, string name, Vector2 position, Vector2 size, Color color)
    {
        var track = Panel(parent, name, new Vector2(.5f, .5f), position, size, new Color(.18f, .14f, .17f));
        var fill = Panel(track.transform, "Fill", new Vector2(0f, .5f), new Vector2(size.x * .5f, 0f), size, color);
        var r = (RectTransform)fill.transform; r.pivot = new Vector2(0f, .5f); r.anchoredPosition = Vector2.zero; return r;
    }
    private void Border(Transform parent, Vector2 size)
    {
        Panel(parent, "UpperGold", new Vector2(.5f, .5f), new Vector2(0f, size.y * .5f), new Vector2(size.x, 2f), gold);
        Panel(parent, "LowerGold", new Vector2(.5f, .5f), new Vector2(0f, -size.y * .5f), new Vector2(size.x, 2f), gold);
        Panel(parent, "LeftCrimson", new Vector2(.5f, .5f), new Vector2(-size.x * .5f, 0f), new Vector2(4f, size.y), crimson);
        Panel(parent, "RightCrimson", new Vector2(.5f, .5f), new Vector2(size.x * .5f, 0f), new Vector2(4f, size.y), crimson);
    }
    private void OnDisable() { CloseDialogue(); if (canvasObject != null) canvasObject.SetActive(false); }
    private void OnEnable() { if (canvasObject != null) canvasObject.SetActive(true); }
    private void OnDestroy() { if (canvasObject != null) Destroy(canvasObject); }
}
