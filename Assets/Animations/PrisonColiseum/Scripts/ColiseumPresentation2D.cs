using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public sealed class ColiseumPresentation2D : MonoBehaviour
{
    public PrisonColiseum2D arena;
    public TMP_FontAsset font;
    public Sprite jailerPortrait;
    public float lettersPerSecond = 42f;
    public float dialogueCenterY = 245f;
    private GameObject canvasObject, dialog, timerPanel, noticePanel;
    private RectTransform timerFill;
    private TMP_Text speaker, body, continueLabel, timer, aliveLabel, noticeTitle, noticeBody;
    private CanvasGroup dialogFade;
    private string[] lines;
    private int index, openedFrame;
    private float letters, noticeRemaining, dialogueAge;
    private Action closed;
    private bool talking;
    private static readonly Color Dark = new Color(.035f, .031f, .043f, .97f);
    private static readonly Color Gold = new Color(.83f, .68f, .43f);
    private static readonly Color Ivory = new Color(.95f, .90f, .79f);
    private static readonly Color Crimson = new Color(.53f, .10f, .14f);
    public CanvasGroup Fade { get; private set; }
    private void Awake()
    {
        if (font == null) font = TMP_Settings.defaultFontAsset;
        canvasObject = new GameObject("ColiseumCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(canvasObject, gameObject.scene);
        var canvas = canvasObject.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 220;
        var scaler = canvasObject.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f); scaler.matchWidthOrHeight = .5f;
        timerPanel = Panel(canvasObject.transform, "SurvivalTimer", new Vector2(.5f, 1f), new Vector2(0f, -88f), new Vector2(500f, 132f), Dark);
        Border(timerPanel.transform, new Vector2(500f, 132f));
        Label(timerPanel.transform, "Caption", new Vector2(0f, 42f), new Vector2(460f, 26f), 19f, Gold).text = "EL JUICIO DEL CARCELERO";
        timer = Label(timerPanel.transform, "Countdown", new Vector2(0f, 3f), new Vector2(460f, 54f), 46f, Ivory);
        aliveLabel = Label(timerPanel.transform, "Alive", new Vector2(0f, -36f), new Vector2(460f, 24f), 17f, Gold);
        var track = Panel(timerPanel.transform, "Track", new Vector2(.5f, .5f), new Vector2(0f, -62f), new Vector2(460f, 4f), new Color(.18f, .14f, .17f));
        timerFill = (RectTransform)Panel(track.transform, "Remaining", new Vector2(0f, .5f), Vector2.zero, new Vector2(460f, 4f), Crimson).transform;
        timerFill.pivot = new Vector2(0f, .5f); timerFill.anchoredPosition = Vector2.zero;
        dialog = Panel(canvasObject.transform, "JailerDialogue", new Vector2(.5f, 0f), new Vector2(0f, dialogueCenterY), new Vector2(1300f, 280f), Dark);
        Border(dialog.transform, new Vector2(1300f, 280f)); dialogFade = dialog.AddComponent<CanvasGroup>();
        Panel(dialog.transform, "PortraitFrame", new Vector2(.5f, .5f), new Vector2(-515f, 0f), new Vector2(210f, 240f), new Color(.13f, .095f, .10f));
        var portrait = Panel(dialog.transform, "JailerPortrait", new Vector2(.5f, .5f), new Vector2(-515f, 0f), new Vector2(195f, 225f), Color.white).GetComponent<UnityEngine.UI.Image>();
        portrait.sprite = jailerPortrait; portrait.preserveAspect = true;
        speaker = Label(dialog.transform, "Speaker", new Vector2(95f, 98f), new Vector2(950f, 34f), 27f, Gold); speaker.alignment = TextAlignmentOptions.Left; speaker.characterSpacing = 4f;
        var sub = Label(dialog.transform, "Subtitle", new Vector2(95f, 62f), new Vector2(950f, 28f), 18f, Gold); sub.alignment = TextAlignmentOptions.Left; sub.text = "Desde el balcón, una voz rompe el silencio...";
        body = Label(dialog.transform, "Text", new Vector2(95f, -13f), new Vector2(950f, 112f), 29f, Ivory); body.alignment = TextAlignmentOptions.TopLeft;
        continueLabel = Label(dialog.transform, "Continue", new Vector2(95f, -105f), new Vector2(950f, 26f), 18f, Gold); continueLabel.alignment = TextAlignmentOptions.Right;
        continueLabel.text = "[E / ENTER] Continuar     ·     [ESC] Omitir";
        noticePanel = Panel(canvasObject.transform, "VictoryNotice", new Vector2(.5f, 1f), new Vector2(0f, -110f), new Vector2(840f, 150f), Dark);
        Border(noticePanel.transform, new Vector2(840f, 150f));
        noticeTitle = Label(noticePanel.transform, "Title", new Vector2(0f, 25f), new Vector2(800f, 46f), 34f, Gold);
        noticeBody = Label(noticePanel.transform, "Body", new Vector2(0f, -30f), new Vector2(800f, 42f), 23f, Ivory);
        var fadeCanvas = new GameObject("DoorFadeCanvas", typeof(RectTransform), typeof(Canvas)); fadeCanvas.transform.SetParent(canvasObject.transform, false);
        var fadeRect = (RectTransform)fadeCanvas.transform; fadeRect.anchorMin = Vector2.zero; fadeRect.anchorMax = Vector2.one; fadeRect.offsetMin = fadeRect.offsetMax = Vector2.zero;
        var fc = fadeCanvas.GetComponent<Canvas>(); fc.overrideSorting = true; fc.sortingOrder = 2500;
        var overlay = Panel(fadeCanvas.transform, "Black", new Vector2(.5f, .5f), Vector2.zero, Vector2.zero, Color.black);
        var rect = (RectTransform)overlay.transform; rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
        Fade = overlay.AddComponent<CanvasGroup>(); Fade.alpha = 0f; Fade.blocksRaycasts = false;
        dialog.SetActive(false); timerPanel.SetActive(false); noticePanel.SetActive(false);
    }
    public void OpenDialogue(string title, string[] content, Action done)
    {
        CancelDialogue();
        lines = content == null || content.Length == 0 ? new[] { "..." } : content;
        speaker.text = title; index = 0; letters = 0f; closed = done; openedFrame = Time.frameCount;
        dialogueAge = 0f; talking = true; DialogueEscapeGate.Block(this); dialogFade.alpha = 0f; dialog.SetActive(true); ShowLine();
    }
    private void ShowLine() { letters = 0f; body.text = lines[index]; body.maxVisibleCharacters = 0; }
    public void CancelDialogue() { if (talking) DialogueEscapeGate.Unblock(this); talking = false; closed = null; if (dialog != null) dialog.SetActive(false); }
    public void ShowNotice(string title, string text, float seconds)
    { noticeTitle.text = title; noticeBody.text = text; noticeRemaining = seconds; noticePanel.SetActive(true); }
    private void Update()
    {
        bool alive = arena != null && arena.playerHealth != null && !arena.playerHealth.IsDead;
        timerPanel.SetActive(alive && arena.IsFighting);
        if (!alive) { CancelDialogue(); noticePanel.SetActive(false); noticeRemaining = 0f; return; }
        if (arena.IsFighting)
        {
            int seconds = Mathf.CeilToInt(arena.Remaining);
            timer.text = (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00");
            timer.color = seconds <= 10 ? new Color(1f, .40f, .28f) : Ivory;
            timer.rectTransform.localScale = Vector3.one * (seconds <= 10 ? 1f + Mathf.Sin(Time.time * 8f) * .025f : 1f);
            timerFill.localScale = new Vector3(Mathf.Clamp01(arena.Remaining / Mathf.Max(1f, arena.survivalSeconds)), 1f, 1f);
            aliveLabel.text = "Enemigos en la arena: " + arena.LivingEnemies;
        }
        if (Time.timeScale <= 0f) return;
        noticeRemaining -= Time.deltaTime; if (noticeRemaining <= 0f) noticePanel.SetActive(false);
        if (!talking) return;
        if (Time.frameCount > openedFrame && PressedEscape())
        { Action skipCallback = closed; CancelDialogue(); skipCallback?.Invoke(); return; }
        dialogueAge += Time.deltaTime;
        dialogFade.alpha = Mathf.MoveTowards(dialogFade.alpha, 1f, Time.deltaTime * 8f);
        letters += Time.deltaTime * lettersPerSecond; body.maxVisibleCharacters = Mathf.FloorToInt(letters);
        if (Time.frameCount <= openedFrame || dialogueAge < .7f || !PressedContinue()) return;
        if (body.maxVisibleCharacters < body.text.Length) { letters = body.text.Length; body.maxVisibleCharacters = int.MaxValue; return; }
        index++;
        if (index < lines.Length) { ShowLine(); return; }
        Action done = closed; CancelDialogue(); done?.Invoke();
    }
    private static bool PressedEscape()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.Escape);
#else
        return false;
#endif
    }
    public static bool PressedE()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.E);
#else
        return false;
#endif
    }
    private static bool PressedContinue()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current; return k != null && (k.eKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame);
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.Return);
#else
        return false;
#endif
    }
    private static GameObject Panel(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color color)
    {
        var g = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image)); g.transform.SetParent(parent, false);
        var r = (RectTransform)g.transform; r.anchorMin = r.anchorMax = anchor; r.sizeDelta = size; r.anchoredPosition = position;
        var image = g.GetComponent<UnityEngine.UI.Image>(); image.color = color; image.raycastTarget = false; return g;
    }
    private TMP_Text Label(Transform parent, string name, Vector2 position, Vector2 size, float fontSize, Color color)
    {
        var g = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)); g.transform.SetParent(parent, false);
        var t = g.GetComponent<TextMeshProUGUI>(); if (font != null) t.font = font;
        t.fontSize = fontSize; t.color = color; t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false;
        t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(.5f, .5f); t.rectTransform.sizeDelta = size; t.rectTransform.anchoredPosition = position; return t;
    }
    private static void Border(Transform parent, Vector2 size)
    {
        Panel(parent, "UpperGold", new Vector2(.5f, .5f), new Vector2(0f, size.y * .5f), new Vector2(size.x, 2f), Gold);
        Panel(parent, "LowerGold", new Vector2(.5f, .5f), new Vector2(0f, -size.y * .5f), new Vector2(size.x, 2f), Gold);
        Panel(parent, "LeftRed", new Vector2(.5f, .5f), new Vector2(-size.x * .5f, 0f), new Vector2(4f, size.y), Crimson);
        Panel(parent, "RightRed", new Vector2(.5f, .5f), new Vector2(size.x * .5f, 0f), new Vector2(4f, size.y), Crimson);
    }
    private void OnDisable() { CancelDialogue(); if (canvasObject != null) canvasObject.SetActive(false); }
    private void OnEnable() { if (canvasObject != null) canvasObject.SetActive(true); }
    private void OnDestroy() { if (canvasObject != null) Destroy(canvasObject); }
}
