using System;
using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class LevelGoal : MonoBehaviour
{
    [SerializeField] private LayerMask playerLayers;

    public event Action OnGoalReached;
    public bool IsReached { get; private set; }

    private void Awake()
    {
        if (playerLayers.value == 0)
        {
            Debug.LogError($"{name}: LevelGoal has no Player Layers assigned.", this);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        // The goal can only be reached once
        if (IsReached)
        {
            return;
        }

        if ((playerLayers.value & (1 << other.gameObject.layer)) == 0)
        {
            return;
        }

        Health playerHealth = other.GetComponentInParent<Health>();
        if (playerHealth == null || playerHealth.IsDead)
        {
            return;
        }

        IsReached = true;
        Debug.Log("Level goal reached");
        OnGoalReached?.Invoke();
    }
}