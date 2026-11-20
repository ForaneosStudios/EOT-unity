using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace Echoes.GluttonyArena
{
    public sealed class ArenaVictoryFlow : MonoBehaviour
    {
        public BossArenaController2D arena;
        [Header("Assign Your Final Boss Defeat Movie")]
        public VideoClip defeatVideo;
        [Tooltip("Exact scene name or full scene path. Scene must be enabled in your build scene list.")]
        public string menuSceneName;
        public Sprite victoryBackground;
        public Sprite buttonFrame;
        public Font titleFont;
        public AudioSource[] battleAudioToPause;
        [Min(0)] public float fadeSeconds = 0.55f;
        [Header("Final Transition And Statistics")]
        [Min(0)] public float postMovieFadeSeconds = .45f;
        [Min(0)] public float postMovieBlackSeconds = .65f;
        [Min(0)] public float resultsRevealSeconds = .6f;
        public bool showRunStatistics = true;
        CanvasGroup transitionBlack;
        public bool IsRunning => running;
        bool running, loadingMenu, videoFailed, oldSimulation, oldCursorVisible, oldHudEnabled;
        float oldTimeScale;
        CursorLockMode oldCursor;
        MonoBehaviour[] locked;
        bool[] enabledStates;
        bool[] audioStates;
        ArenaHUD hud;
        Rigidbody2D player;
        GameObject canvasRoot, ownedEventSystem;
        CanvasGroup screenGroup, victoryGroup;
        RawImage movieImage;
        VideoPlayer video;
        RenderTexture texture;
        GameObject victoryPanel;
        Button menuButton;
        Text status;

        void Start()
        {
            if (arena == null) arena = GetComponent<BossArenaController2D>();
            if (arena != null) arena.onVictory.AddListener(Begin);
        }
        public void Begin()
        {
            if (running || !isActiveAndEnabled) return;
            running = true; loadingMenu = false;
            StartCoroutine(Sequence());
        }
        IEnumerator Sequence()
        {
            LockPlayer(); BuildScreen();
            yield return Fade(screenGroup, 0, 1);
            if (arena != null && arena.bossRoot != null) arena.bossRoot.SetActive(false);
            if (defeatVideo != null)
            {
                yield return PlayMovie();
            }
            else Debug.LogWarning("Arena Victory: assign Defeat Video to play your cinematic before the victory screen. Showing the screen without a movie for now.", this);
            // This is reached after loopPointReached (or a logged playback failure), never while a valid movie is still playing.
            // Keep the last movie frame visible until the black overlay fully covers it.
            yield return FadeTransition(1, postMovieFadeSeconds);
            if (video != null) video.Stop();
            movieImage.gameObject.SetActive(false);
            if (postMovieBlackSeconds > 0) yield return new WaitForSecondsRealtime(postMovieBlackSeconds);
            ShowVictory(); victoryGroup.alpha = 1;
            yield return FadeTransition(0, resultsRevealSeconds);
            menuButton.interactable = true;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(menuButton.gameObject);
        }
        IEnumerator PlayMovie()
        {
            videoFailed = false;
            texture = new RenderTexture(1920, 1080, 0); texture.Create(); movieImage.texture = texture;
            RenderTexture previous = RenderTexture.active; RenderTexture.active = texture; GL.Clear(true, true, Color.black); RenderTexture.active = previous;
            video = gameObject.AddComponent<VideoPlayer>(); video.playOnAwake = false; video.isLooping = false;
            video.waitForFirstFrame = true; video.clip = defeatVideo; video.renderMode = VideoRenderMode.RenderTexture; video.targetTexture = texture;
            video.audioOutputMode = VideoAudioOutputMode.Direct;
            video.controlledAudioTrackCount = (ushort)(defeatVideo.audioTrackCount > 0 ? 1 : 0);
            if (video.controlledAudioTrackCount > 0) { video.EnableAudioTrack(0, true); video.SetDirectAudioVolume(0, 1); }
            video.errorReceived += OnVideoError;
            video.Prepare(); float deadline = Time.realtimeSinceStartup + 20;
            while (!video.isPrepared && !videoFailed && Time.realtimeSinceStartup < deadline) yield return null;
            if (video.isPrepared && !videoFailed)
            {
                bool finished = false;
                VideoPlayer.EventHandler end = _ => finished = true;
                video.loopPointReached += end;
                movieImage.gameObject.SetActive(true); video.Play();
                deadline = Time.realtimeSinceStartup + (float)(video.length > 0 ? video.length : 120) + 20;
                while (!finished && !videoFailed && Time.realtimeSinceStartup < deadline) yield return null;
                if (!finished && !videoFailed) Debug.LogWarning("Arena Victory: movie playback timed out; showing victory instead of leaving the game locked.", this);
                video.loopPointReached -= end;
            }
            else Debug.LogWarning("Arena Victory: movie could not prepare; showing victory instead of leaving the game locked.", this);
            // Sequence fades this last frame to black before stopping the player.
        }
        void OnVideoError(VideoPlayer source, string message) { videoFailed = true; Debug.LogWarning("Arena defeat movie: " + message, this); }
        void ShowVictory()
        {
            Time.timeScale = 0;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            EnsureEventSystem(); victoryPanel.SetActive(true); victoryGroup.alpha = 0;
        }
        void BuildScreen()
        {
            canvasRoot = new GameObject("ArenaVictory_RuntimeUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
            Canvas canvas = canvasRoot.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 32760;
            CanvasScaler scaler = canvasRoot.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
            screenGroup = canvasRoot.GetComponent<CanvasGroup>(); screenGroup.alpha = 0;
            Image black = MakeImage("Black", canvasRoot.transform); Stretch(black.rectTransform); black.color = Color.black;
            GameObject movie = new GameObject("DefeatMovie", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            movie.transform.SetParent(canvasRoot.transform, false); Stretch(movie.GetComponent<RectTransform>());
            movieImage = movie.GetComponent<RawImage>();
            var fit = movie.GetComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = defeatVideo != null && defeatVideo.height > 0 ? (float)defeatVideo.width / defeatVideo.height : 16f / 9f;
            movie.SetActive(false);
            victoryPanel = new GameObject("VictoryScreen", typeof(RectTransform), typeof(CanvasGroup));
            victoryPanel.transform.SetParent(canvasRoot.transform, false); Stretch(victoryPanel.GetComponent<RectTransform>());
            victoryGroup = victoryPanel.GetComponent<CanvasGroup>();
            Image background = MakeImage("Background", victoryPanel.transform); Stretch(background.rectTransform);
            background.sprite = victoryBackground; background.color = victoryBackground != null ? Color.white : new Color(0.045f, 0.035f, 0.03f);
            Image shade = MakeImage("Shade", victoryPanel.transform); Stretch(shade.rectTransform); shade.color = new Color(0, 0, 0, 0.25f); shade.raycastTarget = false;
            MakeText("Title", victoryPanel.transform, new Vector2(0, showRunStatistics ? 410 : 175), new Vector2(1300, 125), 72, "VICTORIA", new Color(0.96f, 0.85f, 0.61f));
            MakeText("Subtitle", victoryPanel.transform, new Vector2(0, showRunStatistics ? 323 : 72), new Vector2(1400, 65), 29, "EL PECADO DE LA GULA HA SIDO VENCIDO", new Color(0.80f, 0.74f, 0.62f));
            if (showRunStatistics) Echoes.RunStatistics.DemoResultsPanel.Create(victoryPanel.transform,
                Echoes.RunStatistics.DemoRunTracker.CurrentSnapshot(), titleFont);
            Image button = MakeImage("ReturnToMenu", victoryPanel.transform);
            Center(button.rectTransform, new Vector2(0, showRunStatistics ? -350 : -115), new Vector2(650, 110));
            button.sprite = buttonFrame; button.color = buttonFrame != null ? Color.white : new Color(0.08f, 0.055f, 0.03f);
            menuButton = button.gameObject.AddComponent<Button>(); menuButton.targetGraphic = button;
            ColorBlock colors = menuButton.colors;
            colors.normalColor = Color.white; colors.highlightedColor = new Color(1, 0.90f, 0.70f);
            colors.selectedColor = colors.highlightedColor; colors.pressedColor = new Color(0.75f, 0.65f, 0.50f); colors.disabledColor = new Color(0.35f, 0.30f, 0.25f);
            menuButton.colors = colors; menuButton.interactable = false; menuButton.onClick.AddListener(ReturnToMenu);
            Text label = MakeText("Label", button.transform, new Vector2(0, -7), new Vector2(600, 60), 26, "VOLVER AL MENÚ", new Color(0.95f, 0.86f, 0.68f)); label.raycastTarget = false;
            status = MakeText("Status", victoryPanel.transform, new Vector2(0, showRunStatistics ? -465 : -235), new Vector2(1250, 90), 23, "", new Color(0.90f, 0.70f, 0.52f));
            victoryPanel.SetActive(false);
            Image fadeImage = MakeImage("FinalBlackTransition", canvasRoot.transform); Stretch(fadeImage.rectTransform); fadeImage.color = Color.black;
            transitionBlack = fadeImage.gameObject.AddComponent<CanvasGroup>(); transitionBlack.alpha = 0; transitionBlack.blocksRaycasts = false;
        }
        IEnumerator FadeTransition(float target, float seconds)
        {
            if (transitionBlack == null) yield break;
            transitionBlack.blocksRaycasts = true;
            float from = transitionBlack.alpha, elapsed = 0;
            while (elapsed < seconds)
            { elapsed += Time.unscaledDeltaTime; transitionBlack.alpha = Mathf.Lerp(from, target, Mathf.Clamp01(elapsed / seconds)); yield return null; }
            transitionBlack.alpha = target; transitionBlack.blocksRaycasts = target > 0;
        }
        Image MakeImage(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false); return go.GetComponent<Image>();
        }
        Text MakeText(string name, Transform parent, Vector2 at, Vector2 size, int fontSize, string value, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text)); go.transform.SetParent(parent, false);
            Text text = go.GetComponent<Text>(); Center(text.rectTransform, at, size);
            text.font = titleFont != null ? titleFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize; text.alignment = TextAnchor.MiddleCenter; text.color = color; text.text = value; text.raycastTarget = false;
            var shadow = go.AddComponent<Shadow>(); shadow.effectColor = new Color(0, 0, 0, 0.85f); shadow.effectDistance = new Vector2(1, -2);
            return text;
        }
        static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = Vector2.zero; r.offsetMax = Vector2.zero; }
        static void Center(RectTransform r, Vector2 at, Vector2 size) { r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f); r.anchoredPosition = at; r.sizeDelta = size; }
        IEnumerator Fade(CanvasGroup group, float from, float to)
        {
            if (fadeSeconds <= 0) { group.alpha = to; yield break; }
            float elapsed = 0;
            while (elapsed < fadeSeconds) { elapsed += Time.unscaledDeltaTime; group.alpha = Mathf.Lerp(from, to, elapsed / fadeSeconds); yield return null; }
            group.alpha = to;
        }
        void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            ownedEventSystem = new GameObject("ArenaVictory_EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
            ownedEventSystem.AddComponent<InputSystemUIInputModule>();
#else
            ownedEventSystem.AddComponent<StandaloneInputModule>();
#endif
        }
        void LockPlayer()
        {
            oldTimeScale = Time.timeScale; Time.timeScale = 1;
            oldCursor = Cursor.lockState; oldCursorVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            hud = arena != null ? arena.GetComponent<ArenaHUD>() : null;
            if (hud != null) { oldHudEnabled = hud.enabled; hud.enabled = false; }
            player = arena != null ? arena.player : null;
            var list = new List<MonoBehaviour>();
            if (player != null)
            {
                oldSimulation = player.simulated; player.linearVelocity = Vector2.zero; player.simulated = false;
                foreach (MonoBehaviour b in player.GetComponentsInChildren<MonoBehaviour>(true))
                    if (b != null && (b.GetType().Name == "PlayerMovement" || b.GetType().Name == "PlayerAttack" || b.GetType().Name == "PlayerDash" || b.GetType().Name == "PlayerSoulAbsorption" || b.GetType().Name == "PlayerParalysisCast")) list.Add(b);
            }
            locked = list.ToArray(); enabledStates = new bool[locked.Length];
            for (int i = 0; i < locked.Length; i++) { enabledStates[i] = locked[i].enabled; locked[i].enabled = false; }
            if (battleAudioToPause != null)
            {
                audioStates = new bool[battleAudioToPause.Length];
                for (int i = 0; i < battleAudioToPause.Length; i++) if (battleAudioToPause[i] != null)
                { audioStates[i] = battleAudioToPause[i].isPlaying; if (audioStates[i]) battleAudioToPause[i].Pause(); }
            }
        }
        public void ReturnToMenu()
        {
            if (loadingMenu || victoryPanel == null || !victoryPanel.activeSelf) return;
            int buildIndex = string.IsNullOrWhiteSpace(menuSceneName) ? -1 : SceneUtility.GetBuildIndexByScenePath(menuSceneName);
            if (string.IsNullOrWhiteSpace(menuSceneName) || (buildIndex < 0 && !Application.CanStreamedLevelBeLoaded(menuSceneName)))
            {
                status.text = "El menú no está disponible. Revisa la escena configurada.";
                Debug.LogError("Arena Victory: assign Menu Scene Name and enable that scene in the Build Profiles scene list.", this); return;
            }
            loadingMenu = true; menuButton.interactable = false; status.text = "Cargando menú...";
            StartCoroutine(LoadMenuAfterFade(buildIndex));
        }
        IEnumerator LoadMenuAfterFade(int buildIndex)
        {
            yield return FadeTransition(1, fadeSeconds);
            Time.timeScale = 1;
            AsyncOperation operation = null;
            try
            {
                operation = buildIndex >= 0 ? SceneManager.LoadSceneAsync(buildIndex, LoadSceneMode.Single) :
                    SceneManager.LoadSceneAsync(menuSceneName, LoadSceneMode.Single);
            }
            catch (System.Exception e) { Debug.LogException(e, this); }
            if (operation == null)
            {
                loadingMenu = false; Time.timeScale = 0; menuButton.interactable = true; status.text = "No se pudo abrir el menú.";
                yield return FadeTransition(0, fadeSeconds);
            }
        }
        [ContextMenu("Debug/Preview Victory Flow")]
        public void DebugPreview()
        {
            if (!Application.isPlaying) return;
            if (arena != null) arena.CompleteFight(); else Begin();
        }
        void OnDisable()
        {
            if (!running) return;
            StopAllCoroutines();
            if (video != null) { video.Stop(); video.errorReceived -= OnVideoError; Destroy(video); }
            if (texture != null) { texture.Release(); Destroy(texture); }
            if (canvasRoot != null) Destroy(canvasRoot);
            if (ownedEventSystem != null) Destroy(ownedEventSystem);
            if (player != null) { player.simulated = oldSimulation; player.linearVelocity = Vector2.zero; }
            if (locked != null) for (int i = 0; i < locked.Length; i++) if (locked[i] != null) locked[i].enabled = enabledStates[i];
            if (hud != null) hud.enabled = oldHudEnabled;
            if (battleAudioToPause != null && audioStates != null)
                for (int i = 0; i < battleAudioToPause.Length; i++) if (battleAudioToPause[i] != null && audioStates[i])
                { if (loadingMenu) battleAudioToPause[i].Stop(); else battleAudioToPause[i].UnPause(); }
            Time.timeScale = loadingMenu ? 1 : oldTimeScale;
            if (!loadingMenu) { Cursor.lockState = oldCursor; Cursor.visible = oldCursorVisible; }
            running = false;
        }
        void OnDestroy() { if (arena != null) arena.onVictory.RemoveListener(Begin); }
    }
}
