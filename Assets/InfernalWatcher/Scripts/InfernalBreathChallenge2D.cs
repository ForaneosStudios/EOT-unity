using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// The zone owns detection, death and control locks. This component owns only
// the sequence, presentation and its own audio. No player scripts are replaced.
[DisallowMultipleComponent]
public sealed class InfernalBreathChallenge2D : MonoBehaviour
{
    public InfernalGazeZone2D zone;
    public TMP_FontAsset font;
    [Range(3, 6)] public int patternLength = 4;
    [Min(1f)] public float responseSeconds = 4.5f;
    [Min(0f)] public float readySeconds = .3f;
    [Range(0f, .25f)] public float cameraShake = .045f;
    [Range(0f, 4f)] public float letterShake = 1.2f;
    public float panelBottom = 40f;
    public AudioClip suspenseLoop, keySound, mistakeSound, successSound;
    [Range(0f, 1f)] public float soundVolume = .45f;
    public bool IsRunning { get; private set; }
    public bool Succeeded { get; private set; }
    public bool Failed { get; private set; }
    public float Remaining => Mathf.Max(0f, responseSeconds - elapsed);
    public float Remaining01 => Mathf.Clamp01(Remaining / Mathf.Max(1f, responseSeconds));
    private readonly char[] letters = { 'A', 'W', 'S', 'D' };
    private int[] pattern, previous;
    private int progress;
    private float elapsed, ready, mistakeFlash, clock;
    private GameObject canvasObject, panel;
    private RectTransform fill;
    private TMP_Text title, subtitle, timer;
    private TMP_Text[] labels;
    private UnityEngine.UI.Image[] cards;
    private AudioSource drone, feedback;
    private bool oldHUD;
    private bool hudStored;
    private bool audioPaused;
    private RectTransform safeArea;
    private Rect lastSafeArea;
    private int lastScreenWidth, lastScreenHeight;
    private readonly Dictionary<Camera, Vector3> offsets = new Dictionary<Camera, Vector3>();
    private static readonly Color Gold = new Color(.84f, .69f, .43f);
    private static readonly Color Ivory = new Color(.96f, .91f, .81f);
    private static readonly Color Red = new Color(.85f, .23f, .19f);
    private static readonly Color Green = new Color(.42f, .80f, .66f);
    private static readonly Color Dark = new Color(.045f, .026f, .039f, .98f);

    private void Awake()
    {
        if (zone == null) zone = GetComponent<InfernalGazeZone2D>();
        if (font == null && zone != null && zone.ui != null) font = zone.ui.font;
        if (font == null) font = TMP_Settings.defaultFontAsset;
        drone = gameObject.AddComponent<AudioSource>();
        feedback = gameObject.AddComponent<AudioSource>();
        foreach (var s in new[] { drone, feedback })
        { s.playOnAwake = false; s.spatialBlend = 0f; s.priority = 48; s.volume = soundVolume; }
        drone.loop = true;
        BuildUI();
    }
    private void OnEnable()
    {
        Camera.onPreCull += BeginCamera;
        Camera.onPostRender += EndCamera;
        RenderPipelineManager.beginCameraRendering += BeginSRP;
        RenderPipelineManager.endCameraRendering += EndSRP;
    }
    public void BeginChallenge()
    {
        if (!isActiveAndEnabled || IsRunning || panel == null) return;
        int n = Mathf.Clamp(patternLength, 3, 6);
        // A fresh pattern on each opening; never identical to the previous one.
        pattern = new int[n];
        bool same = previous != null && previous.Length == n;
        for (int i = 0; i < n; i++)
        { pattern[i] = Random.Range(0, 4); if (same && pattern[i] != previous[i]) same = false; }
        if (same) pattern[n - 1] = (pattern[n - 1] + Random.Range(1, 4)) % 4;
        previous = (int[])pattern.Clone();
        progress = 0; elapsed = ready = mistakeFlash = clock = 0f;
        Succeeded = Failed = false; IsRunning = true; audioPaused = false;
        if (zone != null) { oldHUD = zone.showStealthHUD; hudStored = true; zone.showStealthHUD = false; }
        panel.SetActive(true);
        for (int i = 0; i < cards.Length; i++)
        {
            cards[i].gameObject.SetActive(i < n);
            if (i < n)
            {
                ((RectTransform)cards[i].transform).anchoredPosition = new Vector2((i - (n - 1) * .5f) * 90f, -5f);
                labels[i].text = letters[pattern[i]].ToString();
            }
        }
        title.text = "CONTÉN LA RESPIRACIÓN";
        subtitle.text = "Repite la secuencia · un error reinicia el patrón";
        if (suspenseLoop != null) { drone.clip = suspenseLoop; drone.Play(); }
        Draw();
    }
    private void Update()
    {
        if (safeArea != null && (Screen.safeArea != lastSafeArea || lastScreenWidth != Screen.width || lastScreenHeight != Screen.height))
        {
            lastSafeArea = Screen.safeArea; lastScreenWidth = Screen.width; lastScreenHeight = Screen.height;
            if (Screen.width > 0 && Screen.height > 0)
            {
                safeArea.anchorMin = new Vector2(lastSafeArea.xMin / Screen.width, lastSafeArea.yMin / Screen.height);
                safeArea.anchorMax = new Vector2(lastSafeArea.xMax / Screen.width, lastSafeArea.yMax / Screen.height);
            }
        }
        if (!IsRunning || drone == null || feedback == null) return;
        bool paused = Time.timeScale <= 0f;
        if (paused == audioPaused) return;
        audioPaused = paused;
        if (paused) { drone.Pause(); feedback.Pause(); }
        else { drone.UnPause(); feedback.UnPause(); }
    }
    // Driven by the zone Update, avoiding script execution-order races.
    public void TickChallenge(float dt)
    {
        if (!IsRunning) return;
        clock += dt;
        mistakeFlash = Mathf.Max(0f, mistakeFlash - dt);
        if (Succeeded || Failed) { Draw(); return; }
        ready += dt;
        if (ready <= Mathf.Max(0f, readySeconds)) { Draw(); return; }
        elapsed += dt;
        if (Remaining <= 0f) { Failed = true; title.text = "TE HAS QUEDADO SIN AIRE"; drone.Stop(); Draw(); return; }
        int key = ReadKey();
        if (key >= 0)
        {
            if (key == pattern[progress])
            {
                progress++; Play(keySound);
                if (progress == pattern.Length)
                {
                    Succeeded = true;
                    title.text = "NO TE MUEVAS";
                    subtitle.text = "Aguanta... espera a que cierre el ojo";
                    Play(successSound);
                }
            }
            else
            {
                progress = 0; mistakeFlash = .4f;
                subtitle.text = "Te equivocaste · empieza de nuevo";
                Play(mistakeSound);
            }
        }
        drone.volume = soundVolume * (Succeeded ? .4f : Mathf.Lerp(.6f, 1f, 1f - Remaining01));
        Draw();
    }
    private static int ReadKey()
    {
        int key = -1, count = 0;
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k == null) return -1;
        if (k.aKey.wasPressedThisFrame) { key = 0; count++; }
        if (k.wKey.wasPressedThisFrame) { key = 1; count++; }
        if (k.sKey.wasPressedThisFrame) { key = 2; count++; }
        if (k.dKey.wasPressedThisFrame) { key = 3; count++; }
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.A)) { key = 0; count++; }
        if (Input.GetKeyDown(KeyCode.W)) { key = 1; count++; }
        if (Input.GetKeyDown(KeyCode.S)) { key = 2; count++; }
        if (Input.GetKeyDown(KeyCode.D)) { key = 3; count++; }
#endif
        // Simultaneous directions are an error, rather than a way to guess.
        return count > 1 ? 4 : key;
    }
    private void Draw()
    {
        if (panel == null || pattern == null) return;
        timer.text = Succeeded ? "RESPIRACIÓN CONTROLADA" : Remaining.ToString("0.0") + " s";
        timer.color = Succeeded ? Green : Remaining01 < .3f ? Red : Gold;
        fill.localScale = new Vector3(Remaining01, 1f, 1f);
        for (int i = 0; i < pattern.Length; i++)
        {
            cards[i].color = mistakeFlash > 0f ? new Color(.35f, .05f, .07f) : i < progress ? new Color(.07f, .22f, .19f) : i == progress ? new Color(.24f, .16f, .085f) : new Color(.10f, .07f, .085f);
            labels[i].color = i < progress ? Green : i == progress ? Ivory : Gold;
            float shake = Succeeded ? .2f : letterShake * (1f + (1f - Remaining01) * .6f);
            labels[i].rectTransform.anchoredPosition = new Vector2(Mathf.Sin(clock * 37f + i * 2f), Mathf.Sin(clock * 29f + i * 4f)) * shake;
        }
    }
    public void EndChallenge()
    {
        IsRunning = Succeeded = Failed = false;
        if (drone != null) drone.Stop();
        if (feedback != null) feedback.Stop();
        if (panel != null) panel.SetActive(false);
        if (hudStored && zone != null) zone.showStealthHUD = oldHUD;
        hudStored = false;
        RestoreOffsets();
    }
    private void Play(AudioClip clip)
    { if (clip != null && feedback != null) feedback.PlayOneShot(clip, soundVolume); }
    private void BeginSRP(ScriptableRenderContext context, Camera cam) { BeginCamera(cam); }
    private void EndSRP(ScriptableRenderContext context, Camera cam) { EndCamera(cam); }
    private void BeginCamera(Camera cam)
    {
        if (!IsRunning || Failed || Time.timeScale <= 0f || zone == null || cam == null || cam.cameraType != CameraType.Game || offsets.ContainsKey(cam)) return;
        var room = zone.GetComponent<InfernalRoomCamera2D>();
        Camera target = room != null && room.roomCamera != null && room.roomCamera.isActiveAndEnabled ? room.roomCamera : Camera.main;
        if (cam != target) return;
        float strength = cameraShake * (Succeeded ? .35f : 1f + (1f - Remaining01) * .5f);
        Vector3 offset = new Vector3(Mathf.Sin(clock * 24.7f), Mathf.Sin(clock * 31.3f + 1f), 0f) * strength;
        cam.transform.position += offset; offsets.Add(cam, offset);
    }
    private void EndCamera(Camera cam)
    {
        if (cam != null && offsets.TryGetValue(cam, out Vector3 offset))
        { cam.transform.position -= offset; offsets.Remove(cam); }
    }
    private void RestoreOffsets()
    { foreach (var pair in offsets) if (pair.Key != null) pair.Key.transform.position -= pair.Value; offsets.Clear(); }
    private void BuildUI()
    {
        canvasObject = new GameObject("WatcherBreathCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(canvasObject, gameObject.scene);
        var canvas = canvasObject.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 180;
        var scaler = canvasObject.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f); scaler.matchWidthOrHeight = .5f;
        // Full-width safe-area container; the panel remains bottom-centre.
        var safe = new GameObject("SafeArea", typeof(RectTransform)); safe.transform.SetParent(canvasObject.transform, false);
        var safeRect = (RectTransform)safe.transform; safeArea = safeRect;
        safeRect.anchorMin = Vector2.zero; safeRect.anchorMax = Vector2.one; safeRect.offsetMin = safeRect.offsetMax = Vector2.zero;
        panel = Box(safe.transform, "BreathChallenge", new Vector2(0f, panelBottom + 130f), new Vector2(820f, 260f), Dark, new Vector2(.5f, 0f));
        Box(panel.transform, "GoldTop", new Vector2(0f, 130f), new Vector2(820f, 2f), Gold);
        Box(panel.transform, "GoldBottom", new Vector2(0f, -130f), new Vector2(820f, 2f), Gold);
        Box(panel.transform, "LeftCrimson", new Vector2(-410f, 0f), new Vector2(4f, 260f), Red);
        Box(panel.transform, "RightCrimson", new Vector2(410f, 0f), new Vector2(4f, 260f), Red);
        title = Text(panel.transform, "Title", new Vector2(0f, 98f), new Vector2(770f, 36f), 28f, Ivory);
        title.characterSpacing = 3f;
        subtitle = Text(panel.transform, "Instruction", new Vector2(0f, 63f), new Vector2(780f, 30f), 21f, Gold);
        labels = new TMP_Text[6]; cards = new UnityEngine.UI.Image[6];
        for (int i = 0; i < 6; i++)
        {
            var card = Box(panel.transform, "Key" + i, Vector2.zero, new Vector2(72f, 74f), Dark);
            cards[i] = card.GetComponent<UnityEngine.UI.Image>();
            Box(card.transform, "KeyUnderline", new Vector2(0f, -37f), new Vector2(72f, 2f), Gold);
            labels[i] = Text(card.transform, "Letter", Vector2.zero, new Vector2(70f, 70f), 38f, Ivory);
        }
        timer = Text(panel.transform, "Time", new Vector2(0f, -70f), new Vector2(740f, 30f), 22f, Gold);
        var track = Box(panel.transform, "AirTrack", new Vector2(0f, -104f), new Vector2(740f, 8f), new Color(.19f, .12f, .14f));
        var bar = Box(track.transform, "AirRemaining", Vector2.zero, new Vector2(740f, 8f), Red, new Vector2(0f, .5f));
        fill = (RectTransform)bar.transform; fill.pivot = new Vector2(0f, .5f); fill.anchoredPosition = Vector2.zero;
        panel.SetActive(false);
    }
    private static GameObject Box(Transform parent, string name, Vector2 position, Vector2 size, Color color, Vector2? anchor = null)
    {
        var g = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image)); g.transform.SetParent(parent, false);
        var r = (RectTransform)g.transform; r.anchorMin = r.anchorMax = anchor ?? new Vector2(.5f, .5f);
        r.sizeDelta = size; r.anchoredPosition = position;
        var image = g.GetComponent<UnityEngine.UI.Image>(); image.color = color; image.raycastTarget = false; return g;
    }
    private TMP_Text Text(Transform parent, string name, Vector2 position, Vector2 size, float fontSize, Color color)
    {
        var g = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)); g.transform.SetParent(parent, false);
        var t = g.GetComponent<TextMeshProUGUI>(); if (font != null) t.font = font;
        t.fontSize = fontSize; t.color = color; t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false;
        t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(.5f, .5f);
        t.rectTransform.anchoredPosition = position; t.rectTransform.sizeDelta = size; return t;
    }
    private void OnDisable()
    {
        EndChallenge();
        // A disabled challenge must not strand a frozen player.
        if (zone != null) zone.CancelBreathChallenge();
        Camera.onPreCull -= BeginCamera; Camera.onPostRender -= EndCamera;
        RenderPipelineManager.beginCameraRendering -= BeginSRP; RenderPipelineManager.endCameraRendering -= EndSRP;
    }
    private void OnDestroy()
    {
        if (canvasObject != null) Destroy(canvasObject);
        if (drone != null) Destroy(drone);
        if (feedback != null) Destroy(feedback);
    }
}
