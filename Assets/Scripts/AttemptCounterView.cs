using TMPro;
using UnityEngine;

public class AttemptCounterView : MonoBehaviour
{
    [SerializeField] private AttemptCounter attemptCounter;
    [SerializeField] private TMP_Text counterText;

    private void Awake()
    {
        if (attemptCounter == null || counterText == null)
        {
            Debug.LogError($"{name}: AttemptCounterView is missing a reference.", this);
        }
    }

    private void OnEnable()
    {
        if (attemptCounter != null)
        {
            attemptCounter.OnAttemptsChanged += Refresh;
        }
    }

    private void OnDisable()
    {
        if (attemptCounter != null)
        {
            attemptCounter.OnAttemptsChanged -= Refresh;
        }
    }

    private void Start()
    {
        if (attemptCounter != null)
        {
            Refresh(attemptCounter.CurrentAttempt);
        }
    }

    private void Refresh(int attempt)
    {
        if (counterText != null)
        {
            counterText.text = $"Intento: {attempt}";
        }
    }
}