using UnityEngine;
using UnityEngine.UI;
using TMPro;

[RequireComponent(typeof(Slider))]
public class HealthBarUI : MonoBehaviour
{
    [SerializeField] private Health playerHealth;
    [SerializeField] private TMP_Text healthText;
    private Slider healthSlider;

    private void Awake()
    {
        healthSlider = GetComponent<Slider>();
        healthSlider.interactable = false;
        healthSlider.wholeNumbers = true;
        healthSlider.minValue = 0;
        healthSlider.navigation = new Navigation { mode = Navigation.Mode.None };
    }

    private void OnEnable()
    {
        if (playerHealth != null)
        {
            playerHealth.OnHealthChanged += UpdateBar;
            UpdateBar(playerHealth.CurrentHealth, playerHealth.MaxHealth);
        }
    }

    private void Start()
    {
        // Every Awake has run now, so Health has initialized its current value.
        if (playerHealth != null)
            UpdateBar(playerHealth.CurrentHealth, playerHealth.MaxHealth);
        else
            Debug.LogError("Assign Player Health on HealthBarUI.", this);
    }

    private void OnDisable()
    {
        if (playerHealth != null)
            playerHealth.OnHealthChanged -= UpdateBar;
    }

    private void UpdateBar(int currentHealth, int maxHealth)
    {
        healthSlider.maxValue = Mathf.Max(1, maxHealth);
        healthSlider.SetValueWithoutNotify(currentHealth);
        if (healthText != null)
            healthText.text = currentHealth + " / " + maxHealth;
    }
}



