using System;
using UnityEngine;

public class PlayerSouls : MonoBehaviour
{
    public event Action<int> OnSoulsChanged;
    public int CurrentSouls { get; private set; }

    private void Start()
    {
        OnSoulsChanged?.Invoke(CurrentSouls);
    }

    public void AddSouls(int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        CurrentSouls += amount;
        Debug.Log($"Souls: {CurrentSouls}");
        OnSoulsChanged?.Invoke(CurrentSouls);
    }
}