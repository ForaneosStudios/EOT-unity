using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DisallowMultipleComponent]
public sealed class SoulAbilityMenu : MonoBehaviour
{
    [Serializable]
    private sealed class Ability
    {
        public string id;
        public string displayName;
        [TextArea] public string description;
        public string effectLabel;
        public string effectValue;
        public string activateKey;
        public Sprite icon;
    }

    [Serializable]
    private sealed class Slot
    {
        public UnityEngine.UI.Button button;
        public UnityEngine.UI.Image frame;
        public UnityEngine.UI.Image icon;
        public TMP_Text question;
        public TMP_Text status;
    }

    [SerializeField] private PlayerSoulAbsorption soulAbsorption;
    [SerializeField] private MonoBehaviour pauseMenuController;
    [SerializeField] private Ability[] abilities;
    [SerializeField] private Slot[] slots;
    [SerializeField] private Sprite normalFrame;
    [SerializeField] private Sprite selectedFrame;
    [SerializeField] private Sprite unknownFrame;
    [SerializeField] private GameObject menuPanel;
    [SerializeField] private UnityEngine.UI.Button closeButton;
    [SerializeField] private TMP_Text discoveryCount;
    [SerializeField] private GameObject unknownDetails;
    [SerializeField] private GameObject knownDetails;
    [SerializeField] private UnityEngine.UI.Image detailIcon;
    [SerializeField] private TMP_Text detailName;
    [SerializeField] private TMP_Text detailStatus;
    [SerializeField] private TMP_Text detailDescription;
    [SerializeField] private TMP_Text detailEffectLabel;
    [SerializeField] private TMP_Text detailEffectValue;
    [SerializeField] private TMP_Text detailUses;
    [SerializeField] private TMP_Text detailKey;
    [SerializeField] private GameObject toast;
    [SerializeField] private TMP_Text toastName;
    [SerializeField, Min(1f)] private float toastSeconds = 4f;

    private const int Columns = 3;
    private static readonly HashSet<string> SessionDiscoveries = new HashSet<string>(StringComparer.Ordinal);
    private PlayerMovement movement;
    private PlayerAttack attack;
    private PlayerDash dash;
    private Health health;
    private bool movementWasEnabled;
    private bool attackWasEnabled;
    private bool dashWasEnabled;
    private bool pauseWasEnabled;
    private bool previousCursorVisible;
    private CursorLockMode previousCursorLock;
    private float previousTimeScale;
    private float hideToastAt;
    private int selected;
    private bool isOpen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSessionDiscoveries() => SessionDiscoveries.Clear();

    private void Awake()
    {
        if (menuPanel == null || toast == null || soulAbsorption == null ||
            slots == null || slots.Length == 0 || closeButton == null)
        {
            Debug.LogError("SoulAbilityMenu: faltan referencias. Revisa el menú generado y Player Soul Absorption.", this);
            enabled = false;
            return;
        }

        menuPanel.SetActive(false);
        toast.SetActive(false);

        movement = soulAbsorption.GetComponentInParent<PlayerMovement>();
        attack = soulAbsorption.GetComponentInParent<PlayerAttack>();
        dash = soulAbsorption.GetComponentInParent<PlayerDash>();
        health = soulAbsorption.GetComponentInParent<Health>();
        for (int i = 0; i < slots.Length; i++)
        {
            int slotIndex = i;
            slots[i].button.onClick.AddListener(() => SelectSlot(slotIndex));
        }
        closeButton.onClick.AddListener(Close);
    }

    private void Update()
    {
        if (toast.activeSelf && Time.unscaledTime >= hideToastAt) toast.SetActive(false);

        if (isOpen && (soulAbsorption == null || (health != null && health.IsDead)))
        {
            Close();
            return;
        }

        if (Pressed(KeyCode.H))
        {
            if (isOpen) Close();
            else TryOpen();
            return;
        }
        if (!isOpen) return;

        int column = selected % Columns;
        if (Pressed(KeyCode.LeftArrow) && column > 0) SelectSlot(selected - 1);
        else if (Pressed(KeyCode.RightArrow) && column < Columns - 1) SelectSlot(selected + 1);
        else if (Pressed(KeyCode.UpArrow)) SelectSlot(selected - Columns);
        else if (Pressed(KeyCode.DownArrow)) SelectSlot(selected + Columns);
    }

    private void LateUpdate()
    {
        if (soulAbsorption == null || soulAbsorption.RemainingUses <= 0) return;

        int index = EquippedIndex();
        if (index < 0) return;
        Ability ability = GetAbility(index);
        if (!SessionDiscoveries.Add(ability.id)) return;

        if (isOpen)
        {
            SelectSlot(index);
            return;
        }
        toastName.text = ability.displayName;
        hideToastAt = Time.unscaledTime + toastSeconds;
        toast.SetActive(true);
    }

    private void TryOpen()
    {
        if (Time.timeScale <= 0f || soulAbsorption == null || soulAbsorption.IsInteractionActive ||
            (dash != null && dash.IsDashing) || (health != null && health.IsDead))
            return;

        isOpen = true;
        previousTimeScale = Time.timeScale;
        previousCursorVisible = Cursor.visible;
        previousCursorLock = Cursor.lockState;
        pauseWasEnabled = pauseMenuController != null && pauseMenuController.enabled;
        movementWasEnabled = movement != null && movement.enabled;
        attackWasEnabled = attack != null && attack.enabled;
        dashWasEnabled = dash != null && dash.enabled;

        if (pauseWasEnabled) pauseMenuController.enabled = false;
        if (movementWasEnabled) movement.enabled = false;
        if (attackWasEnabled) attack.enabled = false;
        if (dashWasEnabled) dash.enabled = false;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        int equipped = EquippedIndex();
        int next = 0;
        if (equipped >= 0 && IsDiscovered(equipped))
            next = equipped;
        else
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (!IsDiscovered(i)) continue;
                next = i;
                break;
            }
        }
        toast.SetActive(false);
        menuPanel.SetActive(true);
        SelectSlot(next);
    }

    private void Close()
    {
        if (!isOpen) return;
        isOpen = false;
        menuPanel.SetActive(false);
        Time.timeScale = previousTimeScale;
        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;

        if (dashWasEnabled && dash != null) dash.enabled = true;
        if (attackWasEnabled && attack != null) attack.enabled = true;
        if (movementWasEnabled && movement != null) movement.enabled = true;
        if (pauseWasEnabled && pauseMenuController != null) pauseMenuController.enabled = true;
    }

    private void OnDisable()
    {
        Close();
        if (toast != null) toast.SetActive(false);
    }

    private void SelectSlot(int index)
    {
        if (!isOpen || index < 0 || index >= slots.Length) return;
        selected = index;
        int equipped = EquippedIndex();
        int count = 0;
        for (int i = 0; i < slots.Length; i++)
        {
            Slot slot = slots[i];
            bool known = IsDiscovered(i);
            if (known) count++;
            slot.frame.sprite = i == selected ? selectedFrame : known ? normalFrame : unknownFrame;
            slot.icon.sprite = known ? GetAbility(i).icon : null;
            slot.icon.enabled = slot.icon.sprite != null;
            slot.question.enabled = !known;
            slot.status.enabled = i == equipped;
        }

        discoveryCount.text = $"{count} / {slots.Length}";
        bool revealed = IsDiscovered(selected);
        knownDetails.SetActive(revealed);
        unknownDetails.SetActive(!revealed);
        if (!revealed) return;

        Ability ability = GetAbility(selected);
        bool equippedHere = selected == equipped;
        detailIcon.sprite = ability.icon;
        detailName.text = ability.displayName;
        detailStatus.text = equippedHere ? "Equipada" : "Descubierta";
        detailDescription.text = ability.description;
        detailEffectLabel.text = ability.effectLabel;
        detailEffectValue.text = ability.effectValue;
        detailUses.text = equippedHere ? soulAbsorption.RemainingUses.ToString() : "0";
        detailKey.text = ability.activateKey;
    }

    private Ability GetAbility(int index)
    {
        if (abilities == null || index >= abilities.Length) return null;
        Ability ability = abilities[index];
        return ability != null && !string.IsNullOrWhiteSpace(ability.id) &&
            !string.IsNullOrWhiteSpace(ability.displayName) ? ability : null;
    }

    private bool IsDiscovered(int index)
    {
        Ability ability = GetAbility(index);
        return ability != null && SessionDiscoveries.Contains(ability.id);
    }

    private int EquippedIndex()
    {
        if (soulAbsorption == null || soulAbsorption.RemainingUses <= 0) return -1;
        for (int i = 0; i < slots.Length; i++)
        {
            Ability ability = GetAbility(i);
            if (ability != null && string.Equals(ability.displayName, soulAbsorption.EquippedAbility, StringComparison.Ordinal))
                return i;
        }
        return -1;
    }

    private static bool Pressed(KeyCode key)
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            switch (key)
            {
                case KeyCode.H: return keyboard.hKey.wasPressedThisFrame;
                case KeyCode.LeftArrow: return keyboard.leftArrowKey.wasPressedThisFrame;
                case KeyCode.RightArrow: return keyboard.rightArrowKey.wasPressedThisFrame;
                case KeyCode.UpArrow: return keyboard.upArrowKey.wasPressedThisFrame;
                case KeyCode.DownArrow: return keyboard.downArrowKey.wasPressedThisFrame;
            }
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(key);
#else
        return false;
#endif
    }
}
