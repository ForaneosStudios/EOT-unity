using UnityEngine;
using Echoes.GluttonyArena;
namespace Echoes.GluttonyBossCombat
{
    public sealed class GluttonyAcid2D : MonoBehaviour
    {
        GluttonyBoss2D boss;
        SpriteRenderer visual;
        Vector2 direction;
        float born;
        bool consumed;
        public void Configure(GluttonyBoss2D owner, Vector2 target)
        {
            boss = owner; born = Time.time; direction = (target - (Vector2)transform.position).normalized;
            if (direction.sqrMagnitude < 0.01f) direction = Vector2.left;
            visual = gameObject.AddComponent<SpriteRenderer>();
            visual.sharedMaterial = boss.effectsMaterial; visual.sortingLayerID = boss.visual.sortingLayerID; visual.sortingOrder = boss.visual.sortingOrder + 3;
            transform.localScale = Vector3.one * 1.3f;
            transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            ShowFrame();
        }
        void Update()
        {
            if (boss == null || !boss.isActiveAndEnabled || !boss.Fighting || Time.time - born > 5) { Destroy(gameObject); return; }
            ShowFrame();
        }
        void ShowFrame() { if (boss.acidFrames != null && boss.acidFrames.Length > 0) visual.sprite = boss.acidFrames[Mathf.FloorToInt((Time.time - born) * 12.5f) % boss.acidFrames.Length]; }
        void FixedUpdate()
        {
            if (consumed || boss == null || !boss.isActiveAndEnabled || !boss.Fighting) { Destroy(gameObject); return; }
            float distance = boss.acidSpeed * Time.fixedDeltaTime;
            float closest = float.PositiveInfinity; bool blocked = false, hitPlayer = false;
            foreach (RaycastHit2D hit in Physics2D.CircleCastAll(transform.position, 0.25f, direction, distance))
            {
                Collider2D col = hit.collider;
                if (col == null || col.isTrigger || col.transform.IsChildOf(boss.transform) || ArenaReflection.TemporaryPlatform(boss.arena, col)) continue;
                bool isPlayer = GluttonyDamage.IsPlayerBody(col, boss.player);
                if (isPlayer && ArenaReflection.BoolProperty(ArenaReflection.Named(boss.player.gameObject, "PlayerDash"), "IsDashing")) continue;
                if (!isPlayer && (boss.groundLayers.value & 1 << col.gameObject.layer) == 0) continue;
                if (hit.distance < closest) { closest = hit.distance; blocked = true; hitPlayer = isPlayer; }
            }
            if (blocked)
            {
                consumed = true; transform.position += (Vector3)(direction * closest);
                if (hitPlayer) GluttonyDamage.Apply(boss.player, boss.damage);
                GluttonyFrameFX.Spawn(boss.acidImpactFrames, transform.position, 15, Vector3.one * 1.5f, visual, boss.effectsMaterial, boss.acidImpact, boss.volume);
                Destroy(gameObject); return;
            }
            transform.position += (Vector3)(direction * distance);
        }
    }
}
