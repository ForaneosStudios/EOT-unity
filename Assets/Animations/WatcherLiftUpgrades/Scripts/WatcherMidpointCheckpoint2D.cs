using UnityEngine;

// Preserves a saved checkpoint inside this corridor when the watcher restarts.
[DisallowMultipleComponent]
public sealed class WatcherMidpointCheckpoint2D : MonoBehaviour
{
    public InfernalGazeZone2D zone;
    public SaveAltar altar;
    private bool previousEntranceCheckpoint, subscribed;
    private void OnEnable()
    {
        if (zone == null) zone = GetComponent<InfernalGazeZone2D>();
        if (zone == null) return;
        previousEntranceCheckpoint = zone.saveEntranceCheckpoint;
        zone.saveEntranceCheckpoint = false;
        zone.onEntered.AddListener(Entered); subscribed = true;
    }
    private void Entered()
    {
        if (!previousEntranceCheckpoint || zone == null || zone.player == null || zone.entranceSpawn == null) return;
        var respawn = zone.player.GetComponent<PlayerRespawn>();
        if (respawn == null) return;
        Vector3 checkpoint = zone.transform.InverseTransformPoint(respawn.CurrentRespawnPosition);
        bool savedInside = checkpoint.x >= zone.safeEntranceLength && checkpoint.x <= zone.length
            && checkpoint.y > -6f && checkpoint.y < 28f;
        if (!savedInside) respawn.SetCheckpoint(zone.entranceSpawn.position);
    }
    private void OnDisable()
    {
        if (!subscribed || zone == null) return;
        zone.onEntered.RemoveListener(Entered);
        zone.saveEntranceCheckpoint = previousEntranceCheckpoint; subscribed = false;
    }
}
