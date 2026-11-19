using UnityEngine;
using Echoes.GluttonyArena;
namespace Echoes.GluttonyBossCombat
{
    public static class GluttonyDamage
    {
        public static bool IsPlayerBody(Collider2D col, Rigidbody2D player) => col != null && !col.isTrigger && player != null &&
            (col.attachedRigidbody == player || col.transform == player.transform || col.transform.IsChildOf(player.transform));
        public static bool Apply(Rigidbody2D player, int damage)
        {
            if (player == null || ArenaReflection.BoolProperty(ArenaReflection.Named(player.gameObject, "PlayerDash"), "IsDashing")) return false;
            MonoBehaviour health = ArenaHealthReader.Find(player.gameObject);
            if (health == null || ArenaReflection.BoolProperty(health, "IsDead")) return false;
            var method = health.GetType().GetMethod("TakeDamage", new[] { typeof(int) });
            if (method == null) return false;
            object result = method.Invoke(health, new object[] { damage });
            return result is bool success && success;
        }
    }
}
