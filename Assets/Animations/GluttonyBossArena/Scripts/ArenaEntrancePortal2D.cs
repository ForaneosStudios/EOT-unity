using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using TMPro;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
namespace Echoes.GluttonyArena
{
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class ArenaEntrancePortal2D : MonoBehaviour
    {
        public Rigidbody2D player;
        public Transform destination;
        public BossArenaController2D arena;
        public VideoClip introVideo;
        [Tooltip("Additional controls. These are merged with automatic movement/attack/dash detection.")]
        public MonoBehaviour[] controlsToDisable;
        [Min(0)] public float fadeSeconds = .5f;
        public bool logTransition = true;
        [Header("Loading Screen - After The Cinematic")]
        public bool showLoadingScreen = true;
        [Min(0)] public float minimumLoadingTime = 2.5f;
        public Sprite loadingBackground, loadingFillSprite, loadingBarFrameSprite;
        public TMP_FontAsset loadingFont;
        [Min(.5f)] public float tipChangeInterval = 4;
        public string[] loadingTips = {"Cada fragmento guarda una parte de tu poder.", "El trono sigue esperando a su heredero.",
            "Tu cuerpo fue dividido. Tu voluntad permanece.", "Los Pecados conservan aquello que te pertenece.", "Hasta en el calabozo puede sobrevivir una llama."};
        [Tooltip("Optional. The editor updater attaches this to Player and finds its Idle state.")]
        public ArenaPlayerTransitionLock transitionLock;
        public static bool IsBusy => busy;
        static bool busy;
        bool near, running, videoFailed, arrived, completed, preparedArena;
        Vector3 arrival;
        Canvas canvas;
        CanvasGroup black;
        RawImage screen;
        VideoPlayer video;
        RenderTexture texture;
        ArenaLoadingScreen loading;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { busy = false; }
        void OnTriggerEnter2D(Collider2D other) { if (player != null && other.attachedRigidbody == player) near = true; }
        void OnTriggerExit2D(Collider2D other) { if (player != null && other.attachedRigidbody == player) near = false; }
        void Update()
        {
            if (!near || busy || Time.timeScale <= 0 || !PressedE()) return;
            if (player == null || destination == null || arena == null)
            { Debug.LogError("Arena Entrance: assign Player, Destination and Arena.", this); return; }
            if (arena.Phase != BossArenaController2D.ArenaPhase.Waiting) return;
            StartCoroutine(Travel());
        }
        IEnumerator Travel()
        {
            busy = running = true; near = false; arrived = completed = preparedArena = false;
            try
            {
                if (transitionLock == null) transitionLock = player.GetComponent<ArenaPlayerTransitionLock>();
                if (transitionLock == null) transitionLock = player.gameObject.AddComponent<ArenaPlayerTransitionLock>();
                transitionLock.Begin(player, controlsToDisable);
                // Entry triggers may not begin combat during a movie or loading frame.
                arena.SetEntranceTransitionPending(true);
                CreateOverlay(); yield return Fade(0, 1);
                if (introVideo != null) yield return PlayMovie();
                else screen.gameObject.SetActive(false);
                if (showLoadingScreen) loading = ArenaLoadingScreen.Create(black.transform, this);
                float loadingStarted = Time.realtimeSinceStartup;
                yield return null; // Render loading before doing room setup.
                arrival = new Vector3(destination.position.x, destination.position.y, player.transform.position.z);
                arrived = true; PlacePlayer(); transitionLock.ResetPose(); PlacePlayer();
                var respawn = player.GetComponent<PlayerRespawn>();
                if (respawn != null) respawn.SetCheckpoint((Vector2)arrival);
                else Debug.LogWarning("Arena Entrance: missing PlayerRespawn; checkpoint was not updated.", this);
                arena.PrepareEntrancePresentation(); preparedArena = true;
                yield return null; yield return null;
                // This is room preparation feedback, not a network/scene-download percentage.
                while (showLoadingScreen && Time.realtimeSinceStartup - loadingStarted < minimumLoadingTime)
                {
                    if (loading != null) loading.SetProgress(.2f + .75f * Mathf.Clamp01((Time.realtimeSinceStartup - loadingStarted) / Mathf.Max(.01f, minimumLoadingTime)));
                    yield return null;
                }
                if (loading != null) { loading.SetProgress(1); yield return new WaitForSecondsRealtime(.15f); loading.gameObject.SetActive(false); }
                PlacePlayer(); yield return Fade(1, 0);
                completed = true;
            }
            finally { Finish(); }
            // Controls and camera are ready before the boss begins its initial fall.
            if (completed && arena != null) arena.FinishEntrancePresentation(true);
        }
        IEnumerator PlayMovie()
        {
            texture = new RenderTexture(1920, 1080, 0, RenderTextureFormat.ARGB32); texture.Create();
            var previous = RenderTexture.active; RenderTexture.active = texture; GL.Clear(true, true, Color.black); RenderTexture.active = previous;
            screen.texture = texture;
            video = gameObject.AddComponent<VideoPlayer>(); video.playOnAwake = false; video.isLooping = false;
            video.waitForFirstFrame = true; video.clip = introVideo; video.renderMode = VideoRenderMode.RenderTexture; video.targetTexture = texture;
            video.audioOutputMode = VideoAudioOutputMode.Direct;
            video.controlledAudioTrackCount = (ushort)(introVideo.audioTrackCount > 0 ? 1 : 0);
            if (video.controlledAudioTrackCount > 0) { video.EnableAudioTrack(0, true); video.SetDirectAudioVolume(0, 1); }
            video.errorReceived += OnVideoError; videoFailed = false; video.Prepare();
            float deadline = Time.realtimeSinceStartup + 20;
            while (!video.isPrepared && !videoFailed && Time.realtimeSinceStartup < deadline) yield return null;
            if (video.isPrepared && !videoFailed)
            {
                bool ended = false; VideoPlayer.EventHandler finished = _ => ended = true;
                video.loopPointReached += finished; screen.gameObject.SetActive(true); video.Play();
                deadline = Time.realtimeSinceStartup + (float)(video.length > 0 ? video.length : 120) + 15;
                while (!ended && !videoFailed && Time.realtimeSinceStartup < deadline) yield return null;
                video.loopPointReached -= finished;
                if (!ended && !videoFailed) Debug.LogWarning("Arena Entrance: video timed out; continuing safely.", this);
            }
            else Debug.LogWarning("Arena Entrance: video could not prepare; continuing safely.", this);
            video.Stop(); screen.gameObject.SetActive(false);
        }
        void PlacePlayer()
        {
            if (!arrived || player == null) return;
            player.transform.position = arrival; player.position = arrival;
            player.linearVelocity = Vector2.zero; player.angularVelocity = 0; Physics2D.SyncTransforms();
        }
        void Finish()
        {
            if (!running) return;
            PlacePlayer();
            if (transitionLock != null)
            {
                if (completed) transitionLock.Release(); else transitionLock.RestoreImmediately();
            }
            if (!completed && arena != null)
            {
                if (preparedArena) arena.FinishEntrancePresentation(false);
                else arena.SetEntranceTransitionPending(false);
            }
            if (video != null) { video.Stop(); video.errorReceived -= OnVideoError; video.targetTexture = null; Destroy(video); }
            if (texture != null) { texture.Release(); Destroy(texture); }
            if (canvas != null) Destroy(canvas.gameObject);
            running = false; busy = false;
            if (logTransition && player != null) Debug.Log("[Arena Entrance] " + (completed ? "READY" : "CANCELLED") + " Player=" + player.position + " Destination=" + (destination != null ? destination.position.ToString() : "missing"), this);
        }
        void OnVideoError(VideoPlayer source, string message) { videoFailed = true; Debug.LogWarning("Arena intro: " + message, this); }
        IEnumerator Fade(float from, float to)
        {
            if (black == null) yield break;
            if (fadeSeconds <= 0) { black.alpha = to; yield break; }
            float elapsed = 0;
            while (elapsed < fadeSeconds)
            { elapsed += Time.unscaledDeltaTime; black.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / fadeSeconds)); yield return null; }
            black.alpha = to;
        }
        void CreateOverlay()
        {
            var root = new GameObject("ArenaEntrance_Overlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas = root.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 32767;
            var scaler = root.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1366, 768); scaler.matchWidthOrHeight = .5f;
            var background = new GameObject("Black", typeof(RectTransform), typeof(Image), typeof(CanvasGroup)); background.transform.SetParent(root.transform, false);
            Stretch(background.GetComponent<RectTransform>()); background.GetComponent<Image>().color = Color.black;
            black = background.GetComponent<CanvasGroup>(); black.alpha = 0; black.blocksRaycasts = true;
            var image = new GameObject("Video", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter)); image.transform.SetParent(background.transform, false);
            Stretch(image.GetComponent<RectTransform>()); screen = image.GetComponent<RawImage>(); screen.raycastTarget = false;
            var fitter = image.GetComponent<AspectRatioFitter>(); fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = introVideo != null && introVideo.height > 0 ? (float)introVideo.width / introVideo.height : 16f / 9;
            image.SetActive(false);
        }
        static void Stretch(RectTransform rect) { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero; }
        void OnDisable() { if (running) { StopAllCoroutines(); Finish(); } }
        static bool PressedE()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.E);
#else
            return false;
#endif
        }
        void OnGUI()
        {
            if (near && !busy) GUI.Box(new Rect(Screen.width / 2f - 145, Screen.height - 110, 290, 45), "[ E ] ENTRAR A LA SALA DEL JEFE");
        }
    }
}
