using System;
using System.Reflection;
using UnityEngine;

namespace Echoes.GluttonyArena
{
    public static class ArenaReflection
    {
        public static FieldInfo Field(object target, string name)
        {
            if (target == null) return null;
            for (Type t = target.GetType(); t != null; t = t.BaseType)
            {
                FieldInfo field = t.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (field != null) return field;
            }
            return null;
        }
        public static T Read<T>(object target, string name, T fallback)
        {
            FieldInfo field = Field(target, name);
            if (field == null) return fallback;
            object value = field.GetValue(target);
            if (value is T typed) return typed;
            try { return (T)Convert.ChangeType(value, typeof(T)); }
            catch (Exception) { return fallback; }
        }
        public static bool BoolProperty(object target, string name)
        {
            if (target == null) return false;
            PropertyInfo property = target.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            return property != null && property.PropertyType == typeof(bool) && (bool)property.GetValue(target, null);
        }
        public static MonoBehaviour Named(GameObject root, string name)
        {
            foreach (MonoBehaviour b in root.GetComponentsInChildren<MonoBehaviour>(true))
                if (b != null && b.GetType().Name == name) return b;
            return null;
        }
        public static MonoBehaviour HealthInParents(Transform node)
        {
            for (Transform at = node; at != null; at = at.parent)
                foreach (MonoBehaviour b in at.GetComponents<MonoBehaviour>())
                    if (b != null && b.GetType().GetProperty("CurrentHealth") != null && b.GetType().GetProperty("MaxHealth") != null) return b;
            return null;
        }
        public static Collider2D BodyCollider(Rigidbody2D body)
        {
            if (body == null) return null;
            foreach (Collider2D col in body.GetComponentsInChildren<Collider2D>())
                if (col.enabled && !col.isTrigger && col.attachedRigidbody == body) return col;
            return null;
        }
        public static int ObstacleMask(Component template)
        {
            int mask = Read(template, "obstacleLayers", (LayerMask)LayerMask.GetMask("Ground")).value;
            return mask != 0 ? mask : LayerMask.GetMask("Ground");
        }
        public static bool TemporaryPlatform(BossArenaController2D arena, Collider2D col)
        {
            if (arena == null || arena.platformSet == null || arena.platformSet.platforms == null || col == null) return false;
            foreach (Transform p in arena.platformSet.platforms)
                if (p != null && (col.transform == p || col.transform.IsChildOf(p))) return true;
            return false;
        }
    }
}
