using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider2D))]
public sealed class DashThoughtTrigger : MonoBehaviour
{
    [SerializeField] private GameObject thoughtPanel;

    private readonly HashSet<Collider2D> playerColliders = new HashSet<Collider2D>();

    private void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    private void Awake()
    {
        if (thoughtPanel == null || transform.IsChildOf(thoughtPanel.transform))
        {
            Debug.LogWarning("DashThoughtTrigger: asigna el panel visual en Thought Panel.", this);
            enabled = false;
            return;
        }

        SetPanelVisible(false);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!isActiveAndEnabled || other.isTrigger
            || other.GetComponentInParent<PlayerMovement>() == null)
            return;

        playerColliders.Add(other);
        SetPanelVisible(true);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (playerColliders.Remove(other) && playerColliders.Count == 0)
            SetPanelVisible(false);
    }

    private void LateUpdate()
    {
        if (playerColliders.Count == 0)
            return;

        playerColliders.RemoveWhere(collider => collider == null || !collider.isActiveAndEnabled);
        if (playerColliders.Count == 0)
            SetPanelVisible(false);
    }

    private void OnDisable()
    {
        playerColliders.Clear();
        if (thoughtPanel != null && !transform.IsChildOf(thoughtPanel.transform))
            SetPanelVisible(false);
    }

    private void SetPanelVisible(bool visible)
    {
        if (thoughtPanel != null && thoughtPanel.activeSelf != visible)
            thoughtPanel.SetActive(visible);
    }
}
