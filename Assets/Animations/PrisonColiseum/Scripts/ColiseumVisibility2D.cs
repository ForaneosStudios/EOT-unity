using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Scope visual overrides to this room. The shared Player is restored on exit.
public sealed class ColiseumVisibility2D : MonoBehaviour
{
    public PrisonColiseum2D arena;
    public Material unlitMaterial;
    public int sortingLayerID;
    public int actorOrder = 20;
    public bool useUnlitSprites = true;
    private sealed class SavedSprite
    { public SpriteRenderer renderer; public Material[] materials; public int layer, order; public ColiseumSpriteMaterial2D isolated; }
    private sealed class SavedGroup
    { public SortingGroup group; public int layer, order; }
    private readonly List<SavedSprite> playerSprites = new List<SavedSprite>();
    private readonly List<SavedGroup> playerGroups = new List<SavedGroup>();
    private bool applied;
    private void LateUpdate()
    {
        if (arena == null || arena.player == null) return;
        Vector3 p = arena.transform.InverseTransformPoint(arena.player.position);
        bool inside = p.x >= 0f && p.x <= arena.roomLength && p.y > -8f && p.y < 30f;
        if (inside && !applied) ApplyPlayer();
        else if (!inside && applied) RestorePlayer();
    }
    private void ApplyPlayer()
    {
        applied = true;
        foreach (var r in arena.player.GetComponentsInChildren<SpriteRenderer>(true))
        {
            var saved = new SavedSprite { renderer = r, materials = r.sharedMaterials, layer = r.sortingLayerID, order = r.sortingOrder };
            playerSprites.Add(saved);
            SetSprite(r);
            var animator = arena.playerLock != null ? arena.playerLock.animator : null;
            var main = animator != null ? animator.GetComponent<SpriteRenderer>() : null;
            if (r == main && useUnlitSprites && unlitMaterial != null) saved.isolated = ColiseumSpriteMaterial2D.Bind(r, unlitMaterial);
        }
        foreach (var g in arena.player.GetComponentsInChildren<SortingGroup>(true))
        {
            playerGroups.Add(new SavedGroup { group = g, layer = g.sortingLayerID, order = g.sortingOrder });
            g.sortingLayerID = sortingLayerID; g.sortingOrder = actorOrder + Mathf.Clamp(g.sortingOrder, -5, 15);
        }
    }
    private void SetSprite(SpriteRenderer r)
    {
        r.sortingLayerID = sortingLayerID; r.sortingOrder = actorOrder + Mathf.Clamp(r.sortingOrder, -5, 15);

    }
    public void PrepareEnemy(GameObject enemy)
    {
        foreach (var r in enemy.GetComponentsInChildren<SpriteRenderer>(true)) SetSprite(r);
        foreach (var g in enemy.GetComponentsInChildren<SortingGroup>(true))
        { g.sortingLayerID = sortingLayerID; g.sortingOrder = actorOrder; }
        var link = enemy.GetComponent<ColiseumEnemyLink2D>();
        if (link != null && link.mainSprite != null)
        {
            link.mainSprite.drawMode = SpriteDrawMode.Simple;
            if (useUnlitSprites && unlitMaterial != null) ColiseumSpriteMaterial2D.Bind(link.mainSprite, unlitMaterial);
            link.mainSprite.enabled = true; link.mainSprite.forceRenderingOff = false;
            if (link.mainSprite.color.a < .01f) { Color color = link.mainSprite.color; color.a = 1f; link.mainSprite.color = color; }
            Transform visual = link.mainSprite.transform;
            while (visual != null && visual != enemy.transform.parent)
            { visual.gameObject.SetActive(true); visual = visual.parent; }
        }
        var body = enemy.GetComponent<Rigidbody2D>(); if (body != null) body.simulated = true;
        var capsule = enemy.GetComponent<CapsuleCollider2D>(); if (capsule != null) capsule.enabled = true;
        // A one-way effector alone does not remove overlap with a tall enemy.
        // Ignore only these platform/enemy pairs; floor and gates still collide.
        if (arena != null)
        {
            var route = arena.transform.Find("12_EscapePlatforms");
            if (route != null)
                foreach (var platform in route.GetComponentsInChildren<Collider2D>(true))
                    foreach (var enemyCollider in enemy.GetComponentsInChildren<Collider2D>(true))
                        if (platform.enabled && platform.gameObject.activeInHierarchy && enemyCollider.enabled && enemyCollider.gameObject.activeInHierarchy)
                            Physics2D.IgnoreCollision(platform, enemyCollider, true);
        }
        // Keep enemy SFX audible even when the old camera's listener is confined elsewhere.
        foreach (var source in enemy.GetComponentsInChildren<AudioSource>(true)) source.spatialBlend = 0f;
    }
    public void PrepareProjectile(GameObject projectile)
    {
        foreach (var r in projectile.GetComponentsInChildren<SpriteRenderer>(true))
        { SetSprite(r); r.sortingOrder = actorOrder + 10; if (r.transform == projectile.transform) { r.drawMode = SpriteDrawMode.Simple; if (useUnlitSprites && unlitMaterial != null) ColiseumSpriteMaterial2D.Bind(r, unlitMaterial); } }
    }
    public void PrepareSoul(GameObject soul)
    {
        var main = soul.GetComponent<SpriteRenderer>(); if (main == null) main = soul.GetComponentInChildren<SpriteRenderer>(true);
        if (main != null) { main.drawMode = SpriteDrawMode.Simple; if (useUnlitSprites && unlitMaterial != null) ColiseumSpriteMaterial2D.Bind(main, unlitMaterial); }
        foreach (var r in soul.GetComponentsInChildren<SpriteRenderer>(true))
        { SetSprite(r); r.sortingOrder = actorOrder + 12; }
    }
    private void RestorePlayer()
    {
        foreach (var s in playerSprites) if (s.renderer != null)
        { if (s.isolated != null) s.isolated.enabled = false; s.renderer.sharedMaterials = s.materials; s.renderer.sortingLayerID = s.layer; s.renderer.sortingOrder = s.order; }
        foreach (var s in playerGroups) if (s.group != null)
        { s.group.sortingLayerID = s.layer; s.group.sortingOrder = s.order; }
        playerSprites.Clear(); playerGroups.Clear(); applied = false;
    }
    private void OnDisable() { RestorePlayer(); }
}
