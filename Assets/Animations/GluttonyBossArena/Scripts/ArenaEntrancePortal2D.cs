using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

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

        [Tooltip("Optional: replaces the automatic list if not empty.")]
        public MonoBehaviour[] controlsToDisable;

        [Min(0)]
        public float fadeSeconds = 0.5f;

        [Tooltip("Logs the origin, destination and final player position.")]
        public bool logTransition = true;

        private bool near;
        private bool running;
        private bool wasSimulated;
        private static bool busy;

        private MonoBehaviour[] locked;
        private bool[] states;

        private Canvas canvas;
        private CanvasGroup black;
        private RawImage screen;
        private VideoPlayer video;
        private RenderTexture texture;

        private bool videoFailed;
        private bool arrived;
        private Vector3 arrivalPosition;
        private RigidbodyInterpolation2D savedInterpolation;

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (player != null &&
                other.attachedRigidbody == player)
            {
                near = true;
            }
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (player != null &&
                other.attachedRigidbody == player)
            {
                near = false;
            }
        }

        private void Update()
        {
            if (!near || busy || Time.timeScale <= 0 || !PressedE())
                return;

            if (player == null ||
                destination == null ||
                arena == null)
            {
                Debug.LogError(
                    "Arena Entrance: assign Player, Destination and Arena.",
                    this
                );
                return;
            }

            StartCoroutine(Travel());
        }

        private IEnumerator Travel()
        {
            busy = true;
            running = true;
            near = false;
            arrived = false;

            if (logTransition)
            {
                Debug.Log(
                    "[Arena Entrance] START: Player=" +
                    player.transform.position.ToString("F2") +
                    " Rigidbody=" + player.position.ToString("F2") +
                    " Destination=" + destination.position.ToString("F2") +
                    " Marker=" + destination.name,
                    this
                );
            }

            try
            {
                Lock();
                CreateOverlay();

                yield return Fade(0, 1);

                if (introVideo != null)
                {
                    texture = new RenderTexture(1920, 1080, 0);
                    texture.Create();
                    screen.texture = texture;

                    video = gameObject.AddComponent<VideoPlayer>();
                    video.playOnAwake = false;
                    video.isLooping = false;
                    video.clip = introVideo;
                    video.renderMode = VideoRenderMode.RenderTexture;
                    video.targetTexture = texture;
                    video.audioOutputMode = VideoAudioOutputMode.Direct;
                    video.errorReceived += OnVideoError;

                    video.Prepare();

                    float deadline = Time.realtimeSinceStartup + 20;

                    while (!video.isPrepared &&
                           !videoFailed &&
                           Time.realtimeSinceStartup < deadline)
                    {
                        yield return null;
                    }

                    if (video.isPrepared && !videoFailed)
                    {
                        bool ended = false;

                        VideoPlayer.EventHandler end =
                            _ => ended = true;

                        video.loopPointReached += end;

                        screen.gameObject.SetActive(true);
                        video.Play();

                        double seconds =
                            video.length > 0 ? video.length : 120;

                        deadline =
                            Time.realtimeSinceStartup +
                            (float)seconds + 15;

                        while (!ended &&
                               !videoFailed &&
                               Time.realtimeSinceStartup < deadline)
                        {
                            yield return null;
                        }

                        video.loopPointReached -= end;
                        video.Stop();
                        screen.gameObject.SetActive(false);
                    }
                    else
                    {
                        Debug.LogWarning(
                            "Arena Entrance: video could not prepare; " +
                            "continuing to the arena.",
                            this
                        );
                    }
                }

                arrivalPosition = new Vector3(
                    destination.position.x,
                    destination.position.y,
                    player.transform.position.z
                );

                arrived = true;
                PlacePlayer(arrivalPosition);

                // Actualizar el checkpoint al entrar en la sala.
                PlayerRespawn respawn =
                    player.GetComponent<PlayerRespawn>();

                if (respawn != null)
                {
                    respawn.SetCheckpoint((Vector2)arrivalPosition);
                }
                else
                {
                    Debug.LogWarning(
                        "Arena Entrance: PlayerRespawn is missing; " +
                        "checkpoint was not updated.",
                        this
                    );
                }

                if (logTransition)
                {
                    Debug.Log(
                        "[Arena Entrance] MOVED: Transform=" +
                        player.transform.position.ToString("F2") +
                        " Rigidbody=" + player.position.ToString("F2") +
                        " Expected=" + arrivalPosition.ToString("F2"),
                        this
                    );
                }

                arena.BeginFight();

                yield return null;
                yield return Fade(1, 0);
            }
            finally
            {
                Finish();
            }

            if (logTransition && isActiveAndEnabled)
                StartCoroutine(CheckArrival());
        }

        private void PlacePlayer(Vector3 position)
        {
            player.transform.position = position;
            player.position = position;

            Physics2D.SyncTransforms();

            player.position = position;
            player.linearVelocity = Vector2.zero;
            player.angularVelocity = 0;
        }

        private IEnumerator CheckArrival()
        {
            yield return null;
            yield return null;

            if (player == null || !arrived)
                yield break;

            float displacement = Vector2.Distance(
                player.position,
                arrivalPosition
            );

            string message =
                "[Arena Entrance] AFTER RESTORE: Player=" +
                player.transform.position.ToString("F2") +
                " Rigidbody=" + player.position.ToString("F2") +
                " Expected=" + arrivalPosition.ToString("F2") +
                " Simulated=" + player.simulated;

            if (displacement > 3)
            {
                Debug.LogWarning(
                    message +
                    ". Player moved more than 3 units after arrival; " +
                    "inspect collisions, camera bounds, respawn " +
                    "and other movement scripts.",
                    this
                );
            }
            else
            {
                Debug.Log(message, this);
            }
        }

        private void OnVideoError(
            VideoPlayer source,
            string message)
        {
            videoFailed = true;
            Debug.LogWarning("Arena video: " + message, this);
        }

        private IEnumerator Fade(float from, float to)
        {
            if (fadeSeconds <= 0)
            {
                black.alpha = to;
                yield break;
            }

            float time = 0;

            while (time < fadeSeconds)
            {
                time += Time.unscaledDeltaTime;

                black.alpha = Mathf.Lerp(
                    from,
                    to,
                    time / fadeSeconds
                );

                yield return null;
            }

            black.alpha = to;
        }

        private void CreateOverlay()
        {
            videoFailed = false;

            GameObject root = new GameObject(
                "ArenaCinematicOverlay",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler)
            );

            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;

            GameObject bg = new GameObject(
                "Black",
                typeof(RectTransform),
                typeof(Image),
                typeof(CanvasGroup)
            );

            bg.transform.SetParent(root.transform, false);
            Stretch(bg.GetComponent<RectTransform>());

            bg.GetComponent<Image>().color = Color.black;

            black = bg.GetComponent<CanvasGroup>();
            black.alpha = 0;

            GameObject picture = new GameObject(
                "Video",
                typeof(RectTransform),
                typeof(RawImage),
                typeof(AspectRatioFitter)
            );

            picture.transform.SetParent(bg.transform, false);
            Stretch(picture.GetComponent<RectTransform>());

            screen = picture.GetComponent<RawImage>();
            screen.color = Color.white;

            AspectRatioFitter fitter =
                picture.GetComponent<AspectRatioFitter>();

            fitter.aspectMode =
                AspectRatioFitter.AspectMode.FitInParent;

            fitter.aspectRatio =
                introVideo != null && introVideo.height > 0
                    ? (float)introVideo.width / introVideo.height
                    : 16f / 9f;

            picture.SetActive(false);
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private void Lock()
        {
            savedInterpolation = player.interpolation;
            player.interpolation = RigidbodyInterpolation2D.None;

            wasSimulated = player.simulated;
            player.linearVelocity = Vector2.zero;
            player.simulated = false;

            if (controlsToDisable != null &&
                controlsToDisable.Length > 0)
            {
                locked = controlsToDisable;
            }
            else
            {
                var list =
                    new System.Collections.Generic.List<MonoBehaviour>();

                foreach (MonoBehaviour behaviour in
                         player.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (behaviour == null)
                        continue;

                    string name = behaviour.GetType().Name;

                    if (name.StartsWith("Player") &&
                        name != "PlayerRespawn" &&
                        name != "PlayerUpgrades" &&
                        name != "PlayerSoulPoints")
                    {
                        list.Add(behaviour);
                    }
                }

                locked = list.ToArray();
            }

            states = new bool[locked.Length];

            for (int i = 0; i < locked.Length; i++)
            {
                if (locked[i] == null)
                    continue;

                states[i] = locked[i].enabled;
                locked[i].enabled = false;
            }
        }

        private void Finish()
        {
            if (!running)
                return;

            if (player != null)
            {
                if (arrived)
                    PlacePlayer(arrivalPosition);

                player.simulated = wasSimulated;
                player.linearVelocity = Vector2.zero;
                player.interpolation = savedInterpolation;

                if (wasSimulated)
                    player.WakeUp();
            }

            if (locked != null)
            {
                for (int i = 0; i < locked.Length; i++)
                {
                    if (locked[i] == null)
                        continue;

                    try
                    {
                        locked[i].enabled = states[i];
                    }
                    catch (System.Exception exception)
                    {
                        Debug.LogException(exception, locked[i]);
                    }
                }
            }

            if (video != null)
            {
                video.Stop();
                video.errorReceived -= OnVideoError;
                Destroy(video);
            }

            if (texture != null)
            {
                texture.Release();
                Destroy(texture);
            }

            if (canvas != null)
                Destroy(canvas.gameObject);

            running = false;
            busy = false;
        }

        private void OnDisable()
        {
            if (!running)
                return;

            StopAllCoroutines();
            Finish();
        }

        private static bool PressedE()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null &&
                   Keyboard.current.eKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.E);
#else
            return false;
#endif
        }

        private void OnGUI()
        {
            if (!near || busy)
                return;

            GUI.Box(
                new Rect(
                    Screen.width / 2f - 145,
                    Screen.height - 110,
                    290,
                    45
                ),
                "[ E ] ENTRAR A LA SALA DEL JEFE"
            );
        }
    }
}