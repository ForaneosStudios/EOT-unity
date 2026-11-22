using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class SoulAbsorptionAudioTool
{
    [MenuItem("Tools/Player/Fix Soul Absorption Audio Start")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        GameObject selected = Selection.activeGameObject;
        Health player = selected != null ? selected.GetComponentInParent<Health>() : null;
        GameObject root = player != null ? player.gameObject : selected;
        PlayerSoulAbsorption absorption = root != null ? root.GetComponentInChildren<PlayerSoulAbsorption>(true) : null;
        Animator animator = absorption != null ? absorption.GetComponent<Animator>() : null;
        if (animator == null || animator.runtimeAnimatorController == null || absorption.GetComponent<PlayerSfx>() == null)
        {
            Message("Select the Player with Player Soul Absorption, Animator and Player Sfx on its animated body.");
            return;
        }
        const string folder = "Assets/Animations/PrisonColiseum/Audio/";
        AudioClip success = AssetDatabase.LoadAssetAtPath<AudioClip>(folder + "SoulAbsorption_Immediate.wav");
        AudioClip failure = AssetDatabase.LoadAssetAtPath<AudioClip>(folder + "SoulAbsorptionFailed_Immediate.wav");
        if (success == null || failure == null)
        {
            Message("Copy both SoulAbsorption_Immediate.wav and SoulAbsorptionFailed_Immediate.wav from the ZIP Audio folder first. No changes applied.");
            return;
        }
        var clips = new HashSet<AnimationClip>();
        foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
        {
            bool finish = false;
            foreach (AnimationEvent evt in AnimationUtility.GetAnimationEvents(clip))
                if (evt.functionName == "FinishAbsorption") finish = true;
            if (finish) clips.Add(clip);
        }
        if (clips.Count == 0)
        {
            Message("No absorption clips with FinishAbsorption were found in this Player's Controller. No changes applied.");
            return;
        }
        // Validate every clip before changing any asset.
        foreach (AnimationClip clip in clips)
        {
            string path = AssetDatabase.GetAssetPath(clip);
            if (!path.StartsWith("Assets/", StringComparison.Ordinal) ||
                !path.EndsWith(".anim", StringComparison.OrdinalIgnoreCase))
            {
                Message("Absorption clip '" + clip.name + "' is not an editable .anim asset under Assets. No changes applied.");
                return;
            }
        }
        string backup = Path.Combine("CombatFixBackups", "SoulAudio", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
        Directory.CreateDirectory(backup);
        foreach (AnimationClip clip in clips)
        {
            string path = AssetDatabase.GetAssetPath(clip);
            string destination = Path.Combine(backup, path);
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            File.Copy(path, destination, true);
            if (File.Exists(path + ".meta")) File.Copy(path + ".meta", destination + ".meta", true);
        }
        foreach (AnimationClip clip in clips)
        {
            var events = new List<AnimationEvent>();
            bool failed = clip.name.IndexOf("Fail", StringComparison.OrdinalIgnoreCase) >= 0;
            foreach (AnimationEvent evt in AnimationUtility.GetAnimationEvents(clip))
            {
                if (evt.functionName == "PlayClip")
                {
                    if (evt.objectReferenceParameter is AudioClip original &&
                        original.name.IndexOf("Break", StringComparison.OrdinalIgnoreCase) >= 0)
                        failed = true;
                    continue;
                }
                events.Add(evt);
            }
            events.Insert(0, new AnimationEvent
            {
                time = 0f, functionName = "PlayClip",
                objectReferenceParameter = failed ? failure : success,
                messageOptions = SendMessageOptions.RequireReceiver
            });
            events.Sort((a, b) => a.time.CompareTo(b.time));
            Undo.RecordObject(clip, "Start Soul Absorption Audio Immediately");
            AnimationUtility.SetAnimationEvents(clip, events.ToArray());
            EditorUtility.SetDirty(clip);
        }
        AssetDatabase.SaveAssets();
        Message("Updated " + clips.Count + " absorption clip(s). One sound event at time 0; initial silence removed from the assigned audio copies. Animation duration and rewards preserved. Backups: " + backup);
    }

    private static void Message(string text) => EditorUtility.DisplayDialog("Soul Absorption Audio", text, "OK");
}
