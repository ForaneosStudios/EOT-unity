using System;
using System.Reflection;
using UnityEngine;

namespace Echoes.GluttonyArena
{
    // Adapter: no duplicate Health class and no compile-time dependency on your combat scripts.
    public sealed class ArenaHealthReader
    {
        Component source;
        PropertyInfo current, maximum, dead;
        public Component Source => source;
        public bool Bound => source != null && current != null && maximum != null;
        public bool Bind(Component candidate)
        {
            source = candidate;
            if (candidate == null) return false;
            Type t = candidate.GetType();
            current = t.GetProperty("CurrentHealth");
            maximum = t.GetProperty("MaxHealth");
            dead = t.GetProperty("IsDead");
            return Bound;
        }
        public bool Read(out float value, out float max, out bool isDead)
        {
            value = 0; max = 1; isDead = false;
            if (!Bound) return false;
            try
            {
                value = Convert.ToSingle(current.GetValue(source, null));
                max = Mathf.Max(1, Convert.ToSingle(maximum.GetValue(source, null)));
                isDead = value <= 0 || (dead != null && Convert.ToBoolean(dead.GetValue(source, null)));
                return true;
            }
            catch (Exception) { return false; }
        }
        public void SubscribeDeath(Action handler)
        {
            if (source == null) return;
            EventInfo evt = source.GetType().GetEvent("OnDeath");
            if (evt != null && evt.EventHandlerType == typeof(Action)) evt.AddEventHandler(source, handler);
        }
        public void UnsubscribeDeath(Action handler)
        {
            if (source == null) return;
            EventInfo evt = source.GetType().GetEvent("OnDeath");
            if (evt != null && evt.EventHandlerType == typeof(Action)) evt.RemoveEventHandler(source, handler);
        }
        public static MonoBehaviour Find(GameObject root)
        {
            if (root == null) return null;
            foreach (MonoBehaviour b in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (b == null) continue;
                Type t = b.GetType();
                if (t.GetProperty("CurrentHealth") != null && t.GetProperty("MaxHealth") != null) return b;
            }
            return null;
        }
    }
}
