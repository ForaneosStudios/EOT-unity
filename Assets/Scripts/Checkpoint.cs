using UnityEngine;

[DisallowMultipleComponent]
public class Checkpoint : MonoBehaviour
{
    [SerializeField] private LayerMask playerLayers;
    [SerializeField] private Transform respawnPoint;
    [SerializeField] private SpriteRenderer flagRenderer;
    [SerializeField] private Color inactiveColor = Color.gray;
    [SerializeField] private Color activeColor = new Color(1f, 0.47f, 0f);

    public bool IsActivated { get; private set; }

    private void Awake()
    {
        if (flagRenderer != null)
            flagRenderer.color = inactiveColor;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        PlayerRespawn player = other.GetComponentInParent<PlayerRespawn>();
        if (player == null) return;

        int colliderLayer = 1 << other.gameObject.layer;
        int playerLayer = 1 << player.gameObject.layer;
        if ((playerLayers.value & (colliderLayer | playerLayer)) == 0)
            return;

        Health health = player.GetComponent<Health>();
        if (health != null && health.IsDead) return;

        Vector2 position = respawnPoint != null
            ? (Vector2)respawnPoint.position
            : (Vector2)transform.position;

        player.SetCheckpoint(position);
        IsActivated = true;

        if (flagRenderer != null)
            flagRenderer.color = activeColor;
    }
}

