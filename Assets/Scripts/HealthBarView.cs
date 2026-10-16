using TMPro;
using UnityEngine;

public class HealthBarView : MonoBehaviour
{
    [SerializeField] private Health playerHealth;
    [SerializeField] private RectTransform fill;
    [SerializeField] private TMP_Text valueText;

    private void Awake()
    {
        if (playerHealth == null || fill == null)
        {
            Debug.LogError($"{name}: HealthBarView is missing a reference.", this);
        }
    }

    private void OnEnable()
    {
        if (playerHealth != null)
        {
            playerHealth.OnHealthChanged += Refresh;
        }
    }

    private void OnDisable()
    {
        if (playerHealth != null)
        {
            playerHealth.OnHealthChanged -= Refresh;
        }
    }

    private void Start()
    {
        if (playerHealth != null)
        {
            Refresh(playerHealth.CurrentHealth, playerHealth.MaxHealth);
        }
    }

    private void Refresh(int current, int max)
    {
        float ratio = max > 0 ? (float)current / max : 0f;

        // The fill pivot is on the left, so scaling X shrinks it from the right
        if (fill != null)
        {
            fill.localScale = new Vector3(ratio, 1f, 1f);
        }

        if (valueText != null)
        {
            valueText.text = $"{current} / {max}";
        }
    }
}