using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DisallowMultipleComponent]
[DefaultExecutionOrder(-100)]
public class UpgradeMenuController : MonoBehaviour
{
    [Header("Scene References")]
    [SerializeField] private GameObject player;
    [SerializeField] private PauseMenuController pauseController;

    [Header("Upgrade Sound")]
    [SerializeField] private AudioSource upgradeAudio;
    [SerializeField] private AudioClip upgradeSound;

    [Header("Artwork")]
    [SerializeField] private TMP_FontAsset menuFont;
    [SerializeField] private Sprite buttonSprite;
    [SerializeField] private Sprite selectedButtonSprite;
    [SerializeField] private Sprite detailFrameSprite;
    [SerializeField] private Sprite characterPortrait;
    [SerializeField] private Sprite menuBackgroundSprite;
    [SerializeField, Range(0f, 0.85f)] private float backgroundDim = 0.45f;
    [SerializeField] private Texture2D upgradeIcons;

    private Sprite[] categorySprites;
    private Image selectedIcon;
    private readonly List<Sprite> ownedIcons = new List<Sprite>();

    [Header("Row Layout")]
    [SerializeField] private float levelsOffsetX = 110f;
    [SerializeField] private float iconOffsetX = -140f;
    [SerializeField, Range(9f, 18f)] private float levelDotSpacing = 13f;

    private PlayerUpgrades playerUpgrades;
    private int souls;
    private int selectedUpgrade;
    private Button buyButton;
    private TMP_Text[] rowLevels;
    private Image[,] levelPips;
    private GameObject[,] pipCenters;

    private readonly string[] names =
        { "ATAQUE", "MOVIMIENTO", "DASH", "VIDA MÁXIMA", "RECUPERACIÓN" };
    private readonly string[] descriptions = {
        "Aumenta el daño de tus golpes.",
        "Aumenta tu velocidad de movimiento.",
        "Reduce el tiempo de recarga del dash.",
        "Aumenta tu cantidad máxima de vida.",
        "Aumenta la cantidad de vida recuperada al recibir curación."
    };

    private GameObject menuRoot;
    private TMP_Text soulsText, detailTitle, detailDescription, levelText, costText;
    private Image[] rowImages;
    private readonly List<Behaviour> controls = new List<Behaviour>();
    private bool[] enabledBefore;
    private bool open;
    private float savedTime;
    private bool savedAudio, savedCursor, pauseWasEnabled, pendingPauseRestore;
    private CursorLockMode savedLock;
    private readonly Color ivory = new Color32(244, 221, 198, 255);
    private readonly Color dark = new Color32(29, 17, 19, 255);

    private void Awake()
    {
        if (player == null)
        {
            Debug.LogError("Assign Player on UpgradeMenuController.", this);
            enabled = false;
            return;
        }
        if (pauseController == null)
            pauseController = FindFirstObjectByType<PauseMenuController>();

        playerUpgrades = player.GetComponent<PlayerUpgrades>();
        if (playerUpgrades == null)
            Debug.LogWarning("UpgradeMenuController: agrega Player Upgrades al Player asignado.", this);

        foreach (MonoBehaviour component in player.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (component == null) continue;
            string type = component.GetType().Name;
            if (type == "PlayerMovement" || type == "PlayerAttack")
                controls.Add(component);
        }

        if (characterPortrait == null)
        {
            foreach (SpriteRenderer renderer in player.GetComponentsInChildren<SpriteRenderer>(true))
                if (renderer.sprite != null) { characterPortrait = renderer.sprite; break; }
        }

        BuildIcons();
        BuildMenu();
        menuRoot.SetActive(false);
    }

    private void Update()
    {
        bool toggle = false, escape = false;
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
        {
            toggle = Keyboard.current.uKey.wasPressedThisFrame || Keyboard.current.iKey.wasPressedThisFrame;
            escape = Keyboard.current.escapeKey.wasPressedThisFrame;
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        toggle = Input.GetKeyDown(KeyCode.U) || Input.GetKeyDown(KeyCode.I);
        escape = Input.GetKeyDown(KeyCode.Escape);
#endif
        if (open && (toggle || escape)) CloseMenu();
        else if (!open && toggle) OpenMenu();

        if (open && playerUpgrades != null && souls != playerUpgrades.SoulPoints)
            RefreshProgress();
    }

    public void OpenMenu()
    {
        if (open || menuRoot == null || Time.timeScale <= 0f || pendingPauseRestore) return;
        if (pauseController != null && pauseController.IsPaused) return;
        Health health = player != null ? player.GetComponent<Health>() : null;
        if (health != null && health.IsDead) return;

        savedTime = Time.timeScale;
        savedAudio = AudioListener.pause;
        savedCursor = Cursor.visible;
        savedLock = Cursor.lockState;
        pauseWasEnabled = pauseController != null && pauseController.enabled;
        if (pauseController != null) pauseController.enabled = false;
        enabledBefore = new bool[controls.Count];
        for (int i = 0; i < controls.Count; i++)
        {
            if (controls[i] == null) continue;
            enabledBefore[i] = controls[i].enabled;
            controls[i].enabled = false;
        }
        open = true;
        menuRoot.SetActive(true);
        selectedUpgrade = 0;
        RefreshProgress();
        Time.timeScale = 0f;
        AudioListener.pause = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void CloseMenu()
    {
        if (!open) return;
        RestoreState();
        // Avoid opening Esc pause on the same keypress that closes this menu.
        pendingPauseRestore = true;
        StartCoroutine(RestorePauseNextFrame());
    }

    private void RestoreState()
    {
        open = false;
        if (menuRoot != null) menuRoot.SetActive(false);
        Time.timeScale = savedTime;
        AudioListener.pause = savedAudio;
        Cursor.lockState = savedLock;
        Cursor.visible = savedCursor;
        if (enabledBefore != null)
            for (int i = 0; i < controls.Count; i++)
                if (controls[i] != null) controls[i].enabled = enabledBefore[i];
    }

    private IEnumerator RestorePauseNextFrame()
    {
        yield return null;
        if (pauseController != null) pauseController.enabled = pauseWasEnabled;
        pendingPauseRestore = false;
    }

    private void OnDisable()
    {
        if (open)
        {
            RestoreState();
            pendingPauseRestore = true;
        }
        if (pendingPauseRestore)
        {
            if (pauseController != null) pauseController.enabled = pauseWasEnabled;
            pendingPauseRestore = false;
        }
    }

    public void SetSoulCount(int value)
    {
        souls = Mathf.Max(0, value);
        if (soulsText != null) soulsText.text = "ALMAS  " + souls;
    }

    private int Level(int index)
    {
        return playerUpgrades != null ? playerUpgrades.GetLevel((PlayerUpgrades.Stat)index) : 1;
    }

    private void RefreshProgress()
    {
        SetSoulCount(playerUpgrades != null ? playerUpgrades.SoulPoints : 0);
        for (int row = 0; row < names.Length; row++)
        {
            int level = Level(row);
            rowLevels[row].text = $"NIVEL {level} / {PlayerUpgrades.MaxLevel}";
            for (int pip = 0; pip < PlayerUpgrades.MaxLevel; pip++)
            {
                bool unlocked = pip < level;
                levelPips[row, pip].color = unlocked
                    ? new Color32(220, 25, 37, 255) : new Color32(151, 133, 124, 255);
                pipCenters[row, pip].SetActive(!unlocked);
            }
        }
        SelectUpgrade(selectedUpgrade);
    }

    private void BuySelectedUpgrade()
    {
        if (!open || playerUpgrades == null) return;
        bool upgraded = playerUpgrades.TryUpgrade((PlayerUpgrades.Stat)selectedUpgrade);
        if (upgraded && upgradeAudio != null && upgradeSound != null)
        {
            upgradeAudio.ignoreListenerPause = true;
            upgradeAudio.PlayOneShot(upgradeSound);
        }

        RefreshProgress();
    }

    public void SelectUpgrade(int index)
    {
        if (rowImages == null || index < 0 || index >= names.Length) return;
        selectedUpgrade = index;
        for (int i = 0; i < rowImages.Length; i++)
        {
            Sprite stateSprite = i == index && selectedButtonSprite != null
                ? selectedButtonSprite : buttonSprite;
            rowImages[i].sprite = stateSprite;
            rowImages[i].color = stateSprite != null ? Color.white : dark;
        }
        if (selectedIcon != null)
        {
            selectedIcon.sprite = categorySprites != null ? categorySprites[index] : null;
            selectedIcon.gameObject.SetActive(selectedIcon.sprite != null);
        }
        detailTitle.text = names[index];
        detailDescription.text = descriptions[index];
        int level = Level(index);
        levelText.text = $"NIVEL ACTUAL  {level} / {PlayerUpgrades.MaxLevel}";
        int cost = playerUpgrades != null ? playerUpgrades.Cost : 1;
        costText.text = level >= PlayerUpgrades.MaxLevel ? "NIVEL MÁXIMO"
            : $"COSTO  {cost} {(cost == 1 ? "ALMA" : "ALMAS")}";
        buyButton.interactable = playerUpgrades != null && playerUpgrades.CanUpgrade((PlayerUpgrades.Stat)index);
    }

    private void BuildIcons()
    {
        categorySprites = new Sprite[5];
        if (upgradeIcons == null) return;
        // Pixel bounds of each illustration in the provided 2172 x 724 icon strip.
        // Normalize them so Unity texture downscaling keeps the same crop.
        Vector4[] bounds =
        {
            new Vector4(77, 148, 481, 573),
            new Vector4(545, 167, 851, 563),
            new Vector4(896, 216, 1279, 531),
            new Vector4(1373, 169, 1661, 566),
            new Vector4(1795, 236, 2114, 531)
        };
        for (int i = 0; i < bounds.Length; i++)
        {
            Vector4 r = bounds[i];
            Rect crop = new Rect(
                r.x / 2172f * upgradeIcons.width,
                (724f - r.w) / 724f * upgradeIcons.height,
                (r.z - r.x) / 2172f * upgradeIcons.width,
                (r.w - r.y) / 724f * upgradeIcons.height);
            categorySprites[i] = Sprite.Create(upgradeIcons, crop, new Vector2(0.5f, 0.5f), 100f);
            categorySprites[i].name = "UpgradeIcon_" + i;
            ownedIcons.Add(categorySprites[i]);
        }
    }

    private void OnDestroy()
    {
        foreach (Sprite icon in ownedIcons)
            if (icon != null) Destroy(icon);
    }

    private void BuildMenu()
    {
        menuRoot = new GameObject("UpgradeMenu", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        menuRoot.transform.SetParent(transform, false);
        Canvas canvas = menuRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30000;
        CanvasScaler scaler = menuRoot.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1366f, 768f);
        scaler.matchWidthOrHeight = 0.5f;

        Image shade = MakeImage("OpaqueBackdrop", menuRoot.transform, null, Color.black);
        RectTransform shadeRect = shade.rectTransform;
        shadeRect.anchorMin = Vector2.zero; shadeRect.anchorMax = Vector2.one;
        shadeRect.offsetMin = shadeRect.offsetMax = Vector2.zero;
        shade.raycastTarget = true;

        if (menuBackgroundSprite != null)
        {
            Image art = MakeImage("IllustratedBackground", menuRoot.transform, menuBackgroundSprite, Color.white);
            art.rectTransform.anchorMin = Vector2.zero;
            art.rectTransform.anchorMax = Vector2.one;
            art.rectTransform.offsetMin = art.rectTransform.offsetMax = Vector2.zero;
art.preserveAspect = true;
            // Dim only the illustration. All controls are created after this layer.
            Image dimmer = MakeImage("BackgroundDimmer", menuRoot.transform, null,
                new Color(0f, 0f, 0f, backgroundDim));
            dimmer.rectTransform.anchorMin = Vector2.zero;
            dimmer.rectTransform.anchorMax = Vector2.one;
            dimmer.rectTransform.offsetMin = dimmer.rectTransform.offsetMax = Vector2.zero;
        }
        else if (characterPortrait != null)
        {
            Image portrait = MakeImage("CharacterPortrait", menuRoot.transform, characterPortrait, Color.white);
            Place(portrait.rectTransform, new Vector2(-475, -10), new Vector2(310, 490));
            portrait.preserveAspect = true;
        }

        Image titleFrame = MakeImage("TitleFrame", menuRoot.transform, buttonSprite,
            buttonSprite != null ? Color.white : dark);
        Place(titleFrame.rectTransform, new Vector2(-55, 315), new Vector2(760, 130));
        Text("Title", menuRoot.transform, "MEJORAS DEL HEREDERO", new Vector2(-55, 315), new Vector2(700, 60), 33);

        Image currencyFrame = MakeImage("CurrencyFrame", menuRoot.transform, buttonSprite,
            buttonSprite != null ? Color.white : dark);
        Place(currencyFrame.rectTransform, new Vector2(470, 320), new Vector2(290, 88));
        soulsText = Text("SoulsText", menuRoot.transform, "ALMAS  " + souls,
            new Vector2(470, 320), new Vector2(240, 50), 25);

        Image nameFrame = MakeImage("NameFrame", menuRoot.transform, buttonSprite,
            buttonSprite != null ? Color.white : dark);
        Place(nameFrame.rectTransform, new Vector2(-475, -258), new Vector2(300, 80));
        Text("CharacterName", menuRoot.transform, "EL HEREDERO",
            new Vector2(-475, -258), new Vector2(260, 45), 23);

        rowImages = new Image[names.Length];
        rowLevels = new TMP_Text[names.Length];
        levelPips = new Image[names.Length, PlayerUpgrades.MaxLevel];
        pipCenters = new GameObject[names.Length, PlayerUpgrades.MaxLevel];
        for (int i = 0; i < names.Length; i++)
        {
            int capturedIndex = i;
            int level = Level(i);
            GameObject row = MakeButton("Upgrade_" + i, menuRoot.transform, "",
                new Vector2(20, 180 - i * 100), new Vector2(510, 94), 22);
            row.GetComponent<Button>().onClick.AddListener(() => SelectUpgrade(capturedIndex));
            rowImages[i] = row.transform.Find("Visual").GetComponent<Image>();

            Image icon = MakeImage("Icon", row.transform, categorySprites[i], Color.white);
            Place(icon.rectTransform, new Vector2(iconOffsetX, 0), new Vector2(36, 48));
            icon.preserveAspect = true;
            icon.gameObject.SetActive(categorySprites[i] != null);

            TMP_Text categoryLabel = Text("Name", row.transform, names[i],
                new Vector2(-31, 0), new Vector2(150, 46), 20);
            categoryLabel.enableAutoSizing = true;
            categoryLabel.fontSizeMin = 14f;
            categoryLabel.fontSizeMax = 20f;
            categoryLabel.margin = new Vector4(2f, 0f, 2f, 0f);
            rowLevels[i] = Text("Level", row.transform, $"NIVEL {level} / {PlayerUpgrades.MaxLevel}",
                new Vector2(levelsOffsetX, 17), new Vector2(150, 25), 14);

            for (int j = 0; j < PlayerUpgrades.MaxLevel; j++)
            {
                bool unlocked = j < level;
                Image pip = MakeImage("Level_" + (j + 1), row.transform, null,
                    unlocked ? new Color32(220, 25, 37, 255) : new Color32(151, 133, 124, 255));
                Place(pip.rectTransform, new Vector2(levelsOffsetX + (j - 4.5f) * levelDotSpacing, -10), new Vector2(8, 8));
                pip.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
                Image hollow = MakeImage("Center", pip.transform, null, new Color32(18, 13, 14, 255));
                Place(hollow.rectTransform, Vector2.zero, new Vector2(6, 6));
                levelPips[i, j] = pip;
                pipCenters[i, j] = hollow.gameObject;
                hollow.gameObject.SetActive(!unlocked);
            }
        }

        Image details = MakeImage("UpgradeDetails", menuRoot.transform, detailFrameSprite,
            detailFrameSprite != null ? Color.white : dark);
        Place(details.rectTransform, new Vector2(465, -20), new Vector2(370, 590));
        detailTitle = Text("SelectedTitle", details.transform, "", new Vector2(0, 195), new Vector2(270, 55), 29);
        Divider(details.transform, 154);

        selectedIcon = MakeImage("SelectedIcon", details.transform, null, Color.white);
        Place(selectedIcon.rectTransform, new Vector2(0, 91), new Vector2(90, 90));
        selectedIcon.preserveAspect = true;

        detailDescription = Text("Description", details.transform, "", new Vector2(0, -8), new Vector2(250, 88), 20);
        Divider(details.transform, -61);
        levelText = Text("CurrentLevel", details.transform, "", new Vector2(0, -95), new Vector2(255, 45), 17);
        Divider(details.transform, -132);
        costText = Text("Cost", details.transform, "", new Vector2(0, -162), new Vector2(260, 40), 22);
        GameObject buy = MakeButton("ImproveButton", details.transform, "MEJORAR",
            new Vector2(0, -214), new Vector2(280, 65), 24);
        if (selectedButtonSprite != null)
            buy.transform.Find("Visual").GetComponent<Image>().sprite = selectedButtonSprite;
        buyButton = buy.GetComponent<Button>();
        buyButton.onClick.AddListener(BuySelectedUpgrade);

        GameObject back = MakeButton("BackButton", menuRoot.transform, "VOLVER",
            new Vector2(-475, -335), new Vector2(270, 60), 23);
        back.GetComponent<Button>().onClick.AddListener(CloseMenu);
        Text("Hint", menuRoot.transform, "U / ESC · VOLVER",
            new Vector2(100, -335), new Vector2(600, 40), 17);
        SelectUpgrade(0);
    }

    private void Divider(Transform parent, float y)
    {
        Image line = MakeImage("Divider", parent, null, new Color32(94, 73, 60, 150));
        Place(line.rectTransform, new Vector2(0, y), new Vector2(240, 1));
        Image accent = MakeImage("Accent", parent, null, new Color32(135, 23, 30, 255));
        Place(accent.rectTransform, new Vector2(0, y), new Vector2(5, 5));
        accent.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
    }

    private GameObject MakeButton(string name, Transform parent, string label, Vector2 position, Vector2 size, int fontSize)
    {
        // Keep a compact click target; artwork is taller to compensate for PNG padding.
        Image hit = MakeImage(name, parent, null, Color.clear);
        Place(hit.rectTransform, position, size);
        hit.raycastTarget = true;
        Image visual = MakeImage("Visual", hit.transform, buttonSprite,
            buttonSprite != null ? Color.white : dark);
        Place(visual.rectTransform, Vector2.zero, new Vector2(size.x, size.y * 1.6f));

        Button button = hit.gameObject.AddComponent<Button>();
        button.targetGraphic = visual;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 0.8f, 0.8f);
        colors.pressedColor = new Color(0.7f, 0.5f, 0.5f);
        colors.disabledColor = new Color(0.6f, 0.6f, 0.6f);
        button.colors = colors;
        if (!string.IsNullOrEmpty(label))
            Text("Text", hit.transform, label, Vector2.zero, size - new Vector2(30, 10), fontSize);
        return hit.gameObject;
    }

    private Image MakeImage(string name, Transform parent, Sprite sprite, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private TMP_Text Text(string name, Transform parent, string value, Vector2 position, Vector2 size, int fontSize)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        TMP_Text text = go.GetComponent<TextMeshProUGUI>();
        if (menuFont != null) text.font = menuFont;
        text.text = value;
        text.fontSize = fontSize;
        text.color = ivory;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        Place(go.GetComponent<RectTransform>(), position, size);
        return text;
    }

    private static void Place(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        rect.localScale = Vector3.one;
    }
}




