using System;
using UnityEngine;

namespace Echoes.GluttonyArena
{
    public sealed class ArenaAimedWave2D : MonoBehaviour
    {
        BossArenaController2D arena;
        Rigidbody2D target;
        Transform owner;
        readonly ArenaHealthReader ownerHealth = new ArenaHealthReader();
        SpriteRenderer visual;
        Sprite[] frames;
        Vector2 direction;
        float born, speed, lifetime, radius, fps, paralysisChance, paralysisDuration;
        int damage, obstacleMask;
        bool dodgeDuringDash, configured, consumed;

        public void Configure(Component template, BossArenaController2D stage, Transform source, Vector2 aim)
        {
            arena = stage; target = stage.player; owner = source;
            ownerHealth.Bind(source != null ? ArenaHealthReader.Find(source.gameObject) : null);
            visual = GetComponentInChildren<SpriteRenderer>();
            frames = ArenaReflection.Read<Sprite[]>(template, "frames", null);
            speed = Mathf.Max(0.1f, ArenaReflection.Read(template, "speed", 7f));
            fps = Mathf.Max(1, ArenaReflection.Read(template, "framesPerSecond", 20f));
            radius = Mathf.Max(0.05f, ArenaReflection.Read(template, "hitRadius", 0.4f));
            damage = Mathf.Max(1, ArenaReflection.Read(template, "damage", 1));
            paralysisChance = ArenaReflection.Read(template, "paralysisChance", 0.35f);
            paralysisDuration = ArenaReflection.Read(template, "paralysisDuration", 0.65f);
            dodgeDuringDash = ArenaReflection.Read(template, "dodgeDuringDash", true);
            obstacleMask = ArenaReflection.ObstacleMask(template);
            Vector2 delta = aim - (Vector2)transform.position;
            direction = delta.sqrMagnitude > 0.01f ? delta.normalized : Vector2.left;
            lifetime = Mathf.Max(ArenaReflection.Read(template, "lifetime", 0.8f), delta.magnitude / speed + 0.3f);
            Vector3 scale = transform.localScale; scale.x = Mathf.Abs(scale.x); transform.localScale = scale;
            transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            born = Time.time; configured = true;
        }
        void Update()
        {
            if (!configured || consumed) return;
            if (owner == null || (ownerHealth.Read(out _, out _, out bool ownerDead) && ownerDead))
            { consumed = true; Destroy(gameObject); return; }
            if (arena == null || arena.Phase != BossArenaController2D.ArenaPhase.Wave || Time.time - born >= lifetime)
            { consumed = true; Destroy(gameObject); return; }
            // Repeats the existing wave sprites instead of leaving an invisible final frame during a long aimed flight.
            if (visual != null && frames != null && frames.Length > 0)
                visual.sprite = frames[Mathf.FloorToInt((Time.time - born) * fps) % frames.Length];
        }
        void FixedUpdate()
        {
            if (!configured || consumed) return;
            if (owner == null || (ownerHealth.Read(out _, out _, out bool ownerDead) && ownerDead))
            { consumed = true; Destroy(gameObject); return; }
            if (arena == null || arena.Phase != BossArenaController2D.ArenaPhase.Wave || target == null || Time.time - born >= lifetime ||
                (arena.finishWaveOnKillGoal && arena.WaveKills >= arena.killsToReturnBoss))
            { consumed = true; Destroy(gameObject); return; }
            float distance = speed * Time.fixedDeltaTime;
            RaycastHit2D[] hits = Physics2D.CircleCastAll(transform.position, radius, direction, distance, ~0);
            float nearest = float.PositiveInfinity;
            MonoBehaviour hitHealth = null;
            bool blocked = false;
            foreach (RaycastHit2D hit in hits)
            {
                Collider2D col = hit.collider;
                if (col == null || (owner != null && (col.transform == owner || col.transform.IsChildOf(owner))) ||
                    col.transform == transform || col.transform.IsChildOf(transform) || ArenaReflection.TemporaryPlatform(arena, col)) continue;
                bool isPlayer = col.attachedRigidbody == target || col.transform == target.transform || col.transform.IsChildOf(target.transform);
                if (isPlayer)
                {
                    if (col.isTrigger) continue;
                    if (dodgeDuringDash && ArenaReflection.BoolProperty(ArenaReflection.Named(target.gameObject, "PlayerDash"), "IsDashing")) continue;
                    MonoBehaviour health = ArenaReflection.HealthInParents(col.transform);
                    if (health == null || ArenaReflection.BoolProperty(health, "IsDead")) continue;
                    if (hit.distance < nearest) { nearest = hit.distance; hitHealth = health; blocked = true; }
                }
                else if (!col.isTrigger && (obstacleMask & (1 << col.gameObject.layer)) != 0 && hit.distance <= nearest)
                { nearest = hit.distance; hitHealth = null; blocked = true; }
            }
            if (blocked)
            {
                consumed = true;
                if (hitHealth != null) ApplyDamage(hitHealth);
                Destroy(gameObject); return;
            }
            transform.position += (Vector3)(direction * distance);
        }
        void ApplyDamage(MonoBehaviour health)
        {
            var method = health.GetType().GetMethod("TakeDamage", new[] { typeof(int) });
            if (method == null) return;
            object result = method.Invoke(health, new object[] { damage });
            bool applied = result is bool success && success;
            if (!applied || ArenaReflection.BoolProperty(health, "IsDead") || UnityEngine.Random.value >= paralysisChance) return;
            MonoBehaviour paralysis = ArenaReflection.Named(target.gameObject, "PlayerParalysis");
            paralysis?.GetType().GetMethod("Apply", new[] { typeof(float) })?.Invoke(paralysis, new object[] { paralysisDuration });
        }
    }
}
