using System;
using System.Collections;
using Unity.Cinemachine;
using UnityEngine;

[RequireComponent(typeof(Health))]
[RequireComponent(typeof(Rigidbody2D))]
public class PlayerRespawn : MonoBehaviour
{
    [SerializeField] private Transform initialSpawnPoint;
    [SerializeField] private float respawnDelay = 1f;
    [SerializeField] private float respawnInvulnerability = 1.5f;
    [SerializeField] private Behaviour[] disableWhileDead;

    public event Action OnRespawned;
    public Vector2 CurrentRespawnPosition { get; private set; }

    private Health health;
    private Rigidbody2D rb;

    private void Awake()
    {
        health = GetComponent<Health>();
        rb = GetComponent<Rigidbody2D>();

        if (initialSpawnPoint != null)
        {
            CurrentRespawnPosition = initialSpawnPoint.position;
        }
        else
        {
            Debug.LogWarning($"{name}: PlayerRespawn has no Initial Spawn Point. Using the starting position.", this);
            CurrentRespawnPosition = transform.position;
        }
    }

    private void OnEnable()
    {
        health.OnDeath += HandleDeath;
    }

    private void OnDisable()
    {
        health.OnDeath -= HandleDeath;
    }

    // Called by Checkpoint when the player touches it
    public void SetCheckpoint(Vector2 position)
    {
        CurrentRespawnPosition = position;
    }

    private void HandleDeath()
    {
        SetComponentsEnabled(false);

        // Freeze the body so it doesn't keep falling or get pushed while dead
        rb.linearVelocity = Vector2.zero;
        rb.simulated = false;

        StartCoroutine(RespawnAfterDelay());
    }

    private IEnumerator RespawnAfterDelay()
    {
        yield return new WaitForSeconds(respawnDelay);

        Vector3 oldPosition = transform.position;
        Vector3 newPosition = CurrentRespawnPosition;

        rb.position = newPosition;
        transform.position = newPosition;
        rb.simulated = true;
        rb.linearVelocity = Vector2.zero;

        // Snap the camera to the new position instead of sliding across the level
        CinemachineCore.OnTargetObjectWarped(transform, newPosition - oldPosition);

        health.ResetHealth();
        health.SetInvulnerable(respawnInvulnerability);
        SetComponentsEnabled(true);

        OnRespawned?.Invoke();
    }

    private void SetComponentsEnabled(bool isEnabled)
    {
        foreach (Behaviour component in disableWhileDead)
        {
            if (component != null)
            {
                component.enabled = isEnabled;
            }
        }
    }
}