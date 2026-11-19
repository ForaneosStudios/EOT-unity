using System.Collections;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(BoxCollider2D))]
public class DoorPassage : MonoBehaviour
{
    [Header("Player and Destination")]
    [SerializeField] private Rigidbody2D player;
    [SerializeField] private Transform destination;
    [SerializeField] private Collider2D doorBlockingCollider;

    [Tooltip("Disable for entrances that do not require breaking a door.")]
    [SerializeField] private bool requiresBrokenDoor = true;

    [Header("Cameras")]
    [SerializeField] private CinemachineCamera fixedCamera;
    [SerializeField] private CinemachineCamera playerCamera;
    [SerializeField] private bool useFixedCameraAfterTravel;

    [Header("UI - Press E Above Door")]
    [SerializeField] private CanvasGroup interactionHint;
    [SerializeField] private RectTransform hintRect;
    [SerializeField] private Transform hintAnchor;
    [SerializeField] private Camera worldCamera;

    [Header("UI - Black Screen")]
    [SerializeField] private CanvasGroup fadeOverlay;
    [SerializeField, Min(0f)] private float fadeOutDuration = 0.65f;
    [SerializeField, Min(0f)] private float blackHoldDuration = 0.20f;
    [SerializeField, Min(0f)] private float fadeInDuration = 0.85f;

    [Header("Temporarily Disable Player Controls")]
    [SerializeField] private MonoBehaviour[] controlsToDisable;

    private bool playerIsNear;
    private static bool isTransitioning;

    private bool CanEnterDoor =>
        !requiresBrokenDoor ||
        (doorBlockingCollider != null &&
         !doorBlockingCollider.enabled);

    private void Awake()
    {
        BoxCollider2D zone = GetComponent<BoxCollider2D>();

        if (!zone.isTrigger)
        {
            Debug.LogWarning(
                "DoorPassage: activa Is Trigger en el Box Collider 2D.",
                this
            );
        }

        if (interactionHint != null)
        {
            interactionHint.alpha = 0f;
            interactionHint.interactable = false;
            interactionHint.blocksRaycasts = false;
        }

        if (fadeOverlay != null)
        {
            fadeOverlay.alpha = 0f;
            fadeOverlay.interactable = false;
            fadeOverlay.blocksRaycasts = false;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (player != null && other.attachedRigidbody == player)
        {
            playerIsNear = true;
        }
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (player != null && other.attachedRigidbody == player)
        {
            playerIsNear = false;
            HideHint();
        }
    }

    private void Update()
    {
        bool canUse = playerIsNear &&
                      CanEnterDoor &&
                      !isTransitioning &&
                      Time.timeScale > 0f;

        if (interactionHint != null)
        {
            interactionHint.alpha = canUse ? 1f : 0f;
        }

        if (canUse &&
            Keyboard.current != null &&
            Keyboard.current.eKey.wasPressedThisFrame)
        {
            if (player == null ||
                destination == null ||
                fixedCamera == null ||
                playerCamera == null ||
                fadeOverlay == null)
            {
                Debug.LogError(
                    "DoorPassage: faltan referencias en Inspector.",
                    this
                );

                return;
            }

            StartCoroutine(Travel());
        }
    }

    private void LateUpdate()
    {
        if (!playerIsNear ||
            !CanEnterDoor ||
            isTransitioning ||
            interactionHint == null ||
            hintRect == null ||
            hintAnchor == null ||
            worldCamera == null)
        {
            return;
        }

        RectTransform parentRect =
            hintRect.parent as RectTransform;

        if (parentRect == null)
        {
            return;
        }

        Vector3 screenPoint =
            worldCamera.WorldToScreenPoint(hintAnchor.position);

        if (screenPoint.z <= 0f)
        {
            return;
        }

        Canvas canvas =
            hintRect.GetComponentInParent<Canvas>();

        Camera uiCamera =
            (canvas != null &&
             canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            ? canvas.worldCamera
            : null;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
            parentRect,
            screenPoint,
            uiCamera,
            out Vector2 localPoint))
        {
            hintRect.anchoredPosition = localPoint;
        }
    }

    private IEnumerator Travel()
    {
        isTransitioning = true;
        playerIsNear = false;

        HideHint();

        bool[] previousStates = controlsToDisable != null
            ? new bool[controlsToDisable.Length]
            : new bool[0];

        if (controlsToDisable != null)
        {
            for (int i = 0; i < controlsToDisable.Length; i++)
            {
                MonoBehaviour component = controlsToDisable[i];

                if (component == null)
                {
                    continue;
                }

                previousStates[i] = component.enabled;
                component.enabled = false;
            }
        }

        player.linearVelocity = Vector2.zero;
        fadeOverlay.blocksRaycasts = true;

        yield return Fade(0f, 1f, fadeOutDuration);

        Vector3 oldPosition = player.transform.position;

        player.position = destination.position;
        player.linearVelocity = Vector2.zero;

        Vector3 displacement =
            destination.position - oldPosition;

        playerCamera.OnTargetObjectWarped(
            player.transform,
            displacement
        );

        fixedCamera.OnTargetObjectWarped(
            player.transform,
            displacement
        );

        fixedCamera.Priority =
            useFixedCameraAfterTravel ? 30 : 0;

        playerCamera.Priority =
            useFixedCameraAfterTravel ? 0 : 30;

        yield return new WaitForFixedUpdate();
        yield return null;

        if (blackHoldDuration > 0f)
        {
            yield return new WaitForSecondsRealtime(
                blackHoldDuration
            );
        }

        yield return Fade(1f, 0f, fadeInDuration);

        fadeOverlay.blocksRaycasts = false;

        if (controlsToDisable != null)
        {
            for (int i = 0; i < controlsToDisable.Length; i++)
            {
                if (controlsToDisable[i] != null)
                {
                    controlsToDisable[i].enabled =
                        previousStates[i];
                }
            }
        }

        isTransitioning = false;
    }

    private IEnumerator Fade(
        float from,
        float to,
        float duration)
    {
        if (duration <= 0f)
        {
            fadeOverlay.alpha = to;
            yield break;
        }

        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;

            float t = Mathf.Clamp01(elapsed / duration);
            t = t * t * (3f - 2f * t);

            fadeOverlay.alpha = Mathf.Lerp(from, to, t);

            yield return null;
        }

        fadeOverlay.alpha = to;
    }

    private void HideHint()
    {
        if (interactionHint != null)
        {
            interactionHint.alpha = 0f;
        }
    }
}