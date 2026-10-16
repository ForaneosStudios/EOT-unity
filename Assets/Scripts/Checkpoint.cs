using System;
using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class Checkpoint : MonoBehaviour
{
    [SerializeField] private LayerMask playerLayers;
    [SerializeField] private Transform respawnPoint;

    [Header("Feedback")]
    [SerializeField] private SpriteRenderer flagRenderer;
    [SerializeField] private Color inactiveColor = Color.gray;
    [SerializeField] private Color activeColor = Color.cyan;

    public event Action OnActivated;
    public bool IsActivated { get; private set; }

    private void Awake()
    {
        if (playerLayers.value == 0)
        {
            Debug.LogError($"{name}: Checkpoint has no Player Layers assigned.", this);
        }

        if (flagRenderer != null)
        {
            flagRenderer.color = inactiveColor;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        // Each checkpoint activates only once
        if (IsActivated)
        {
            return;
        }

        if ((playerLayers.value & (1 << other.gameObject.layer)) == 0)
        {
            return;
        }

        PlayerRespawn playerRespawn = other.GetComponentInParent<PlayerRespawn>();
        if (playerRespawn == null)
        {
            return;
        }

        Vector2 position = respawnPoint != null ? respawnPoint.position : transform.position;
        playerRespawn.SetCheckpoint(position);

        IsActivated = true;

        if (flagRenderer != null)
        {
            flagRenderer.color = activeColor;
        }

        Debug.Log($"Checkpoint activated: {name}");
        OnActivated?.Invoke();
    }
}