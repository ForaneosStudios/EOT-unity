using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;
using TMPro;

[DisallowMultipleComponent]
public class SceneLoadingScreen : MonoBehaviour
{
    [SerializeField] private Sprite loadingBackground;
    [SerializeField] private TMP_FontAsset loadingFont;
    [SerializeField] private Sprite loadingFillSprite;
    [SerializeField] private Sprite loadingBarFrameSprite;
    [SerializeField, Min(0f)] private float minimumLoadingTime = 8f;
    [SerializeField, Min(0.5f)] private float tipChangeInterval = 4f;
    [SerializeField] private string[] loadingTips =
    {
        "Cada fragmento guarda una parte de tu poder.",
        "El trono sigue esperando a su heredero.",
        "Tu cuerpo fue dividido. Tu voluntad permanece.",
        "Los Pecados conservan aquello que te pertenece.",
        "Hasta en el calabozo puede sobrevivir una llama."
    };

    private static bool transitionActive;
    private bool isWorker;
    private bool finished;
    private float savedTimeScale;
    private bool savedAudioPause;
    private PauseMenuController owner;
    private GameObject overlay;
    private CanvasGroup loadingGroup;
    private TMP_Text loadingText;
    private TMP_Text tipText;
    private RectTransform loadingFill;
    private int currentTip = -1;
    private float nextTipTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetTransitionState()
    {
        transitionActive = false;
    }

    public bool TryLoadScene(string sceneName)
    {
        if (transitionActive) return false;
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogError("Enable " + sceneName + " in Build Profiles > Scene List.", this);
            return false;
        }

        GameObject runtime = new GameObject("SceneLoadingTransition");
        SceneLoadingScreen worker = runtime.AddComponent<SceneLoadingScreen>();
        worker.loadingBackground = loadingBackground;
        worker.loadingFont = loadingFont;
        worker.loadingFillSprite = loadingFillSprite;
        worker.loadingBarFrameSprite = loadingBarFrameSprite;
        worker.minimumLoadingTime = minimumLoadingTime;
        worker.tipChangeInterval = tipChangeInterval;
        worker.loadingTips = loadingTips;
        worker.owner = GetComponent<PauseMenuController>();
        worker.savedTimeScale = Time.timeScale;
        worker.savedAudioPause = AudioListener.pause;
        worker.isWorker = true;
        transitionActive = true;
        DontDestroyOnLoad(runtime);
        worker.BuildOverlay();
        worker.StartCoroutine(worker.LoadRoutine(sceneName));
        return true;
    }

    private void BuildOverlay()
    {
        overlay = new GameObject("LoadingOverlay", typeof(Canvas), typeof(GraphicRaycaster));
        overlay.transform.SetParent(transform, false);
        Canvas canvas = overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32767;
        CanvasScaler scaler = overlay.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1366f, 768f);
        scaler.matchWidthOrHeight = 0.5f;
        CreateLoadingScreen();
    }

    private void RefreshLoadingText()
    {
        if (loadingText != null)
        {
            int dots = 1 + ((int)(Time.realtimeSinceStartup * 2f) % 3);
            loadingText.text = "CARGANDO" + new string('.', dots);
        }
        if (Time.realtimeSinceStartup >= nextTipTime)
        {
            ChangeTip();
            nextTipTime = Time.realtimeSinceStartup + Mathf.Max(0.5f, tipChangeInterval);
        }
    }

    private IEnumerator LoadRoutine(string sceneName)
    {
        Time.timeScale = 0f;
        AudioListener.pause = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        float started = Time.realtimeSinceStartup;
        yield return null;

        AsyncOperation operation = null;
        try
        {
            operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
            if (operation != null) operation.allowSceneActivation = false;
        }
        catch (System.Exception error)
        {
            Debug.LogError("Unable to load scene: " + error.Message, this);
        }

        if (operation == null)
        {
            FailTransition();
            yield break;
        }

        while (operation.progress < 0.9f ||
            Time.realtimeSinceStartup - started < minimumLoadingTime)
        {
            RefreshLoadingText();
            float sceneFraction = Mathf.Clamp01(operation.progress / 0.9f);
            float timeFraction = Mathf.Clamp01(
                (Time.realtimeSinceStartup - started) / Mathf.Max(0.1f, minimumLoadingTime));
            SetLoadingAmount(Mathf.Min(sceneFraction, timeFraction) * 0.95f);
            yield return null;
        }

        SetLoadingAmount(0.95f);
        operation.allowSceneActivation = true;
        while (!operation.isDone)
        {
            RefreshLoadingText();
            yield return null;
        }

        // PauseManager can be destroyed with the old scene. This worker persists.
        Time.timeScale = 1f;
        AudioListener.pause = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        yield return null;
        yield return null;

        // Keep the cover until automatically played menu videos have a first frame.
        VideoPlayer[] videos = FindObjectsByType<VideoPlayer>(FindObjectsSortMode.None);
        float videoDeadline = Time.realtimeSinceStartup + 10f;
        bool videoReady = false;
        while (!videoReady && Time.realtimeSinceStartup < videoDeadline)
        {
            videoReady = true;
            foreach (VideoPlayer video in videos)
            {
                if (video == null || !video.isActiveAndEnabled || !video.playOnAwake)
                    continue;
                bool hasSource = video.source == VideoSource.VideoClip
                    ? video.clip != null : !string.IsNullOrEmpty(video.url);
                if (hasSource && (!video.isPrepared || video.frame < 0))
                    videoReady = false;
            }
            RefreshLoadingText();
            if (!videoReady) yield return null;
        }

        SetLoadingAmount(1f);
        yield return new WaitForSecondsRealtime(0.2f);
        float fade = 0f;
        while (fade < 0.4f)
        {
            fade += Time.unscaledDeltaTime;
            if (loadingGroup != null)
                loadingGroup.alpha = 1f - Mathf.Clamp01(fade / 0.4f);
            yield return null;
        }

        finished = true;
        transitionActive = false;
        Destroy(gameObject);
    }

    private void FailTransition()
    {
        Time.timeScale = savedTimeScale;
        AudioListener.pause = savedAudioPause;
        if (owner != null) owner.CancelMenuLoading();
        finished = true;
        transitionActive = false;
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (isWorker && !finished)
        {
            transitionActive = false;
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }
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


}
