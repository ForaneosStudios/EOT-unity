using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DisallowMultipleComponent]
public sealed class IntroSkipPrompt : MonoBehaviour
{
    [SerializeField] private UnityEngine.UI.Button skipButton;
    [SerializeField, Min(.1f)] private float visibleSeconds = 3f;
    [SerializeField] private UnityEvent onSkipRequested = new UnityEvent();

    private UnityEngine.UI.Button activeButton;
    private RectTransform buttonRect;
    private Transform originalParent;
    private int originalSiblingIndex;
    private Vector2 originalAnchorMin, originalAnchorMax, originalPivot;
    private Vector2 originalSize, originalPosition;
    private Action skip;
    private bool generatedButton;
    private bool promptVisible;
    private float hideAt;
    private bool previousCursorVisible;
    private CursorLockMode previousCursorLock;

    private void Awake()
    {
        if (skipButton != null)
            skipButton.gameObject.SetActive(false);
    }

    private void OnDisable()
    {
        EndIntro();
    }

    public void BeginIntro(Transform cinematicOverlay)
    {
        BeginIntro(cinematicOverlay, () => onSkipRequested.Invoke(), null);
    }

    public void BeginIntro(Transform cinematicOverlay, Action onSkip, TMP_FontAsset font)
    {
        EndIntro();
        if (cinematicOverlay == null)
            return;

        skip = onSkip;
        generatedButton = skipButton == null;
        activeButton = generatedButton ? CreateButton(cinematicOverlay, font) : skipButton;
        buttonRect = (RectTransform)activeButton.transform;
        if (!generatedButton)
        {
            originalParent = buttonRect.parent;
            originalSiblingIndex = buttonRect.GetSiblingIndex();
            originalAnchorMin = buttonRect.anchorMin;
            originalAnchorMax = buttonRect.anchorMax;
            originalPivot = buttonRect.pivot;
            originalSize = buttonRect.sizeDelta;
            originalPosition = buttonRect.anchoredPosition;
        }

        activeButton.gameObject.SetActive(false);
        buttonRect.SetParent(cinematicOverlay, false);
        buttonRect.SetAsLastSibling();
        buttonRect.anchorMin = buttonRect.anchorMax = buttonRect.pivot = new Vector2(1f, 0f);
        buttonRect.sizeDelta = new Vector2(210f, 48f);
        buttonRect.anchoredPosition = new Vector2(-24f, 20f);
        activeButton.onClick.AddListener(RequestSkip);
    }

    public void EndIntro()
    {
        HidePrompt();
        if (activeButton != null)
        {
            activeButton.onClick.RemoveListener(RequestSkip);
            if (generatedButton)
                Destroy(activeButton.gameObject);
            else
            {
                buttonRect.SetParent(originalParent, false);
                buttonRect.SetSiblingIndex(originalSiblingIndex);
                buttonRect.anchorMin = originalAnchorMin;
                buttonRect.anchorMax = originalAnchorMax;
                buttonRect.pivot = originalPivot;
                buttonRect.sizeDelta = originalSize;
                buttonRect.anchoredPosition = originalPosition;
            }
        }

        activeButton = null;
        buttonRect = null;
        originalParent = null;
        skip = null;
    }

    private void LateUpdate()
    {
        if (activeButton == null)
            return;

        // Reveal after the EventSystem has processed the first click.
        if (WasLeftClickReleased())
        {
            if (!promptVisible)
            {
                previousCursorVisible = Cursor.visible;
                previousCursorLock = Cursor.lockState;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                promptVisible = true;
                activeButton.gameObject.SetActive(true);
            }

            hideAt = Time.unscaledTime + visibleSeconds;
        }
        else if (promptVisible && Time.unscaledTime >= hideAt)
        {
            HidePrompt();
        }
    }

    private void HidePrompt()
    {
        if (!promptVisible)
            return;

        promptVisible = false;
        if (activeButton != null)
            activeButton.gameObject.SetActive(false);
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
    }

    private void RequestSkip()
    {
        if (!promptVisible)
            return;

        Action callback = skip;
        EndIntro();
        callback?.Invoke();
    }

    private static bool WasLeftClickReleased()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null && Mouse.current.leftButton.wasReleasedThisFrame)
            return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetMouseButtonUp(0);
#else
        return false;
#endif
    }

    private static UnityEngine.UI.Button CreateButton(Transform parent, TMP_FontAsset font)
    {
        var root = new GameObject("SkipIntroButton", typeof(RectTransform),
            typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
        root.SetActive(false);
        root.transform.SetParent(parent, false);

        var image = root.GetComponent<UnityEngine.UI.Image>();
        image.color = new Color32(38, 22, 21, 240);
        var button = root.GetComponent<UnityEngine.UI.Button>();
        button.targetGraphic = image;

        var labelObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        var rect = (RectTransform)labelObject.transform;
        rect.SetParent(root.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;

        var label = labelObject.GetComponent<TextMeshProUGUI>();
        if (font != null)
            label.font = font;
        label.text = "Omitir intro";
        label.fontSize = 22f;
        label.color = new Color32(244, 221, 198, 255);
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        return button;
    }
}
