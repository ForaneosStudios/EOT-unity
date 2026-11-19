using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public sealed class ControlsMenu : MonoBehaviour
{
    [SerializeField] private Canvas menuCanvas;
    [SerializeField] private UnityEngine.UI.Button controlsButton;
    [SerializeField] private UnityEngine.UI.Button playButton;
    [SerializeField] private UnityEngine.UI.Button quitButton;
    [SerializeField] private Sprite background;
    [SerializeField] private Sprite backButtonSprite;
    [SerializeField] private TMP_FontAsset menuFont;

    private readonly Color titleColor = new Color32(242, 200, 184, 255);
    private readonly Color textColor = new Color32(240, 222, 197, 255);
    private readonly Color mutedColor = new Color32(201, 182, 167, 255);
    private RectTransform panel;
    private UnityEngine.UI.Button backButton;
    private TextMeshProUGUI moveLabel;
    private TextMeshProUGUI attackLabel;
    [SerializeField] private Sprite mouseDiagram;
    private readonly Dictionary<string, UnityEngine.UI.Image> keyTiles =
        new Dictionary<string, UnityEngine.UI.Image>(System.StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> assignedKeys =
        new HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
    private readonly UnityEngine.UI.Image[] mouseButtons = new UnityEngine.UI.Image[3];
    private readonly bool[] attackMouseButtons = new bool[3];
    private static readonly Color IdleKey = new Color32(43, 33, 32, 255);
    private static readonly Color AssignedKey = new Color32(99, 45, 38, 255);
    private static readonly Color PressedKey = new Color32(183, 64, 47, 255);
    private GameObject[] mainOptions;
    private bool[] previousActive;
    private bool isOpen;
    private float openedAt;
    private readonly List<string> moveKeys = new List<string>();
    private readonly List<string> attackKeys = new List<string>();

    private const float DemoDuration = 3.5f;

    private void Awake()
    {
        if (menuCanvas == null || controlsButton == null || playButton == null ||
            quitButton == null || background == null || mouseDiagram == null)
        {
            Debug.LogError("Assign Menu Canvas, the three menu buttons, Background and Mouse Diagram on Controls Menu.", this);
            enabled = false;
            return;
        }

        mainOptions = new[] { playButton.gameObject, quitButton.gameObject, controlsButton.gameObject };
        previousActive = new bool[mainOptions.Length];
        BuildPanel();
    }

    private void OnEnable()
    {
        if (panel != null)
            controlsButton.onClick.AddListener(Open);
    }

    private void OnDisable()
    {
        if (panel == null)
            return;

        controlsButton.onClick.RemoveListener(Open);
        Close();
    }

    private void Update()
    {
        if (!isOpen)
            return;

        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            Close();
            return;
        }

        foreach (var tile in keyTiles)
            tile.Value.color = assignedKeys.Contains(tile.Key) ? AssignedKey : IdleKey;

        if (keyboard != null)
        {
            foreach (var key in keyboard.allKeys)
            {
                if (key.isPressed && keyTiles.TryGetValue(key.name, out var tile))
                    tile.color = PressedKey;
            }

            if (keyboard.rightShiftKey.isPressed)
                keyTiles["leftShift"].color = PressedKey;
        }

        float demoTime = (Time.unscaledTime - openedAt) % DemoDuration;
        int moveIndex = Mathf.FloorToInt((demoTime - .55f) / .55f);
        if (demoTime >= .55f && demoTime < 1.65f && moveKeys.Count > 0 &&
            keyTiles.TryGetValue(moveKeys[moveIndex % moveKeys.Count], out var moveTile))
        {
            moveTile.color = PressedKey;
        }

        if (demoTime >= 1.65f && demoTime < 2.08f)
            keyTiles["space"].color = PressedKey;

        bool demoAttack = (demoTime >= 2.22f && demoTime < 2.48f) ||
                          (demoTime >= 2.66f && demoTime < 2.92f);
        if (demoAttack && System.Array.IndexOf(attackMouseButtons, true) < 0 && attackKeys.Count > 0 &&
            keyTiles.TryGetValue(attackKeys[0], out var attackTile))
        {
            attackTile.color = PressedKey;
        }

        // Show the same mouse button on both beats of the combo.
        int demoMouse = demoAttack ? System.Array.IndexOf(attackMouseButtons, true) : -1;
        var mouse = Mouse.current;
        PaintMouse(0, (mouse != null && mouse.leftButton.isPressed) || demoMouse == 0);
        PaintMouse(1, (mouse != null && mouse.rightButton.isPressed) || demoMouse == 1);
        PaintMouse(2, (mouse != null && mouse.middleButton.isPressed) || demoMouse == 2);
    }

    private void PaintMouse(int index, bool pressed)
    {
        mouseButtons[index].color = pressed ? PressedKey :
            attackMouseButtons[index] ? AssignedKey : new Color32(42, 34, 33, 255);
    }

    public void Open()
    {
        if (panel == null || isOpen)
            return;

        assignedKeys.Clear();
        moveKeys.Clear();
        attackKeys.Clear();
        assignedKeys.UnionWith(new[] { "leftShift", "space", "q", "e", "f", "h", "u", "escape" });
        System.Array.Clear(attackMouseButtons, 0, attackMouseButtons.Length);
        using (var controls = new PlayerControls())
        {
            moveLabel.text = DescribeBindings(controls.Player.Move, horizontalOnly: true) + " · Moverse";
            attackLabel.text = DescribeBindings(controls.Player.Attack);
        }

        openedAt = Time.unscaledTime;
        isOpen = true;
        for (int i = 0; i < mainOptions.Length; i++)
        {
            previousActive[i] = mainOptions[i].activeSelf;
            mainOptions[i].SetActive(false);
        }

        panel.gameObject.SetActive(true);
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(backButton.gameObject);
    }

    public void Close()
    {
        if (!isOpen)
            return;

        isOpen = false;
        panel.gameObject.SetActive(false);
        for (int i = 0; i < mainOptions.Length; i++)
            mainOptions[i].SetActive(previousActive[i]);

        if (EventSystem.current != null && controlsButton.isActiveAndEnabled)
            EventSystem.current.SetSelectedGameObject(controlsButton.gameObject);
    }

    private string DescribeBindings(InputAction action, bool horizontalOnly = false)
    {
        var labels = new List<string>();
        for (int i = 0; i < action.bindings.Count; i++)
        {
            InputBinding binding = action.bindings[i];
            string path = binding.effectivePath;
            if (binding.isComposite || string.IsNullOrEmpty(path))
                continue;

            bool keyboard = path.StartsWith("<Keyboard>/", System.StringComparison.OrdinalIgnoreCase);
            bool mouse = path.StartsWith("<Mouse>/", System.StringComparison.OrdinalIgnoreCase);
            if (!keyboard && !mouse)
                continue;

            if (horizontalOnly && binding.isPartOfComposite &&
                !string.Equals(binding.name, "left", System.StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(binding.name, "right", System.StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(binding.name, "negative", System.StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(binding.name, "positive", System.StringComparison.OrdinalIgnoreCase))
                continue;

            string normalizedPath = path.ToLowerInvariant();
            if (keyboard)
            {
                string key = path.Substring("<Keyboard>/".Length);
                assignedKeys.Add(key);
                List<string> demoKeys = horizontalOnly ? moveKeys : attackKeys;
                if (keyTiles.ContainsKey(key) && !demoKeys.Contains(key))
                    demoKeys.Add(key);
            }
            else if (!horizontalOnly)
            {
                if (normalizedPath == "<mouse>/leftbutton") attackMouseButtons[0] = true;
                if (normalizedPath == "<mouse>/rightbutton") attackMouseButtons[1] = true;
                if (normalizedPath == "<mouse>/middlebutton") attackMouseButtons[2] = true;
            }

            string label = normalizedPath switch
            {
                "<mouse>/leftbutton" => "Clic izq.",
                "<mouse>/rightbutton" => "Clic der.",
                "<mouse>/middlebutton" => "Clic central",
                "<keyboard>/leftarrow" => "Flecha izq.",
                "<keyboard>/rightarrow" => "Flecha der.",
                "<keyboard>/space" => "Espacio",
                _ => InputControlPath.ToHumanReadableString(
                    path, InputControlPath.HumanReadableStringOptions.OmitDevice)
            };

            if (!string.IsNullOrEmpty(label) && !labels.Contains(label))
                labels.Add(label);
        }

        return labels.Count == 0 ? "Ver PlayerControls" : string.Join(" / ", labels);
    }

    private void BuildPanel()
    {
        panel = MakeRect(menuCanvas.transform, "ControlsPanel", 0, 0, 1, 1);
        panel.gameObject.SetActive(false);
        Transform fade = menuCanvas.transform.Find("FadeMenu");
        if (fade != null)
            panel.SetSiblingIndex(fade.GetSiblingIndex());

        var artwork = panel.gameObject.AddComponent<UnityEngine.UI.Image>();
        artwork.sprite = background;
        artwork.raycastTarget = true;

        MakeText(panel, "Title", "CONTROLES", .10f, .054f, .90f, .134f, 52, titleColor,
            TextAlignmentOptions.Center, true);
        MakeText(panel, "KeyboardHeader", "TECLADO", .085f, .17f, .62f, .217f, 25, titleColor,
            TextAlignmentOptions.Left, true);
        MakeText(panel, "MouseHeader", "RATÓN", .67f, .17f, .91f, .217f, 25, titleColor,
            TextAlignmentOptions.Center, true);

        var topKeys = new[] { "q", "w", "e", "r", "t", "y", "u" };
        var middleKeys = new[] { "a", "s", "d", "f", "g", "h", "j" };
        for (int i = 0; i < topKeys.Length; i++)
        {
            float x = .085f + i * .058f;
            AddKey(topKeys[i], topKeys[i].ToUpperInvariant(), x, .247f, .052f);
            AddKey(middleKeys[i], middleKeys[i].ToUpperInvariant(), x, .329f, .052f);
        }
        AddKey("leftShift", "Shift", .085f, .411f, .085f);
        AddKey("space", "Espacio", .177f, .411f, .242f);
        AddKey("escape", "Esc", .426f, .411f, .052f);
        AddKey("upArrow", "↑", .538f, .329f, .041f);
        AddKey("leftArrow", "←", .493f, .411f, .041f);
        AddKey("downArrow", "↓", .538f, .411f, .041f);
        AddKey("rightArrow", "→", .583f, .411f, .041f);

        var mouse = AddImage(panel, "MouseDiagram", .735f, .237f, .845f, .515f);
        mouse.sprite = mouseDiagram;
        mouse.preserveAspect = false;
        mouseButtons[0] = AddImage(mouse.transform, "LeftClick", .105f, .18f, .425f, .42f);
        mouseButtons[1] = AddImage(mouse.transform, "RightClick", .575f, .18f, .895f, .42f);
        mouseButtons[2] = AddImage(mouse.transform, "MiddleClick", .445f, .14f, .555f, .38f);

        moveLabel = AddDescription("MoveBinding", "", .085f, .505f, .62f, TextAlignmentOptions.Left);
        AddDescription("RunJump", "Shift + movimiento · Correr     Espacio · Saltar", .085f, .555f, .62f, TextAlignmentOptions.Left);
        AddDescription("DashInteract", "Q · Dash     E · Interactuar / absorber alma", .085f, .605f, .62f, TextAlignmentOptions.Left);
        AddDescription("SpecialAbilities", "F · Habilidad especial     H · Menú de habilidades", .085f, .655f, .62f, TextAlignmentOptions.Left);
        AddDescription("UpgradesPause", "U · Mejoras del Heredero     Esc · Pausa en partida", .085f, .705f, .62f, TextAlignmentOptions.Left);

        AddDescription("AttackTitle", "ATAQUE PRINCIPAL", .66f, .535f, .92f, TextAlignmentOptions.Center);
        attackLabel = AddDescription("AttackBinding", "", .66f, .582f, .92f, TextAlignmentOptions.Center);
        AddDescription("ComboTitle", "ATAQUE SECUNDARIO", .66f, .642f, .92f, TextAlignmentOptions.Center);
        AddDescription("Combo", "Pulsa el mismo botón\ndurante el primer golpe", .66f, .69f, .92f, TextAlignmentOptions.Center, .075f);

        var buttonRect = MakeRect(panel, "BackButton", .40f, .825f, .60f, .902f);
        var image = buttonRect.gameObject.AddComponent<UnityEngine.UI.Image>();
        Sprite returnSprite = backButtonSprite != null ? backButtonSprite : controlsButton.image?.sprite;
        image.sprite = returnSprite;
        image.color = returnSprite == null ? new Color32(71, 22, 21, 255) : Color.white;
        backButton = buttonRect.gameObject.AddComponent<UnityEngine.UI.Button>();
        backButton.targetGraphic = image;
        backButton.onClick.AddListener(Close);
        MakeText(buttonRect, "Label", "VOLVER", .08f, .06f, .92f, .94f, 25, textColor,
            TextAlignmentOptions.Center, true);
        MakeText(panel, "EscapeHint", "Esc · Volver", .40f, .91f, .60f, .949f, 15, mutedColor,
            TextAlignmentOptions.Center, false);
    }

    private void AddKey(string input, string label, float x, float y, float width)
    {
        var edge = AddImage(panel, input, x, y, x + width, y + .069f);
        edge.color = new Color32(112, 80, 71, 255);
        var face = AddImage(edge.transform, "Face", .025f, .032f, .975f, .90f);
        keyTiles.Add(input, face);
        MakeText(face.transform, "Label", label, .06f, .03f, .94f, .97f, 26, textColor,
            TextAlignmentOptions.Center, false);
    }

    private TextMeshProUGUI AddDescription(string name, string value, float x, float y,
        float right, TextAlignmentOptions alignment, float height = .045f)
    {
        return MakeText(panel, name, value, x, y, right, y + height, 23, textColor, alignment, false);
    }

    private static UnityEngine.UI.Image AddImage(Transform parent, string name, float left,
        float top, float right, float bottom)
    {
        var image = MakeRect(parent, name, left, top, right, bottom).gameObject
            .AddComponent<UnityEngine.UI.Image>();
        image.raycastTarget = false;
        return image;
    }

    private static RectTransform MakeRect(Transform parent, string objectName, float left,
        float top, float right, float bottom)
    {
        var rect = new GameObject(objectName, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(left, 1f - bottom);
        rect.anchorMax = new Vector2(right, 1f - top);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }

    private TextMeshProUGUI MakeText(Transform parent, string objectName, string value,
        float left, float top, float right, float bottom, float size, Color color,
        TextAlignmentOptions alignment, bool useMenuFont)
    {
        var rect = MakeRect(parent, objectName, left, top, right, bottom);
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (useMenuFont && menuFont != null)
            label.font = menuFont;
        label.text = value;
        label.color = color;
        label.alignment = alignment;
        label.fontSize = size;
        label.enableAutoSizing = true;
        label.fontSizeMin = size * .52f;
        label.fontSizeMax = size;
        label.raycastTarget = false;
        return label;
    }
}
