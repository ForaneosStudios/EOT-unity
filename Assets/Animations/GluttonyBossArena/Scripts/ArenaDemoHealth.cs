using UnityEngine;

namespace Echoes.GluttonyArena
{
    // Only for the clearly named visual test boss, never added to your real boss.
    public sealed class ArenaDemoHealth : MonoBehaviour
    {
        [Min(1)] public int maxHealth = 100;
        public int CurrentHealth { get; private set; }
        public int MaxHealth => maxHealth;
        public bool IsDead => CurrentHealth <= 0;
        void Awake() { CurrentHealth = maxHealth; }
        public void ResetHealth() { CurrentHealth = maxHealth; }
        public void TakeDamage(int amount) { CurrentHealth = Mathf.Max(0, CurrentHealth - Mathf.Max(0, amount)); }
    }
}
