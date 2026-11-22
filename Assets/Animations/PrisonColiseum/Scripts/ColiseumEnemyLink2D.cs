using UnityEngine;

// Added only to the arena's private scene templates, never the original prefab.
[RequireComponent(typeof(Health))]
public sealed class ColiseumEnemyLink2D : MonoBehaviour
{
    public PrisonColiseum2D arena;
    public GameObject soulPrefab;
    public bool dropsSoul;
    public SpriteRenderer mainSprite;
    private Health health;
    private bool dropped;
    private float deadFor;
    public bool IsAlive => health != null && !health.IsDead;
    private void Awake() { health = GetComponent<Health>(); }
    private void OnEnable() { if (health != null) health.OnDeath += Died; }
    private void OnDisable() { if (health != null) health.OnDeath -= Died; }
    private void Died()
    {
        if (dropped) return; dropped = true;
        if (dropsSoul && soulPrefab != null && arena != null && arena.AcceptDrops)
        {
            Vector3 point = transform.position + Vector3.up * .8f;
            var soul = Instantiate(soulPrefab, point, Quaternion.identity, arena.soulContainer);
            soul.SetActive(true);
            if (arena.visibility != null) arena.visibility.PrepareSoul(soul);
        }
    }
    private void Update()
    {
        if (health != null && health.IsDead)
        { deadFor += Time.deltaTime; if (deadFor >= 6f) Destroy(gameObject); }
    }
}
