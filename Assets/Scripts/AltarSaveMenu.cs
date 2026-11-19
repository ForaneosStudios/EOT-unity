using System;
using UnityEngine;
using UnityEngine.SceneManagement;

[DisallowMultipleComponent]
public sealed class AltarSaveMenu : MonoBehaviour
{
    public void ContinueFromAltar()
    {
        AltarSave.Load();
    }
}

internal static class AltarSave
{
    private const string SaveKey = "EchoesOfTheThrone.AltarSave.v1";

    [Serializable]
    private sealed class SaveData
    {
        public string scenePath;
        public Vector2 position;
        public bool doubleJumpUnlocked;
    }

    private static SaveData pending;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetPendingLoad()
    {
        pending = null;
        SceneManager.sceneLoaded -= RestorePlayer;
    }

    internal static bool TryWrite(string scenePath, Vector2 position, bool doubleJumpUnlocked)
    {
        if (string.IsNullOrEmpty(scenePath) || SceneUtility.GetBuildIndexByScenePath(scenePath) < 0)
        {
            Debug.LogWarning("SaveAltar: agrega la escena del altar a Build Profiles > Scene List.");
            return false;
        }

        var data = new SaveData
        {
            scenePath = scenePath,
            position = position,
            doubleJumpUnlocked = doubleJumpUnlocked
        };

        try
        {
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(data));
            PlayerPrefs.Save();
            return true;
        }
        catch (PlayerPrefsException exception)
        {
            Debug.LogWarning($"SaveAltar: {exception.Message}");
            return false;
        }
    }

    internal static void Load()
    {
        if (pending != null)
            return;

        string json = PlayerPrefs.GetString(SaveKey, string.Empty);
        if (string.IsNullOrEmpty(json))
        {
            Debug.LogWarning("SaveAltar: todavía no hay una partida guardada.");
            return;
        }

        SaveData data;
        try
        {
            data = JsonUtility.FromJson<SaveData>(json);
        }
        catch (ArgumentException exception)
        {
            Debug.LogWarning($"SaveAltar: {exception.Message}");
            return;
        }

        int sceneIndex = data != null && !string.IsNullOrEmpty(data.scenePath)
            ? SceneUtility.GetBuildIndexByScenePath(data.scenePath) : -1;
        if (sceneIndex < 0)
        {
            Debug.LogWarning("SaveAltar: la escena guardada no está en Build Profiles > Scene List.");
            return;
        }

        pending = data;
        SceneManager.sceneLoaded += RestorePlayer;
        SceneManager.LoadScene(sceneIndex, LoadSceneMode.Single);
    }

    private static void RestorePlayer(Scene scene, LoadSceneMode mode)
    {
        if (pending == null || scene.path != pending.scenePath)
            return;

        SaveData data = pending;
        ResetPendingLoad();

        var player = UnityEngine.Object.FindFirstObjectByType<PlayerRespawn>();
        if (player == null)
        {
            Debug.LogWarning("SaveAltar: la escena guardada no tiene un PlayerRespawn activo.");
            return;
        }

        player.SetCheckpoint(data.position);
        Vector3 position = player.transform.position;
        player.transform.position = new Vector3(data.position.x, data.position.y, position.z);
        if (player.TryGetComponent(out Rigidbody2D body))
        {
            body.position = data.position;
            body.linearVelocity = Vector2.zero;
        }

        if (data.doubleJumpUnlocked && player.TryGetComponent(out PlayerMovement movement))
            movement.UnlockDoubleJump();
    }
}
