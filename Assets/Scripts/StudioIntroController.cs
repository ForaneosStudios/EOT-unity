
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

[RequireComponent(typeof(VideoPlayer))]
public class StudioIntroController : MonoBehaviour
{
    [Header("Escena siguiente")]
    [SerializeField] private string menuSceneName = "Menu";

    [Header("Transiciones")]
    [SerializeField] private float fadeInDuration = 0.6f;
    [SerializeField] private float fadeOutDuration = 0.7f;

    private VideoPlayer videoPlayer;
    private float fadeInElapsed;
    private bool changingScene;

    private void Awake()
    {
        videoPlayer = GetComponent<VideoPlayer>();

        videoPlayer.playOnAwake = false;
        videoPlayer.isLooping = false;

        // Iniciar completamente negro.
        videoPlayer.targetCameraAlpha = 0f;
    }

    private void OnEnable()
    {
        videoPlayer.prepareCompleted += OnVideoPrepared;
        videoPlayer.loopPointReached += OnVideoFinished;
        videoPlayer.errorReceived += OnVideoError;
    }

    private void Start()
    {
        fadeInElapsed = 0f;
        changingScene = false;

        if (videoPlayer.source == VideoSource.VideoClip &&
            videoPlayer.clip == null)
        {
            Debug.LogError(
                "No hay video asignado en Video Player.",
                this
            );
            return;
        }

        // Preparar antes de reproducir.
        videoPlayer.Prepare();
    }

    private void Update()
    {
        if (changingScene || !videoPlayer.isPlaying)
            return;

        // FADE IN: aparece desde negro.
        fadeInElapsed += Time.unscaledDeltaTime;

        float fadeInProgress = Mathf.Clamp01(
            fadeInElapsed / Mathf.Max(0.01f, fadeInDuration)
        );

        float fadeInAlpha = Mathf.SmoothStep(
            0f, 1f, fadeInProgress
        );

        // FADE OUT: desaparece hacia negro.
        float fadeOutAlpha = 1f;

        double duration = videoPlayer.length;
        double current = videoPlayer.time;

        if (duration > 0 && current >= 0)
        {
            double remaining = duration - current;

            float fadeOutProgress = Mathf.Clamp01(
                (float)(remaining /
                Mathf.Max(0.01f, fadeOutDuration))
            );

            fadeOutAlpha = Mathf.SmoothStep(
                0f, 1f, fadeOutProgress
            );
        }

        // Combinar entrada y salida.
        videoPlayer.targetCameraAlpha =
            Mathf.Min(fadeInAlpha, fadeOutAlpha);
    }

    private void OnVideoPrepared(VideoPlayer player)
    {
        fadeInElapsed = 0f;
        player.targetCameraAlpha = 0f;
        player.Play();
    }

    private void OnVideoFinished(VideoPlayer player)
    {
        player.targetCameraAlpha = 0f;
        GoToMenu();
    }

    private void OnVideoError(
        VideoPlayer player,
        string message)
    {
        Debug.LogError(
            "Error en video: " + message,
            this
        );

        GoToMenu();
    }

    private void GoToMenu()
    {
        if (changingScene)
            return;

        if (!Application.CanStreamedLevelBeLoaded(
            menuSceneName))
        {
            Debug.LogError(
                "No se encuentra la escena: " +
                menuSceneName,
                this
            );
            return;
        }

        changingScene = true;
        videoPlayer.targetCameraAlpha = 0f;

        SceneManager.LoadScene(menuSceneName);
    }

    private void OnDisable()
    {
        if (videoPlayer == null)
            return;

        videoPlayer.prepareCompleted -= OnVideoPrepared;
        videoPlayer.loopPointReached -= OnVideoFinished;
        videoPlayer.errorReceived -= OnVideoError;
    }
}
