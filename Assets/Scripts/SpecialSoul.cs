using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(SpriteRenderer))]
public sealed class SpecialSoul : MonoBehaviour
{
    [Header("Healing Soul")]
    [Tooltip("When enabled, this soul only grants guaranteed healing.")]
    [SerializeField] private bool isHealingSoul;

    [Header("Rewards")]
    [SerializeField, Min(1)] private int soulPoints = 1;
    [SerializeField, Range(0f, 1f)] private float healChance = 0.5f;
    [SerializeField, Min(1)] private int healAmount = 1;

    [SerializeField, Range(0f, 1f)] private float abilityChance = 0.5f;
    [SerializeField] private string abilityName = "Onda de La Llorona";
    [SerializeField, Min(1)] private int abilityUses = 3;

    [Header("Alternate Ability")]
    [SerializeField] private string alternateAbilityName;
    [SerializeField, Min(1)] private int alternateAbilityUses = 3;
    [SerializeField, Range(0f, 1f)] private float alternateAbilityShare = 0.5f;

    [Header("Movement Unlock")]
    [SerializeField] private bool unlocksDoubleJump;

    public bool IsHealingSoul => isHealingSoul;

    public bool UnlocksDoubleJump =>
        !isHealingSoul && unlocksDoubleJump;

    public int SoulPoints =>
        isHealingSoul ? 0 : soulPoints;

    public int HealAmount => healAmount;

    public string AbilityName =>
        isHealingSoul ? string.Empty : abilityName;

    public int AbilityUses =>
        isHealingSoul ? 0 : abilityUses;

    private static readonly HashSet<SpecialSoul> activeSouls =
        new HashSet<SpecialSoul>();

    private SpriteRenderer spriteRenderer;
    private bool reserved;
    private bool wasVisible;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    private void OnEnable()
    {
        activeSouls.Add(this);
    }

    private void OnDisable()
    {
        activeSouls.Remove(this);
    }

    public static SpecialSoul FindNearest(
        Vector2 position,
        float radius)
    {
        SpecialSoul nearest = null;
        float nearestDistance = radius * radius;

        foreach (SpecialSoul soul in activeSouls)
        {
            if (soul == null || soul.reserved)
                continue;

            float distance =
                ((Vector2)soul.transform.position - position)
                .sqrMagnitude;

            if (distance <= nearestDistance)
            {
                nearestDistance = distance;
                nearest = soul;
            }
        }

        return nearest;
    }

    public bool TryReserve()
    {
        if (reserved || !isActiveAndEnabled)
            return false;

        reserved = true;
        wasVisible = spriteRenderer.enabled;
        spriteRenderer.enabled = false;

        return true;
    }

    public void Release()
    {
        if (!reserved)
            return;

        reserved = false;
        spriteRenderer.enabled = wasVisible;
    }

    public void RollRewards(
        out bool heal,
        out bool ability)
    {
        RollRewards(
            out heal,
            out string awardedName,
            out _
        );

        ability = !string.IsNullOrEmpty(awardedName);
    }

    public void RollRewards(
        out bool heal,
        out string awardedName,
        out int awardedUses)
    {
        // Healing souls always heal and grant no ability.
        if (isHealingSoul)
        {
            heal = true;
            awardedName = string.Empty;
            awardedUses = 0;
            return;
        }

        // Preserve the original rewards for other souls.
        heal = healChance >= 1f ||
               Random.value < healChance;

        float roll = Random.value;

        if (abilityChance <= 0f ||
            (abilityChance < 1f && roll >= abilityChance))
        {
            awardedName = string.Empty;
            awardedUses = 0;
            return;
        }

        float alternateChance =
            abilityChance * alternateAbilityShare;

        bool alternate =
            !string.IsNullOrWhiteSpace(alternateAbilityName) &&
            (alternateChance >= 1f || roll < alternateChance);

        awardedName = alternate
            ? alternateAbilityName
            : abilityName;

        awardedUses = alternate
            ? alternateAbilityUses
            : abilityUses;
    }
}