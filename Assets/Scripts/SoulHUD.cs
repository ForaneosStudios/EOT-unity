using TMPro;
using UnityEngine;

public sealed class SoulHUD : MonoBehaviour
{
    [Header("Player")]
    [SerializeField] private PlayerSoulPoints soulPoints;
    [SerializeField] private PlayerSoulAbsorption soulAbsorption;

    [Header("UI Texts")]
    [SerializeField] private TMP_Text hudSoulPointsText;
    [SerializeField] private TMP_Text abilityUsesText;
    [SerializeField] private TMP_Text menuSoulPointsText;

    private int displayedPoints = -1;
    private int displayedUses = -1;

    private void OnEnable()
    {
        displayedPoints = -1;
        displayedUses = -1;
        Refresh();
    }

    private void LateUpdate()
    {
        Refresh();
    }

    private void Refresh()
    {
        int points = soulPoints != null ? soulPoints.Points : 0;
        if (points != displayedPoints)
        {
            displayedPoints = points;
            string value = points.ToString();
            if (hudSoulPointsText != null) hudSoulPointsText.text = value;
            if (menuSoulPointsText != null) menuSoulPointsText.text = value;
        }

        int uses = soulAbsorption != null ? soulAbsorption.RemainingUses : 0;
        if (uses != displayedUses)
        {
            displayedUses = uses;
            if (abilityUsesText != null) abilityUsesText.text = uses.ToString();
        }
    }
}
