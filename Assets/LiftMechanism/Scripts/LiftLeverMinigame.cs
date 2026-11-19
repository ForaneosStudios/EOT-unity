using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public sealed class LiftLeverMinigame : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private MechanismLift2D lift;
    [SerializeField] private LiftControlLock2D controlLock;
    [SerializeField] private Rigidbody2D player;
    [SerializeField] private Collider2D playerCollider;
    [SerializeField] private Transform leverPoint;
    [SerializeField] private Transform bottomCallPoint;
    [SerializeField] private Transform topCallPoint;
    [SerializeField] private SpriteRenderer leverRenderer;
    [SerializeField] private Sprite offSprite;
    [SerializeField] private Sprite onSprite;

    [Header("Minigame")]
    [SerializeField, Min(0.1f)] private float interactionRadius = 2f;
    [SerializeField, Min(1f)] private float requiredCharge = 100f;
    [SerializeField, Min(0.1f)] private float chargePerClick = 8f;
    [SerializeField, Min(0f)] private float decayPerSecond = 10f;
    [SerializeField] private LayerMask groundLayers = ~0;
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private int canvasSortingOrder = 100;

    private readonly RaycastHit2D[] groundHits = new RaycastHit2D[8];
    private Canvas ui;
    private GameObject panel;
    private TMP_Text hint;
    private TMP_Text counter;
    private RectTransform fill;
    private bool playing;
    private float charge;
    private float successUntil;
    private CursorLockMode previousCursorLock;
    private bool previousCursorVisible;

    private void Awake()
    {
        if (lift == null || controlLock == null || player == null ||
            playerCollider == null || leverPoint == null)
        {
            Debug.LogError("LiftLeverMinigame: complete all references in Inspector.", this);
            enabled = false;
            return;
        }
        if (font == null) font = TMP_Settings.defaultFontAsset;
        if (font == null)
        {
            Debug.LogError("LiftLeverMinigame: assign a TMP Font Asset or import TMP Essential Resources.", this);
            enabled = false;
            return;
        }
        BuildUI();
    }

    private void Update()
    {
        if (ui == null) return;
        if (player == null || lift == null || controlLock == null)
        {
            CancelMinigame();
            hint.text = string.Empty;
            return;
        }
        if (Time.timeScale <= 0f)
        {
            CancelMinigame();
            hint.text = string.Empty;
            return;
        }
        if (leverRenderer != null)
        {
            Sprite wanted = lift.IsUnlocked ? onSprite : offSprite;
            if (wanted != null) leverRenderer.sprite = wanted;
        }
        if (playing)
        {
            if (!controlLock.IsHeld || !Near(leverPoint) || !player.simulated ||
                player.bodyType != RigidbodyType2D.Kinematic)
            {
                CancelMinigame();
                return;
            }
            if (CancelPressed())
            {
                CancelMinigame();
                return;
            }
            charge = Mathf.Max(0f, charge - decayPerSecond * Time.deltaTime);
            if (ClickPressed()) charge = Mathf.Min(requiredCharge, charge + chargePerClick);
            UpdateChargeUI();
            if (charge >= requiredCharge)
            {
                lift.Unlock();
                CancelMinigame();
                successUntil = Time.time + 3f;
            }
            return;
        }
        if (lift.IsMoving)
        {
            hint.text = "Mecanismo en movimiento...";
            return;
        }
        if (controlLock.IsHeld)
        {
            hint.text = string.Empty;
            return;
        }
        if (!lift.IsUnlocked)
        {
            hint.text = Near(leverPoint) ? "[ E ] Usar palanca" : string.Empty;
            if (Near(leverPoint) && UsePressed()) BeginMinigame();
            return;
        }
        if (lift.IsPlayerOnDeck())
        {
            hint.text = lift.AtTop ? "[ E ] Bajar" : "[ E ] Subir";
            if (UsePressed()) lift.TryRide();
            return;
        }
        if (Near(topCallPoint) && !lift.AtTop)
        {
            hint.text = "[ E ] Llamar ascensor arriba";
            if (UsePressed()) lift.TryCall(true);
            return;
        }
        if (Near(bottomCallPoint) && lift.AtTop)
        {
            hint.text = "[ E ] Llamar ascensor abajo";
            if (UsePressed()) lift.TryCall(false);
            return;
        }
        hint.text = Time.time < successUntil
            ? "Mecanismo activado. Sube a la plataforma y pulsa E."
            : Near(leverPoint) ? "Mecanismo activado. Usa la plataforma." : string.Empty;
    }

    private bool Near(Transform point)
    {
        return point != null && player != null &&
            ((Vector2)point.position - player.position).sqrMagnitude <= interactionRadius * interactionRadius;
    }

    private bool HasGroundBelow()
    {
        if (playerCollider == null || !playerCollider.enabled ||
            Mathf.Abs(player.linearVelocity.y) > 0.6f) return false;
        ContactFilter2D filter = new ContactFilter2D();
        filter.SetLayerMask(groundLayers);
        filter.useTriggers = false;
        int count = playerCollider.Cast(Vector2.down, filter, groundHits, 0.15f);
        for (int i = 0; i < count; i++)
            if (groundHits[i].collider != null && groundHits[i].normal.y > 0.5f)
                return true;
        return false;
    }

    private void BeginMinigame()
    {
        if (!HasGroundBelow())
        {
            hint.text = "Ponte de pie junto a la palanca.";
            return;
        }
        if (!controlLock.TryAcquire(this)) return;
        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        playing = true;
        charge = 0f;
        hint.text = string.Empty;
        panel.SetActive(true);
        UpdateChargeUI();
    }

    private void UpdateChargeUI()
    {
        float fraction = Mathf.Clamp01(charge / requiredCharge);
        fill.anchorMax = new Vector2(fraction, 1f);
        counter.text = $"CARGA: {Mathf.FloorToInt(fraction * 100f)}%";
    }

    private void CancelMinigame()
    {
        if (panel != null) panel.SetActive(false);
        if (!playing) return;
        playing = false;
        if (controlLock != null) controlLock.Release(this);
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
    }

    private void BuildUI()
    {
        GameObject root = new GameObject("LiftMechanism_RuntimeUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        ui = root.GetComponent<Canvas>();
        ui.renderMode = RenderMode.ScreenSpaceOverlay;
        ui.sortingOrder = canvasSortingOrder;
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        hint = AddText("Hint", root.transform, new Vector2(0, -440), new Vector2(1500, 90), 29);
        GameObject backdrop = new GameObject("MinigamePanel", typeof(RectTransform), typeof(Image));
        backdrop.transform.SetParent(root.transform, false);
        panel = backdrop;
        RectTransform rect = backdrop.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(760, 340);
        Image image = backdrop.GetComponent<Image>();
        image.color = new Color(0.055f, 0.045f, 0.035f, 0.97f);
        image.raycastTarget = false;
        AddText("Title", panel.transform, new Vector2(0, 115), new Vector2(700, 60), 36).text = "ACTIVAR MECANISMO";
        AddText("Instruction", panel.transform, new Vector2(0, 55), new Vector2(700, 70), 27).text = "Pulsa CLIC IZQUIERDO repetidamente";
        GameObject bar = new GameObject("ChargeTrack", typeof(RectTransform), typeof(Image));
        bar.transform.SetParent(panel.transform, false);
        RectTransform track = bar.GetComponent<RectTransform>();
        track.anchorMin = track.anchorMax = new Vector2(0.5f, 0.5f);
        track.anchoredPosition = new Vector2(0, -10);
        track.sizeDelta = new Vector2(620, 32);
        bar.GetComponent<Image>().color = new Color(0.18f, 0.16f, 0.13f);
        bar.GetComponent<Image>().raycastTarget = false;
        GameObject progress = new GameObject("ChargeFill", typeof(RectTransform), typeof(Image));
        progress.transform.SetParent(bar.transform, false);
        fill = progress.GetComponent<RectTransform>();
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = new Vector2(0f, 1f);
        fill.offsetMin = fill.offsetMax = Vector2.zero;
        progress.GetComponent<Image>().color = new Color(0.75f, 0.43f, 0.12f);
        progress.GetComponent<Image>().raycastTarget = false;
        counter = AddText("ChargeText", panel.transform, new Vector2(0, -65), new Vector2(700, 50), 26);
        AddText("Cancel", panel.transform, new Vector2(0, -125), new Vector2(700, 55), 22).text = "Si paras, la carga baja.  [ ESC ] Cancelar";
        panel.SetActive(false);
    }

    private TMP_Text AddText(string label, Transform parent, Vector2 position, Vector2 size, float fontSize)
    {
        GameObject go = new GameObject(label, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        TMP_Text text = go.GetComponent<TMP_Text>();
        text.font = font;
        text.fontSize = fontSize;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color(0.94f, 0.85f, 0.67f);
        text.raycastTarget = false;
        text.text = string.Empty;
        return text;
    }

    private static bool UsePressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null) return Keyboard.current.eKey.wasPressedThisFrame;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.E);
#else
        return false;
#endif
    }

    private static bool CancelPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null) return Keyboard.current.escapeKey.wasPressedThisFrame;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.Escape);
#else
        return false;
#endif
    }

    private static bool ClickPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null) return Mouse.current.leftButton.wasPressedThisFrame;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetMouseButtonDown(0);
#else
        return false;
#endif
    }

    private void OnDisable()
    {
        CancelMinigame();
        if (hint != null) hint.text = string.Empty;
    }

    private void OnDestroy() { if (ui != null) Destroy(ui.gameObject); }
}
