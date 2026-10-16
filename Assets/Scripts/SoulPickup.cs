using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class SoulPickup : MonoBehaviour
{
    [Header("Reward")]
    [SerializeField] private int soulAmount = 1;
    [SerializeField] private int healAmount = 1;

    [Header("Pickup")]
    [SerializeField] private LayerMask playerLayers;
    [SerializeField] private float pickupDelay = 0.3f;

    [Header("Feedback")]
    [SerializeField] private Transform visual;
    [SerializeField] private float bobHeight = 0.15f;
    [SerializeField] private float bobSpeed = 3f;
    [SerializeField] private GameObject collectEffect;

    private Collider2D pickupCollider;
    private bool isCollected;
    private float delayTimer;
    private Vector3 visualStartPosition;

    private void Awake()
    {
        pickupCollider = GetComponent<Collider2D>();
        delayTimer = pickupDelay;

        if (playerLayers.value == 0)
        {
            Debug.LogError($"{name}: SoulPickup has no Player Layers assigned.", this);
        }

        if (visual != null)
        {
            visualStartPosition = visual.localPosition;
        }
    }

    private void Update()
    {
        if (delayTimer > 0f)
        {
            delayTimer -= Time.deltaTime;
        }

        // Simple floating motion
        if (visual != null)
        {
            float offsetY = Mathf.Sin(Time.time * bobSpeed) * bobHeight;
            visual.localPosition = visualStartPosition + Vector3.up * offsetY;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        TryCollect(other);
    }

    // Covers the case where the player is already inside when the delay ends
    private void OnTriggerStay2D(Collider2D other)
    {
        TryCollect(other);
    }

    private void TryCollect(Collider2D other)
    {
        if (isCollected || delayTimer > 0f)
        {
            return;
        }

        if ((playerLayers.value & (1 << other.gameObject.layer)) == 0)
        {
            return;
        }

        PlayerSouls playerSouls = other.GetComponentInParent<PlayerSouls>();
        if (playerSouls == null)
        {
            return;
        }

        // Mark as collected first so it can never be counted twice
        isCollected = true;
        pickupCollider.enabled = false;

        playerSouls.AddSouls(soulAmount);

        if (healAmount > 0)
        {
            Health playerHealth = playerSouls.GetComponent<Health>();
            if (playerHealth != null)
            {
                playerHealth.Heal(healAmount);
            }
        }

        if (collectEffect != null)
        {
            Instantiate(collectEffect, transform.position, Quaternion.identity);
        }

        Destroy(gameObject);
    }
}