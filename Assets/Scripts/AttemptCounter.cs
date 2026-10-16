using System;
using UnityEngine;

public class AttemptCounter : MonoBehaviour
{
    [SerializeField] private Health playerHealth;

    public event Action<int> OnAttemptsChanged;
    public int CurrentAttempt { get; private set; } = 1;

    private void Awake()
    {
        if (playerHealth == null)
        {
            Debug.LogError($"{name}: AttemptCounter is missing the Player Health reference.", this);
        }
    }

    private void OnEnable()
    {
        if (playerHealth != null)
        {
            playerHealth.OnDeath += HandlePlayerDeath;
        }
    }

    private void OnDisable()
    {
        if (playerHealth != null)
        {
            playerHealth.OnDeath -= HandlePlayerDeath;
        }
    }

    private void Start()
    {
        OnAttemptsChanged?.Invoke(CurrentAttempt);
    }

    private void HandlePlayerDeath()
    {
        CurrentAttempt++;
        Debug.Log($"Attempt {CurrentAttempt}");
        OnAttemptsChanged?.Invoke(CurrentAttempt);
    }
}