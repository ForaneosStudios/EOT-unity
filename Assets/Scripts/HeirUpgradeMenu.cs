using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

[DisallowMultipleComponent]
public sealed class HeirUpgradeMenu : MonoBehaviour
{
    [Serializable]
    private sealed class UpgradeRow
    {
        public UnityEngine.UI.Button button;
        public TMP_Text levelText;
        public GameObject selectedIndicator;
        public Sprite icon;
        public UnityEngine.UI.Image[] levelPips;
    }

    private static readonly string[] Titles =
    {
        "ATAQUE", "MOVIMIENTO", "DASH", "VIDA MÁXIMA", "RECUPERACIÓN"
    };

    private static readonly string[] Descriptions =
    {
        "Añade 1 de daño a los golpes del mazo.",
        "Aumenta 5 % de la velocidad base al caminar y correr.",
        "Reduce 5 % del tiempo de recarga base del dash.",
        "Añade 1 punto de vida máxima y recupera ese punto al comprar la mejora.",
        "Añade 1 punto de curación cada vez que recuperas vida."
    };

    [Header("Player")]
    [SerializeField] private PlayerUpgrades playerUpgrades;

    [Header("Menu")]
    [SerializeField] private TMP_Text soulCountText;
    [SerializeField] private UpgradeRow[] rows = new UpgradeRow[PlayerUpgrades.StatCount];
    [SerializeField] private TMP_Text detailTitle;
    [SerializeField] private TMP_Text detailDescription;
    [SerializeField] private TMP_Text detailLevel;
    [SerializeField] private TMP_Text detailCost;
    [SerializeField] private UnityEngine.UI.Image detailIcon;
    [SerializeField] private UnityEngine.UI.Button upgradeButton;

    [Header("Optional Level Diamonds")]
    [SerializeField] private Sprite filledPip;
    [SerializeField] private Sprite emptyPip;

    private UnityAction[] selectActions;
    private int selectedIndex;
    private int displayedSoulPoints = -1;

    private void Awake()
    {
        if (playerUpgrades == null)
        {
            Debug.LogError("HeirUpgradeMenu: asigna el componente Player Upgrades del Player.", this);
            enabled = false;
            return;
        }

        if (upgradeButton != null) upgradeButton.onClick.AddListener(BuySelected);
        selectActions = new UnityAction[Mathf.Min(rows.Length, PlayerUpgrades.StatCount)];
        for (int i = 0; i < selectActions.Length; i++)
        {
            if (rows[i] == null || rows[i].button == null) continue;
            int index = i;
            selectActions[i] = () => Select(index);
            rows[i].button.onClick.AddListener(selectActions[i]);
        }
    }

    private void OnEnable() => Refresh();

    private void Update()
    {
        if (playerUpgrades != null && playerUpgrades.SoulPoints != displayedSoulPoints)
            Refresh();
    }

    private void OnDestroy()
    {
        if (upgradeButton != null) upgradeButton.onClick.RemoveListener(BuySelected);
        if (selectActions == null) return;
        for (int i = 0; i < selectActions.Length; i++)
            if (selectActions[i] != null && rows[i] != null && rows[i].button != null)
                rows[i].button.onClick.RemoveListener(selectActions[i]);
    }

    public void Select(int index)
    {
        if (index < 0 || index >= PlayerUpgrades.StatCount) return;
        selectedIndex = index;
        Refresh();
    }

    public void BuySelected()
    {
        if (!isActiveAndEnabled || playerUpgrades == null) return;
        playerUpgrades.TryUpgrade((PlayerUpgrades.Stat)selectedIndex);
        Refresh();
    }

    public void Refresh()
    {
        if (playerUpgrades == null) return;
        displayedSoulPoints = playerUpgrades.SoulPoints;
        if (soulCountText != null) soulCountText.text = $"ALMAS  {displayedSoulPoints}";

        int rowCount = Mathf.Min(rows.Length, PlayerUpgrades.StatCount);
        for (int i = 0; i < rowCount; i++)
        {
            UpgradeRow row = rows[i];
            if (row == null) continue;
            int level = playerUpgrades.GetLevel((PlayerUpgrades.Stat)i);
            if (row.levelText != null) row.levelText.text = $"NIVEL {level} / {PlayerUpgrades.MaxLevel}";
            if (row.selectedIndicator != null) row.selectedIndicator.SetActive(i == selectedIndex);
            if (filledPip == null || emptyPip == null || row.levelPips == null) continue;
            for (int pip = 0; pip < row.levelPips.Length; pip++)
                if (row.levelPips[pip] != null) row.levelPips[pip].sprite = pip < level ? filledPip : emptyPip;
        }

        var stat = (PlayerUpgrades.Stat)selectedIndex;
        int currentLevel = playerUpgrades.GetLevel(stat);
        bool atMax = currentLevel == PlayerUpgrades.MaxLevel;
        if (detailTitle != null) detailTitle.text = Titles[selectedIndex];
        if (detailDescription != null) detailDescription.text = Descriptions[selectedIndex];
        if (detailLevel != null) detailLevel.text = $"NIVEL ACTUAL {currentLevel} / {PlayerUpgrades.MaxLevel}";
        if (detailCost != null)
            detailCost.text = atMax ? "NIVEL MÁXIMO" : $"COSTO {playerUpgrades.Cost} {(playerUpgrades.Cost == 1 ? "ALMA" : "ALMAS")}";
        if (detailIcon != null)
        {
            Sprite icon = selectedIndex < rowCount ? rows[selectedIndex]?.icon : null;
            detailIcon.sprite = icon;
            detailIcon.enabled = icon != null;
        }
        if (upgradeButton != null) upgradeButton.interactable = playerUpgrades.CanUpgrade(stat);
    }
}
