using System.Reflection;
using UnityEngine;

namespace Echoes.GluttonyArena
{
    [DefaultExecutionOrder(100)]
    public sealed class ArenaLloronaAim2D : MonoBehaviour
    {
        public BossArenaController2D arena;
        public float attackRange = 14;
        public float windupSeconds = 0.85f;
        public float cooldownSeconds = 3.8f;
        public float minimumPlayerHeight = 0.65f;
        public string attackState = "Base Layer.Llorona_Attack";
        MonoBehaviour normalAI, knockable;
        Component waveTemplate;
        Transform waveOrigin;
        Rigidbody2D body;
        Collider2D bodyCollider;
        Animator animator;
        FieldInfo canAttack;
        bool priorCanAttack, aiming, released, warned;
        float nextAttack, started;
        Vector2 lockedAim;
        LineRenderer line;
        Material lineMaterial;
        readonly ArenaHealthReader health = new ArenaHealthReader();

        public void Configure(BossArenaController2D stage)
        {
            arena = stage; normalAI = ArenaReflection.Named(gameObject, "LloronaPatrol");
            knockable = ArenaReflection.Named(gameObject, "Knockable");
            body = GetComponent<Rigidbody2D>(); bodyCollider = ArenaReflection.BodyCollider(body);
            health.Bind(ArenaHealthReader.Find(gameObject));
            if (normalAI != null)
            {
                waveTemplate = ArenaReflection.Read<Component>(normalAI, "wavePrefab", null);
                waveOrigin = ArenaReflection.Read<Transform>(normalAI, "waveSpawn", null);
                animator = ArenaReflection.Read<Animator>(normalAI, "patrolAnimator", null);
                canAttack = ArenaReflection.Field(normalAI, "canAttack");
            }
            if (animator == null) animator = GetComponentInChildren<Animator>();
            nextAttack = Time.time + 1.2f;
            if (normalAI == null || waveTemplate == null || canAttack == null || canAttack.FieldType != typeof(bool))
            { Debug.LogWarning("Arena aim: this Llorona needs LloronaPatrol with wavePrefab/canAttack. Its normal AI is kept; configure that prefab to enable aimed attacks.", this); warned = true; }
        }
        void Update()
        {
            if (arena == null || arena.player == null || arena.Phase != BossArenaController2D.ArenaPhase.Wave ||
                normalAI == null || !normalAI.enabled || ArenaReflection.BoolProperty(knockable, "IsStunned") ||
                (health.Read(out _, out _, out bool dead) && dead)) { Cancel(); return; }
            if (Time.timeScale <= 0) return;
            if (aiming)
            {
                if (line != null) { line.SetPosition(0, Origin()); line.SetPosition(1, lockedAim); }
                float elapsed = Time.time - started;
                if (!released && elapsed >= windupSeconds)
                { released = true; Fire(); if (line != null) line.enabled = false; }
                if (elapsed >= windupSeconds + 0.45f) Cancel();
                return;
            }
            if (Time.time < nextAttack || warned || bodyCollider == null || animator == null || !animator.HasState(0, Animator.StringToHash(attackState))) return;
            Collider2D target = ArenaReflection.BodyCollider(arena.player);
            float feet = target != null ? target.bounds.min.y : arena.player.position.y;
            if (feet < bodyCollider.bounds.min.y + minimumPlayerHeight) return;
            if (Mathf.Abs(body.linearVelocity.y) > 0.8f) return;
            Vector2 aim = target != null ? (Vector2)target.bounds.center : arena.player.position;
            if (Vector2.Distance(Origin(), aim) > attackRange) return;
            object mode = ArenaReflection.Read<object>(normalAI, "mode", null);
            if (mode != null && mode.ToString() == "Attack") return;
            int mask = ArenaReflection.ObstacleMask(waveTemplate);
            foreach (RaycastHit2D hit in Physics2D.LinecastAll(Origin(), aim, mask))
                if (hit.collider != null && !hit.collider.isTrigger && !ArenaReflection.TemporaryPlatform(arena, hit.collider) &&
                    !hit.collider.transform.IsChildOf(transform) && hit.collider.attachedRigidbody != arena.player) return;
            aiming = true; released = false; lockedAim = aim; started = Time.time; nextAttack = Time.time + cooldownSeconds;
            priorCanAttack = (bool)canAttack.GetValue(normalAI); canAttack.SetValue(normalAI, false);
            normalAI.GetType().GetMethod("FacePlayer", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.Invoke(normalAI, null);
            animator.CrossFadeInFixedTime(attackState, 0.08f);
            ShowAimLine();
        }
        void FixedUpdate()
        {
            if (aiming && body != null && !ArenaReflection.BoolProperty(knockable, "IsStunned"))
                body.linearVelocity = new Vector2(0, body.linearVelocity.y);
        }
        Vector3 Origin() => waveOrigin != null ? waveOrigin.position : bodyCollider != null ? bodyCollider.bounds.center : transform.position + Vector3.up;
        void ShowAimLine()
        {
            if (line == null)
            {
                Shader shader = Shader.Find("Echoes/GluttonyArena/UnlitSprite"); if (shader == null) shader = Shader.Find("Sprites/Default");
                if (shader == null) return;
                var go = new GameObject("AimedWave_Warning"); go.transform.SetParent(transform, false);
                line = go.AddComponent<LineRenderer>(); line.useWorldSpace = true; line.positionCount = 2;
                line.startWidth = 0.035f; line.endWidth = 0.018f;
                line.startColor = line.endColor = new Color(0.9f, 0.65f, 0.30f, 0.55f);
                lineMaterial = new Material(shader); line.sharedMaterial = lineMaterial;
                SpriteRenderer sr = GetComponentInChildren<SpriteRenderer>();
                if (sr != null) { line.sortingLayerID = sr.sortingLayerID; line.sortingOrder = sr.sortingOrder + 2; }
            }
            line.enabled = true; line.SetPosition(0, Origin()); line.SetPosition(1, lockedAim);
        }
        void Fire()
        {
            if (waveTemplate == null) return;
            GameObject shot = Instantiate(waveTemplate.gameObject, Origin(), Quaternion.identity, arena.enemyContainer);
            shot.name = "Llorona_AimedWave_Arena";
            // Retain the prefab art; use exactly one movement/damage driver for this directed shot.
            foreach (MonoBehaviour b in shot.GetComponentsInChildren<MonoBehaviour>(true)) if (b != null) b.enabled = false;
            foreach (Collider2D col in shot.GetComponentsInChildren<Collider2D>(true)) col.enabled = false;
            foreach (Rigidbody2D rb in shot.GetComponentsInChildren<Rigidbody2D>(true)) rb.simulated = false;
            shot.AddComponent<ArenaAimedWave2D>().Configure(waveTemplate, arena, transform, lockedAim);
            shot.SetActive(true);
        }
        void Cancel()
        {
            if (aiming && normalAI != null && canAttack != null) canAttack.SetValue(normalAI, priorCanAttack);
            aiming = false; if (line != null) line.enabled = false;
        }
        void OnDisable() { Cancel(); }
        void OnDestroy() { if (lineMaterial != null) Destroy(lineMaterial); }
    }
}
