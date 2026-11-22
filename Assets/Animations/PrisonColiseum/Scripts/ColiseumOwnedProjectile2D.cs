using UnityEngine;

public sealed class ColiseumOwnedProjectile2D : MonoBehaviour
{
    public PrisonColiseum2D arena;
    private void Awake()
    {
        if (arena == null || arena.projectileContainer == null) return;
        transform.SetParent(arena.projectileContainer, true);
        if (arena.visibility != null) arena.visibility.PrepareProjectile(gameObject);
        if (!arena.IsFighting) { gameObject.SetActive(false); Destroy(gameObject); }
    }
}
