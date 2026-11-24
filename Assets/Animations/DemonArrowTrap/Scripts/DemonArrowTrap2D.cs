using System.Collections.Generic;
using UnityEngine;

public sealed class DemonArrowTrap2D : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private DemonArrowProjectile2D projectileTemplate;
    [SerializeField] private Rigidbody2D player;
    [SerializeField] private Health playerHealth;

    [Header("Firing pattern")]
    [SerializeField] private bool firingEnabled = true;
    [SerializeField, Min(0f)] private float startDelay = 1.2f;
    [Tooltip("Wait after the final arrow in each burst.")]
    [SerializeField, Min(0.1f)] private float burstPause = 2f;
    [SerializeField, Range(1, 12)] private int arrowsPerBurst = 3;
    [SerializeField, Min(0.05f)] private float shotSpacing = 0.25f;

    [Header("Arrows")]
    [SerializeField, Min(0.1f)] private float arrowSpeed = 9f;
    [SerializeField, Min(0.1f)] private float arrowLifetime = 4f;
    [SerializeField, Min(1)] private int damage = 1;
    [SerializeField] private bool damageEnabled = true;
    [Tooltip("Include the solid Player collider's layer and the floor/wall layers. Trigger colliders are ignored.")]
    [SerializeField] private LayerMask collisionLayers = ~0;
    [SerializeField, Range(1, 64)] private int maxActiveArrows = 24;

    [Header("Arrow Visibility")]
    [SerializeField, Min(.2f)] private float arrowVisualHeight = 1.5f;
    [SerializeField] private Material arrowUnlitMaterial;
    [SerializeField] private Color arrowTint = new Color(1f, .85f, .66f, 1f);

    [Header("Optional warning light")]
    [SerializeField] private SpriteRenderer launcherRenderer;
    [SerializeField] private Color idleColor = Color.white;
    [SerializeField] private Color warningColor = new Color(1f, 0.42f, 0.35f);
    [SerializeField, Min(0f)] private float warningTime = 0.35f;

    private readonly List<DemonArrowProjectile2D> arrows = new List<DemonArrowProjectile2D>();
    private float nextShotAt;
    private int burstRemaining;
    private bool wasFiring;
    private bool ready;

    private void Awake()
    {
        if (spawnPoint == null || projectileTemplate == null)
        {
            Debug.LogError("DemonArrowTrap2D: assign Spawn Point and Projectile Template.", this);
            return;
        }
        if (projectileTemplate.gameObject.activeSelf)
        {
            Debug.LogError("DemonArrowTrap2D: ProjectileTemplate must stay inactive. Use the Tools setup.", this);
            return;
        }
        if (playerHealth == null && player != null)
            playerHealth = player.GetComponentInParent<Health>();
        if (damageEnabled && (player == null || playerHealth == null))
            Debug.LogWarning("DemonArrowTrap2D: assign Player and Player Health for damage. Visual firing still works.", this);
        ready = true;
    }

    private void OnEnable()
    {
        nextShotAt = Time.time + startDelay;
        burstRemaining = 0;
        wasFiring = firingEnabled;
    }

    private void Update()
    {
        if (!ready || Time.timeScale <= 0f) return;
        if (!firingEnabled)
        {
            wasFiring = false;
            if (launcherRenderer != null) launcherRenderer.color = idleColor;
            return;
        }
        if (!wasFiring)
        {
            nextShotAt = Time.time + startDelay;
            burstRemaining = 0;
            wasFiring = true;
        }
        if (launcherRenderer != null)
            launcherRenderer.color = nextShotAt - Time.time <= warningTime ? warningColor : idleColor;
        if (Time.time < nextShotAt) return;

        if (burstRemaining <= 0) burstRemaining = arrowsPerBurst;
        FireArrow();
        burstRemaining--;
        nextShotAt = Time.time + (burstRemaining > 0 ? shotSpacing : burstPause);
    }

    private void FireArrow()
    {
        arrows.RemoveAll(arrow => arrow == null);
        if (arrows.Count >= maxActiveArrows) return;
        DemonArrowProjectile2D arrow = Instantiate(projectileTemplate, spawnPoint.position, Quaternion.identity);
        arrow.name = "DemonArrow_Runtime";
        arrows.Add(arrow);
        arrow.SetPresentation(arrowVisualHeight, arrowTint, arrowUnlitMaterial);
        arrow.Launch(player, playerHealth, damage, arrowSpeed, arrowLifetime, collisionLayers, damageEnabled);
    }

    public void SetFiring(bool enabled) { firingEnabled = enabled; }

    private void OnDisable()
    {
        foreach (DemonArrowProjectile2D arrow in arrows)
            if (arrow != null) Destroy(arrow.gameObject);
        arrows.Clear();
        if (launcherRenderer != null) launcherRenderer.color = idleColor;
    }

    private void OnDrawGizmosSelected()
    {
        if (spawnPoint == null) return;
        Gizmos.color = new Color(1f, 0.2f, 0.12f);
        Vector3 end = spawnPoint.position + Vector3.down * arrowSpeed * arrowLifetime;
        Gizmos.DrawLine(spawnPoint.position, end);
        Gizmos.DrawWireSphere(spawnPoint.position, 0.1f);
        Gizmos.DrawLine(end, end + new Vector3(-0.2f, 0.35f, 0));
        Gizmos.DrawLine(end, end + new Vector3(0.2f, 0.35f, 0));
    }
}
