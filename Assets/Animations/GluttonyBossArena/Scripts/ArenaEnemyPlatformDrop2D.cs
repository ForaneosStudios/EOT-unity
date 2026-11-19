using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Echoes.GluttonyArena
{
    [DefaultExecutionOrder(-200)]
    public sealed class ArenaEnemyPlatformDrop2D : MonoBehaviour
    {
        public BossArenaController2D arena;
        public Rigidbody2D player;
        [Min(0)] public float descentDelay = 1;
        public float minimumHeightDifference = 0.65f;
        Rigidbody2D body;
        Collider2D bodyCollider;
        Collider2D[] ownColliders;
        readonly List<Collider2D> decks = new List<Collider2D>();
        readonly List<Pair> ignored = new List<Pair>();
        readonly List<MaskBinding> masks = new List<MaskBinding>();
        readonly ArenaHealthReader health = new ArenaHealthReader();
        float belowTime;
        int platformLayer;
        sealed class Pair { public Collider2D own, deck; public bool original; public float until; }
        sealed class MaskBinding { public MonoBehaviour script; public FieldInfo field; public int original; public bool layerMask; }

        public void Configure(BossArenaController2D owner)
        {
            arena = owner; player = owner.player;
            body = GetComponent<Rigidbody2D>(); bodyCollider = ArenaReflection.BodyCollider(body);
            ownColliders = GetComponentsInChildren<Collider2D>(true);
            health.Bind(ArenaHealthReader.Find(gameObject));
            platformLayer = LayerMask.NameToLayer("ArenaPlatforms");
            if (owner.platformSet != null && owner.platformSet.platforms != null)
            {
                foreach (Transform p in owner.platformSet.platforms)
                    if (p != null) decks.AddRange(p.GetComponentsInChildren<Collider2D>(true));
                owner.platformSet.onActivated.AddListener(ActivationGrace);
            }
            foreach (MonoBehaviour script in GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (script == null || (script.GetType().Name != "EnemyPatrol" && script.GetType().Name != "LloronaPatrol")) continue;
                foreach (string name in new[] { "groundLayer", "groundLayers" })
                {
                    FieldInfo field = ArenaReflection.Field(script, name);
                    if (field == null) continue;
                    if (field.FieldType == typeof(LayerMask)) masks.Add(new MaskBinding { script = script, field = field, original = ((LayerMask)field.GetValue(script)).value, layerMask = true });
                    else if (field.FieldType == typeof(int)) masks.Add(new MaskBinding { script = script, field = field, original = (int)field.GetValue(script) });
                }
            }
            ApplyMasks(false);
            if (owner.platformSet != null && owner.platformSet.IsActive) ActivationGrace();
        }
        void ActivationGrace()
        {
            // Runs immediately after decks are enabled, before the next physics step: no upward push into enemies standing underneath.
            foreach (Collider2D deck in decks) IgnoreDeck(deck, 0.6f);
        }
        void FixedUpdate()
        {
            UpdateIgnoredPairs();
            if (body == null || bodyCollider == null || player == null || arena == null) return;
            KeepPassageUnderDecksClear();
            Collider2D support = SupportingDeck();
            ApplyMasks(support != null);
            if (arena.Phase != BossArenaController2D.ArenaPhase.Wave ||
                (health.Read(out _, out _, out bool dead) && dead)) { belowTime = 0; return; }
            Collider2D target = ArenaReflection.BodyCollider(player);
            float playerFeet = target != null ? target.bounds.min.y : player.position.y;
            if (support == null || playerFeet >= bodyCollider.bounds.min.y - minimumHeightDifference)
            { belowTime = 0; return; }
            belowTime += Time.fixedDeltaTime;
            if (belowTime < descentDelay) return;
            IgnoreDeck(support, 0.35f); belowTime = 0;
            body.linearVelocity = new Vector2(body.linearVelocity.x, Mathf.Min(-2.5f, body.linearVelocity.y));
            ApplyMasks(false);
        }
        Collider2D SupportingDeck()
        {
            if (Mathf.Abs(body.linearVelocity.y) > 0.8f) return null;
            foreach (Collider2D deck in decks)
            {
                if (deck == null || !deck.enabled || !deck.gameObject.activeInHierarchy) continue;
                bool ownedIgnore = ignored.Exists(pair => pair.deck == deck && pair.own == bodyCollider);
                if (!ownedIgnore && Mathf.Abs(bodyCollider.bounds.min.y - deck.bounds.max.y) < 0.20f && bodyCollider.IsTouching(deck)) return deck;
            }
            return null;
        }
        void KeepPassageUnderDecksClear()
        {
            Bounds b = bodyCollider.bounds;
            float margin = 0.3f + Mathf.Abs(body.linearVelocity.x) * Time.fixedDeltaTime;
            foreach (Collider2D deck in decks)
            {
                if (deck == null || !deck.enabled || !deck.gameObject.activeInHierarchy) continue;
                Bounds d = deck.bounds;
                if (b.max.x + margin >= d.min.x && b.min.x - margin <= d.max.x &&
                    b.min.y < d.max.y - 0.1f && b.max.y > d.min.y - 0.05f) IgnoreDeck(deck, 0.2f);
            }
        }
        void IgnoreDeck(Collider2D deck, float seconds)
        {
            if (deck == null || !deck.enabled || !deck.gameObject.activeInHierarchy || ownColliders == null) return;
            foreach (Collider2D own in ownColliders)
            {
                if (own == null || own.isTrigger || own.attachedRigidbody != body || !own.enabled || !own.gameObject.activeInHierarchy) continue;
                Pair pair = ignored.Find(p => p.own == own && p.deck == deck);
                if (pair != null) { pair.until = Mathf.Max(pair.until, Time.time + seconds); continue; }
                pair = new Pair { own = own, deck = deck, original = Physics2D.GetIgnoreCollision(own, deck), until = Time.time + seconds };
                ignored.Add(pair); Physics2D.IgnoreCollision(own, deck, true);
            }
        }
        void UpdateIgnoredPairs()
        {
            for (int i = ignored.Count - 1; i >= 0; i--)
            {
                Pair p = ignored[i];
                if (p.own == null || p.deck == null || !p.own.enabled || !p.deck.enabled || !p.own.gameObject.activeInHierarchy || !p.deck.gameObject.activeInHierarchy)
                { ignored.RemoveAt(i); continue; }
                Bounds a = p.own.bounds, b = p.deck.bounds;
                bool clear = a.max.x < b.min.x - 0.05f || a.min.x > b.max.x + 0.05f || a.max.y < b.min.y - 0.05f || a.min.y > b.max.y + 0.05f;
                if (Time.time < p.until || !clear) continue;
                Physics2D.IgnoreCollision(p.own, p.deck, p.original); ignored.RemoveAt(i);
            }
        }
        void ApplyMasks(bool standingOnDeck)
        {
            if (platformLayer < 0) return;
            int bit = 1 << platformLayer;
            foreach (MaskBinding m in masks)
            {
                if (m.script == null) continue;
                int value = standingOnDeck ? m.original | bit : m.original & ~bit;
                if (m.layerMask) m.field.SetValue(m.script, (LayerMask)value); else m.field.SetValue(m.script, value);
            }
        }
        void OnDisable()
        {
            if (arena != null && arena.platformSet != null) arena.platformSet.onActivated.RemoveListener(ActivationGrace);
            foreach (Pair p in ignored)
                if (p.own != null && p.deck != null && p.own.enabled && p.deck.enabled && p.own.gameObject.activeInHierarchy && p.deck.gameObject.activeInHierarchy)
                    Physics2D.IgnoreCollision(p.own, p.deck, p.original);
            ignored.Clear();
            foreach (MaskBinding m in masks) if (m.script != null)
            { if (m.layerMask) m.field.SetValue(m.script, (LayerMask)m.original); else m.field.SetValue(m.script, m.original); }
        }
    }
}
