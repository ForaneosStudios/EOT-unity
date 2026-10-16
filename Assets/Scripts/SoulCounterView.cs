using TMPro;
using UnityEngine;

public class SoulCounterView : MonoBehaviour
{
    [SerializeField] private PlayerSouls playerSouls;
    [SerializeField] private TMP_Text counterText;

    private void Awake()
    {
        if (playerSouls == null || counterText == null)
        {
            Debug.LogError($"{name}: SoulCounterView is missing a reference.", this);
        }
    }

    private void OnEnable()
    {
        if (playerSouls != null)
        {
            playerSouls.OnSoulsChanged += Refresh;
        }
    }

    private void OnDisable()
    {
        if (playerSouls != null)
        {
            playerSouls.OnSoulsChanged -= Refresh;
        }
    }

    private void Start()
    {
        if (playerSouls != null)
        {
            Refresh(playerSouls.CurrentSouls);
        }
    }

    private void Refresh(int souls)
    {
        if (counterText != null)
        {
            counterText.text = $"Almas: {souls}";
        }
    }
}