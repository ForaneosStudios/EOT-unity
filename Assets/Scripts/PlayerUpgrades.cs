using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerSoulPoints), typeof(Health))]
public sealed class PlayerUpgrades : MonoBehaviour
{
    public enum Stat
    {
        Attack,
        Movement,
        Dash,
        MaxHealth,
        Recovery
    }

    public const int MaxLevel = 10;
    public const int StatCount = 5;
    public const int MovementPercentPerLevel = 5;
    public const int DashCooldownPercentPerLevel = 5;

    [SerializeField, Min(1)] private int soulCost = 1;

    private readonly int[] purchasedLevels = new int[StatCount];
    private PlayerSoulPoints wallet;
    private Health health;

    public int SoulPoints => wallet != null ? wallet.Points : 0;
    public int Cost => Mathf.Max(1, soulCost);
    public int AttackBonus => purchasedLevels[(int)Stat.Attack];
    public float MovementMultiplier => 1f + purchasedLevels[(int)Stat.Movement] * MovementPercentPerLevel / 100f;
    public float DashCooldownMultiplier => 1f - purchasedLevels[(int)Stat.Dash] * DashCooldownPercentPerLevel / 100f;
    public int MaxHealthBonus => purchasedLevels[(int)Stat.MaxHealth];
    public int RecoveryBonus => purchasedLevels[(int)Stat.Recovery];

    private void Awake()
    {
        wallet = GetComponent<PlayerSoulPoints>();
        health = GetComponent<Health>();
    }

    public int GetLevel(Stat stat) => purchasedLevels[(int)stat] + 1;

    public bool CanUpgrade(Stat stat)
    {
        int index = (int)stat;
        return index >= 0 && index < StatCount && health != null && !health.IsDead &&
            wallet != null && GetLevel(stat) < MaxLevel && wallet.Points >= Cost;
    }

    public bool TryUpgrade(Stat stat)
    {
        if (!CanUpgrade(stat) || !wallet.TrySpendPoints(Cost))
            return false;

        purchasedLevels[(int)stat]++;
        if (stat == Stat.MaxHealth)
            health.ApplyMaxHealthUpgrade(1);
        return true;
    }
}
