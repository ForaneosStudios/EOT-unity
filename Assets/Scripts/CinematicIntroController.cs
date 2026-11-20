using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;
using TMPro;

[DisallowMultipleComponent]
public class CinematicIntroController : MonoBehaviour
{
    [SerializeField] private VideoClip introClip;
    [SerializeField] private Canvas menuCanvas;
    [SerializeField] private IntroSkipPrompt introSkipPrompt;
    [SerializeField] private string nextSceneName = "Chapter01";

    [Header("Transition to Chapter01")]
    [SerializeField, Min(0.05f)] private float fadeToBlackDuration = 1f;
    [SerializeField, Min(0f)] private float blackHoldDuration = 0.2f;
    [SerializeField, Min(0.05f)] private float fadeFromBlackDuration = 1.5f;

    [Header("Loading Screen")]
    [SerializeField] private Sprite loadingBackground;
    [SerializeField] private TMP_FontAsset loadingFont;
    [SerializeField, Min(0f)] private float minimumLoadingTime = 2.5f;

    [SerializeField] private Sprite loadingFillSprite;
    [SerializeField] private Sprite loadingBarFrameSprite;
    [SerializeField, Min(0.5f)] private float tipChangeInterval = 4f;
    [SerializeField] private string[] loadingTips =
    {
        "Cada fragmento guarda una parte de tu poder.",
        "El trono sigue esperando a su heredero.",
        "Tu cuerpo fue dividido. Tu voluntad permanece.",
        "Los Pecados conservan aquello que te pertenece.",
        "Hasta en el calabozo puede sobrevivir una llama."
    };

    private RectTransform loadingFill;
    private TMP_Text tipText;
    private int currentTip = -1;
    private float nextTipTime;
    private CanvasGroup loadingGroup;
    private TMP_Text loadingText;
    private bool videoPrepared;

    private readonly List<VideoPlayer> pausedPlayers = new List<VideoPlayer>();
    private VideoPlayer introPlayer;
    private RenderTexture videoTexture;
    private GameObject overlay;
    private bool busy;
    private bool loadingScene;
    private bool menuWasEnabled;
    private CanvasGroup sceneFadeGroup;
    private bool transitionStarted;
    private bool videoFinished;

    public void PlayIntro()
    {
        if (busy) return;

        if (introClip == null || menuCanvas == null)
        {
            Debug.LogError("Assign Intro Clip and Menu Canvas on CinematicIntroController.", this);
            return;
        }

        if (!Application.CanStreamedLevelBeLoaded(nextSceneName))
        {
            Debug.LogError("Add and enable " + nextSceneName + " in Build Profiles > Scene List.", this);
            return;
        }

        Echoes.RunStatistics.DemoRunTracker.BeginNewRun();
        busy = true;
        videoPrepared = false;
        loadingScene = false;
        transitionStarted = false;
        videoFinished = false;
        menuWasEnabled = menuCanvas.enabled;
        pausedPlayers.Clear();

        foreach (VideoPlayer player in FindObjectsByType<VideoPlayer>(FindObjectsSortMode.None))
        {
            if (player.isPlaying)
            {
                pausedPlayers.Add(player);
                player.Pause();
            }
        }

        CreateOverlay();
        menuCanvas.enabled = false;

        introPlayer = overlay.AddComponent<VideoPlayer>();
        introPlayer.playOnAwake = false;
        introPlayer.source = VideoSource.VideoClip;
        introPlayer.clip = introClip;
        introPlayer.isLooping = false;
        introPlayer.waitForFirstFrame = true;
        introPlayer.renderMode = VideoRenderMode.RenderTexture;
        introPlayer.targetTexture = videoTexture;
        introPlayer.audioOutputMode = VideoAudioOutputMode.Direct;

        if (introClip.audioTrackCount > 0)
        {
            introPlayer.controlledAudioTrackCount = 1;
            introPlayer.EnableAudioTrack(0, true);
            introPlayer.SetDirectAudioMute(0, false);
            introPlayer.SetDirectAudioVolume(0, 1f);
        }

        introPlayer.prepareCompleted += OnPrepared;
        introPlayer.loopPointReached += OnFinished;
        introPlayer.errorReceived += OnVideoError;
        introPlayer.Prepare();
        StartCoroutine(PrepareAndPlay());
    }

    private void CreateOverlay()
    {
        overlay = new GameObject("CinematicOverlay", typeof(Canvas), typeof(GraphicRaycaster));
        overlay.transform.SetParent(transform, false);
        Canvas canvas = overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32767;
        CanvasScaler scaler = overlay.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1366f, 768f);
        scaler.matchWidthOrHeight = 0.5f;

        GameObject background = new GameObject("BlackBackground", typeof(RectTransform), typeof(Image));
        background.transform.SetParent(overlay.transform, false);
        Stretch(background.GetComponent<RectTransform>());
        background.GetComponent<Image>().color = Color.black;

        videoTexture = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32);
        videoTexture.Create();
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = videoTexture;
        GL.Clear(true, true, Color.black);
        RenderTexture.active = previous;

        GameObject screen = new GameObject("CinematicScreen",
            typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
        screen.transform.SetParent(background.transform, false);
        Stretch(screen.GetComponent<RectTransform>());
        screen.GetComponent<RawImage>().texture = videoTexture;
        screen.GetComponent<RawImage>().raycastTarget = false;
        AspectRatioFitter fitter = screen.GetComponent<AspectRatioFitter>();
        fitter.aspectRatio = (float)introClip.width / Mathf.Max(1f, introClip.height);
        fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        CreateLoadingScreen();
        CreateSceneFade();
    }

    // A black UI image ABOVE the video and the loading screen.
    // It remains visible while the next scene loads.
    private void CreateSceneFade()
    {
        GameObject fade = new GameObject("ChapterTransitionFade",
            typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        fade.transform.SetParent(overlay.transform, false);
        Stretch(fade.GetComponent<RectTransform>());

        Image image = fade.GetComponent<Image>();
        image.color = Color.black;
        image.raycastTarget = false;

        sceneFadeGroup = fade.GetComponent<CanvasGroup>();
        sceneFadeGroup.alpha = 0f;
        sceneFadeGroup.interactable = false;
        sceneFadeGroup.blocksRaycasts = false;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private void CreateLoadingScreen()
    {
        GameObject root = new GameObject("LoadingScreen",
            typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        root.transform.SetParent(overlay.transform, false);
        Stretch(root.GetComponent<RectTransform>());
        root.GetComponent<Image>().color = Color.black;
        loadingGroup = root.GetComponent<CanvasGroup>();

        if (loadingBackground != null)
        {
            GameObject art = new GameObject("LoadingBackground",
                typeof(RectTransform), typeof(Image));
            art.transform.SetParent(root.transform, false);
            Stretch(art.GetComponent<RectTransform>());
            Image image = art.GetComponent<Image>();
            image.sprite = loadingBackground;
            image.preserveAspect = true;
            image.raycastTarget = false;
        }

        GameObject label = new GameObject("LoadingText",
            typeof(RectTransform), typeof(TextMeshProUGUI));
        label.transform.SetParent(root.transform, false);
        RectTransform rect = label.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(700f, 65f);
        rect.anchoredPosition = new Vector2(0f, 101f);
        loadingText = label.GetComponent<TextMeshProUGUI>();
        if (loadingFont != null) loadingText.font = loadingFont;
        loadingText.fontSize = 30f;
        loadingText.color = new Color32(244, 221, 198, 255);
        loadingText.alignment = TextAlignmentOptions.Center;
        loadingText.raycastTarget = false;
        loadingText.text = "CARGANDO...";
        CreateLoadingBar(root.transform);

        GameObject tip = new GameObject("LoadingTip",
            typeof(RectTransform), typeof(TextMeshProUGUI));
        tip.transform.SetParent(root.transform, false);
        RectTransform tipRect = tip.GetComponent<RectTransform>();
        tipRect.anchorMin = tipRect.anchorMax = new Vector2(0.5f, 0f);
        tipRect.pivot = new Vector2(0.5f, 0f);
        tipRect.sizeDelta = new Vector2(1100f, 46f);
        tipRect.anchoredPosition = new Vector2(0f, 17f);
        tipText = tip.GetComponent<TextMeshProUGUI>();
        if (loadingFont != null) tipText.font = loadingFont;
        tipText.fontSize = 21f;
        tipText.color = new Color32(209, 196, 176, 255);
        tipText.alignment = TextAlignmentOptions.Center;
        tipText.raycastTarget = false;
        currentTip = -1;
        ChangeTip();
        nextTipTime = Time.realtimeSinceStartup + Mathf.Max(0.5f, tipChangeInterval);
    }

    private void CreateLoadingBar(Transform parent)
    {
        if (loadingBarFrameSprite != null)
        {
            CreateIllustratedLoadingBar(parent);
            return;
        }
        GameObject border = new GameObject("LoadingBar",
            typeof(RectTransform), typeof(Image));
        border.transform.SetParent(parent, false);
        RectTransform rect = border.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(500f, 20f);
        rect.anchoredPosition = new Vector2(0f, 73f);
        border.GetComponent<Image>().color = new Color32(80, 65, 59, 255);
        border.GetComponent<Image>().raycastTarget = false;

        GameObject track = new GameObject("Track", typeof(RectTransform), typeof(Image));
        track.transform.SetParent(border.transform, false);
        RectTransform trackRect = track.GetComponent<RectTransform>();
        Stretch(trackRect);
        trackRect.offsetMin = new Vector2(2f, 2f);
        trackRect.offsetMax = new Vector2(-2f, -2f);
        track.GetComponent<Image>().color = new Color32(14, 8, 9, 255);
        track.GetComponent<Image>().raycastTarget = false;

        GameObject fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fill.transform.SetParent(track.transform, false);
        loadingFill = fill.GetComponent<RectTransform>();
        loadingFill.anchorMin = Vector2.zero;
        loadingFill.anchorMax = new Vector2(0f, 1f);
        loadingFill.offsetMin = loadingFill.offsetMax = Vector2.zero;
        Image image = fill.GetComponent<Image>();
        image.sprite = loadingFillSprite;
        image.color = loadingFillSprite == null ? new Color32(181, 18, 27, 255) : Color.white;
        image.raycastTarget = false;

        for (int i = 0; i < 2; i++)
        {
            GameObject end = new GameObject("EndCap", typeof(RectTransform), typeof(Image));
            end.transform.SetParent(border.transform, false);
            RectTransform endRect = end.GetComponent<RectTransform>();
            endRect.anchorMin = endRect.anchorMax = new Vector2(i, 0.5f);
            endRect.sizeDelta = new Vector2(17f, 17f);
            endRect.anchoredPosition = Vector2.zero;
            endRect.localRotation = Quaternion.Euler(0f, 0f, 45f);
            end.GetComponent<Image>().color = new Color32(95, 67, 61, 255);
            end.GetComponent<Image>().raycastTarget = false;
        }
    }

    private void CreateIllustratedLoadingBar(Transform parent)
    {
        GameObject root = new GameObject("LoadingBar", typeof(RectTransform));
        root.transform.SetParent(parent, false);
        RectTransform rect = root.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(560f, 210f);
        rect.anchoredPosition = new Vector2(0f, 83f);

        GameObject track = new GameObject("Track", typeof(RectTransform), typeof(Image));
        track.transform.SetParent(root.transform, false);
        RectTransform slot = track.GetComponent<RectTransform>();
        // Matches the actual alpha opening of the supplied LoadingBarFrame.png.
        slot.anchorMin = new Vector2(0.083f, 0.462f);
        slot.anchorMax = new Vector2(0.917f, 0.535f);
        slot.offsetMin = slot.offsetMax = Vector2.zero;
        Image dark = track.GetComponent<Image>();
        dark.color = new Color32(14, 8, 9, 255);
        dark.raycastTarget = false;

        GameObject fill = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fill.transform.SetParent(track.transform, false);
        loadingFill = fill.GetComponent<RectTransform>();
        loadingFill.anchorMin = Vector2.zero;
        loadingFill.anchorMax = new Vector2(0f, 1f);
        loadingFill.offsetMin = loadingFill.offsetMax = Vector2.zero;
        Image red = fill.GetComponent<Image>();
        red.sprite = loadingFillSprite;
        red.color = loadingFillSprite == null ? new Color32(181, 18, 27, 255) : Color.white;
        red.raycastTarget = false;

        GameObject frame = new GameObject("Frame", typeof(RectTransform), typeof(Image));
        frame.transform.SetParent(root.transform, false);
        Stretch(frame.GetComponent<RectTransform>());
        Image art = frame.GetComponent<Image>();
        art.sprite = loadingBarFrameSprite;
        art.color = Color.white;
        art.raycastTarget = false;
    }

    private void SetLoadingAmount(float amount)
    {
        if (loadingFill != null)
            loadingFill.anchorMax = new Vector2(Mathf.Clamp01(amount), 1f);
    }

    private void ChangeTip()
    {
        if (tipText == null) return;
        if (loadingTips == null || loadingTips.Length == 0)
        {
            tipText.text = "";
            return;
        }

        // Select another item without an immediate repeat.
        if (loadingTips.Length == 1) currentTip = 0;
        else if (currentTip < 0) currentTip = Random.Range(0, loadingTips.Length);
        else currentTip = (currentTip + Random.Range(1, loadingTips.Length)) % loadingTips.Length;
        tipText.text = loadingTips[currentTip];
    }

    private IEnumerator PrepareAndPlay()
    {
        float startTime = Time.realtimeSinceStartup;
        // Yield once so the loading screen can be rendered.
        yield return null;
        while (busy && (!videoPrepared ||
            Time.realtimeSinceStartup - startTime < minimumLoadingTime))
        {
            if (!videoPrepared && Time.realtimeSinceStartup - startTime > 30f)
            {
                RestoreMenu("Video preparation timed out. Check Intro Clip.");
                yield break;
            }

            // This is a visual waiting indicator, not video download percentage.
            float waitingFraction = Mathf.Clamp01(
                (Time.realtimeSinceStartup - startTime) / Mathf.Max(0.1f, minimumLoadingTime));
            SetLoadingAmount(waitingFraction * 0.95f);
            if (Time.realtimeSinceStartup >= nextTipTime)
            {
                ChangeTip();
                nextTipTime = Time.realtimeSinceStartup + Mathf.Max(0.5f, tipChangeInterval);
            }

            if (loadingText != null)
            {
                int dots = 1 + ((int)((Time.realtimeSinceStartup - startTime) * 2f) % 3);
                loadingText.text = "CARGANDO" + new string('.', dots);
            }
            yield return null;
        }

        if (!busy || introPlayer == null) yield break;

        SetLoadingAmount(1f);
        yield return new WaitForSecondsRealtime(0.2f);
        if (!busy || introPlayer == null) yield break;
        // Fade to black, then start the clip with its original audio.
        float elapsed = 0f;
        while (elapsed < 0.3f && loadingGroup != null)
        {
            elapsed += Time.unscaledDeltaTime;
            loadingGroup.alpha = 1f - Mathf.Clamp01(elapsed / 0.3f);
            yield return null;
        }
        if (!busy || introPlayer == null) yield break;
        if (loadingGroup != null) loadingGroup.gameObject.SetActive(false);
        if (introSkipPrompt == null || !introSkipPrompt.isActiveAndEnabled)
            introSkipPrompt = GetComponent<IntroSkipPrompt>();
        if (introSkipPrompt == null)
            introSkipPrompt = gameObject.AddComponent<IntroSkipPrompt>();

        introSkipPrompt.enabled = true;
        introSkipPrompt.BeginIntro(overlay.transform, SkipIntro, loadingFont);
        introPlayer.Play();
    }

    private void OnPrepared(VideoPlayer player)
    {
        videoPrepared = true;
    }

    private void Update()
    {
        // Start fading during the LAST seconds of the video, when its
        // duration is available. OnFinished provides a fallback.
        if (!busy || transitionStarted || introPlayer == null ||
            !introPlayer.isPlaying || !videoPrepared)
            return;

        double length = introPlayer.length;
        if (length <= 0d || double.IsNaN(length) || double.IsInfinity(length))
            return;

        if (introPlayer.time >= length - fadeToBlackDuration)
            StartCoroutine(FadeVideoAndLoadChapter());
    }

    private void OnFinished(VideoPlayer player)
    {
        if (!busy || loadingScene) return;
        videoFinished = true;

        // Video duration can be unavailable on some platforms.
        if (!transitionStarted)
            StartCoroutine(FadeVideoAndLoadChapter());
    }

    public void SkipIntro()
    {
        if (!busy || transitionStarted || introPlayer == null || !introPlayer.isPlaying)
            return;

        videoFinished = true;
        StartCoroutine(FadeVideoAndLoadChapter());
    }

    private IEnumerator FadeVideoAndLoadChapter()
    {
        transitionStarted = true;
        introSkipPrompt?.EndIntro();

        // Keep the picture visible while fading, including when skipped.
        yield return FadeSceneImageTo(1f, fadeToBlackDuration);

        // Wait for natural completion unless the player requested a skip.
        while (!videoFinished)
            yield return null;

        loadingScene = true;
        if (introPlayer != null && introPlayer.isPlaying)
            introPlayer.Stop();

        if (blackHoldDuration > 0f)
            yield return new WaitForSecondsRealtime(blackHoldDuration);

        // The coroutine must SURVIVE the unloading of Menu.
        // DontDestroyOnLoad only works with root GameObjects.
        transform.SetParent(null, true);
        DontDestroyOnLoad(gameObject);

        AsyncOperation operation = SceneManager.LoadSceneAsync(
            nextSceneName, LoadSceneMode.Single);
        if (operation == null)
        {
            Debug.LogError("Could not load scene: " + nextSceneName, this);
            Destroy(gameObject);
            yield break;
        }

        while (!operation.isDone)
            yield return null;

        // Leave one frame for Chapter01 to draw behind the black fade.
        yield return null;
        yield return FadeSceneImageTo(0f, fadeFromBlackDuration);

        Cleanup();
        Destroy(gameObject);
    }

    private IEnumerator FadeSceneImageTo(float target, float duration)
    {
        if (sceneFadeGroup == null) yield break;

        float start = sceneFadeGroup.alpha;
        float elapsed = 0f;
        duration = Mathf.Max(0.05f, duration);

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            sceneFadeGroup.alpha = Mathf.Lerp(start, target,
                Mathf.Clamp01(elapsed / duration));
            yield return null;
        }

        sceneFadeGroup.alpha = target;
    }

    private void OnVideoError(VideoPlayer player, string message)
    {
        if (!loadingScene) RestoreMenu("Cinematic playback failed: " + message);
    }

    private void RestoreMenu(string message)
    {
        Debug.LogError(message, this);
        StopAllCoroutines();
        Cleanup();
        if (menuCanvas != null) menuCanvas.enabled = menuWasEnabled;
        foreach (VideoPlayer player in pausedPlayers)
        {
            if (player != null) player.Play();
        }
        pausedPlayers.Clear();
        busy = false;
        Echoes.RunStatistics.DemoRunTracker.AbandonCurrentRun("intro_failed");
    }

    private void Cleanup()
    {
        introSkipPrompt?.EndIntro();
        sceneFadeGroup = null;
        loadingGroup = null;
        loadingText = null;
        loadingFill = null;
        tipText = null;
        if (introPlayer != null)
        {
            introPlayer.prepareCompleted -= OnPrepared;
            introPlayer.loopPointReached -= OnFinished;
            introPlayer.errorReceived -= OnVideoError;
            introPlayer.Stop();
            introPlayer.targetTexture = null;
            introPlayer = null;
        }
        if (overlay != null)
        {
            Destroy(overlay);
            overlay = null;
        }
        if (videoTexture != null)
        {
            videoTexture.Release();
            Destroy(videoTexture);
            videoTexture = null;
        }
    }

    private void OnDestroy()
    {
        Cleanup();
    }
}

