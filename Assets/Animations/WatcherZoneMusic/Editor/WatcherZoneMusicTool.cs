using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class WatcherZoneMusicTool : EditorWindow
{
    private InfernalGazeZone2D watcher;
    private AudioClip clip;
    private AudioSource normalMusic;
    private float volume = .45f, fade = .8f;
    private bool queued;
    [MenuItem("Tools/Infernal Watcher/Zone Music")]
    public static void Open() { GetWindow<WatcherZoneMusicTool>("Watcher Zone Music"); }
    private void OnEnable()
    {
        var zones = new List<InfernalGazeZone2D>();
        for (int index = 0; index < SceneManager.sceneCount; index++)
        {
            Scene scene = SceneManager.GetSceneAt(index);
            if (!scene.isLoaded || EditorSceneManager.IsPreviewScene(scene)) continue;
            foreach (var root in scene.GetRootGameObjects()) zones.AddRange(root.GetComponentsInChildren<InfernalGazeZone2D>(true));
        }
        if (zones.Count == 1) watcher = zones[0];
        LoadExisting();
    }
    private void LoadExisting()
    {
        if (watcher == null) return;
        foreach (var music in watcher.GetComponentsInChildren<WatcherZoneMusic2D>(true))
        {
            if (music.watcher != watcher) continue;
            clip = music.zoneMusic; volume = music.musicVolume; fade = music.fadeSeconds;
            if (music.normalMusicSources != null && music.normalMusicSources.Length > 0) normalMusic = music.normalMusicSources[0];
            break;
        }
    }
    private void OnGUI()
    {
        using (new EditorGUI.DisabledScope(queued))
        {
            EditorGUILayout.HelpBox("Save the scene and exit Play Mode. Assign your Watcher song and the Audio Source that plays the normal level music. The normal song pauses during this corridor and resumes when you leave. Does not modify breathing-challenge or Watcher effects.", MessageType.Info);
            EditorGUI.BeginChangeCheck();
            watcher = (InfernalGazeZone2D)EditorGUILayout.ObjectField("Watcher Zone", watcher, typeof(InfernalGazeZone2D), true);
            if (EditorGUI.EndChangeCheck()) LoadExisting();
            clip = (AudioClip)EditorGUILayout.ObjectField("Watcher Music Clip", clip, typeof(AudioClip), false);
            normalMusic = (AudioSource)EditorGUILayout.ObjectField("Normal Music Audio Source", normalMusic, typeof(AudioSource), true);
            volume = EditorGUILayout.Slider("Watcher Music Volume", volume, 0f, 1f);
            fade = EditorGUILayout.Slider("Fade Seconds", fade, .1f, 3f);
            if (GUILayout.Button("INSTALL / UPDATE WATCHER MUSIC", GUILayout.Height(42)))
            {
                queued = true;
                EditorApplication.delayCall += () =>
                {
                    if (this == null) return;
                    try { Apply(); }
                    catch (Exception error) { Debug.LogException(error); Message("Could not finish. Check Console. Scene backups are in WatcherMusicBackups."); }
                    finally { queued = false; if (this != null) Repaint(); }
                };
            }
        }
    }
    private void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Message("Exit Play Mode first."); return; }
        if (watcher == null || !watcher.gameObject.scene.IsValid() || clip == null || normalMusic == null)
        { Message("Assign Watcher Zone, Watcher Music Clip and Normal Music Audio Source from your scene."); return; }
        Scene scene = watcher.gameObject.scene;
        if (normalMusic.gameObject.scene != scene) { Message("Normal music must belong to the Watcher's scene."); return; }
        if (scene.isDirty || string.IsNullOrEmpty(scene.path)) { Message("Save the scene with Ctrl+S first."); return; }
        if (watcher.player == null || watcher.playerHealth == null) { Message("Assign Player and Player Health on your Watcher zone."); return; }
        if (normalMusic == watcher.audioSource || normalMusic.GetComponent<WatcherZoneMusic2D>() != null)
        { Message("Use the NORMAL background music source, not Watcher effects or this zone's own music source."); return; }
        string backup = Path.Combine("WatcherMusicBackups", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"), scene.path);
        Directory.CreateDirectory(Path.GetDirectoryName(backup)); File.Copy(scene.path, backup, true);
        if (File.Exists(scene.path + ".meta")) File.Copy(scene.path + ".meta", backup + ".meta", true);
        WatcherZoneMusic2D target = null;
        foreach (var music in watcher.GetComponentsInChildren<WatcherZoneMusic2D>(true))
            if (music.watcher == watcher) { target = music; break; }
        if (target == null)
        {
            var musicObject = new GameObject("Watcher_Zone_Music");
            musicObject.transform.SetParent(watcher.transform, false);
            Undo.RegisterCreatedObjectUndo(musicObject, "Create Watcher Music");
            target = Undo.AddComponent<WatcherZoneMusic2D>(musicObject);
        }
        Undo.RecordObject(target, "Configure Watcher Music");
        target.watcher = watcher; target.zoneMusic = clip;
        target.musicVolume = volume; target.fadeSeconds = fade;
        // Preserve any extra music stems assigned manually in the Inspector.
        var backgrounds = new List<AudioSource> { normalMusic };
        if (target.normalMusicSources != null) foreach (var source in target.normalMusicSources)
            if (source != null && source != normalMusic && source != target.GetComponent<AudioSource>()) backgrounds.Add(source);
        target.normalMusicSources = backgrounds.ToArray();
        var voice = target.GetComponent<AudioSource>();
        Undo.RecordObject(voice, "Configure Zone Music Source");
        voice.playOnAwake = false; voice.loop = true; voice.spatialBlend = 0f;
        voice.clip = clip; voice.volume = volume; voice.outputAudioMixerGroup = normalMusic.outputAudioMixerGroup;
        EditorUtility.SetDirty(target); EditorUtility.SetDirty(voice);
        PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = target.gameObject;
        Message("Watcher music installed. Save Ctrl+S, then test entering, leaving, death and respawn. Backups: " + backup);
    }
    private static void Message(string text) { EditorUtility.DisplayDialog("Watcher Zone Music", text, "OK"); }
}
