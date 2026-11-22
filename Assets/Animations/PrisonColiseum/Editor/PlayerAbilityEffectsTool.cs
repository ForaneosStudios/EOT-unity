using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class PlayerAbilityEffectsTool
{
    [MenuItem("Tools/Player/Fix F Ability Visibility And Extend Rupture")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        GameObject selected = Selection.activeGameObject;
        Health player = selected != null ? selected.GetComponentInParent<Health>() : null;
        GameObject root = player != null ? player.gameObject : selected;
        PlayerParalysisCast cast = root != null ? root.GetComponentInChildren<PlayerParalysisCast>(true) : null;
        if (cast == null)
        {
            Message("Select your Player in the Hierarchy first.");
            return;
        }
        var castData = new SerializedObject(cast);
        var wave = castData.FindProperty("wavePrefab").objectReferenceValue as ParalysisWave;
        var rupture = castData.FindProperty("rupturePrefab").objectReferenceValue as RuptureEcho;
        if (wave == null || rupture == null)
        {
            Message("Assign Wave Prefab and Rupture Prefab in Player Paralysis Cast first. No changes applied.");
            return;
        }
        foreach (Component effect in new Component[] { wave, rupture })
        {
            var data = new SerializedObject(effect);
            if (data.FindProperty("effectMaterial") == null)
            {
                Message("Replace ParalysisWave.cs and RuptureEcho.cs from this ZIP first. No changes applied.");
                return;
            }
            SerializedProperty frames = data.FindProperty("frames");
            if (frames == null || frames.arraySize == 0 ||
                (effect is RuptureEcho && frames.arraySize != 6))
            {
                Message("Assign the original Frames on both effect prefabs first. Rupture requires 6 frames. No changes applied.");
                return;
            }
            for (int i = 0; i < frames.arraySize; i++)
                if (frames.GetArrayElementAtIndex(i).objectReferenceValue == null)
                {
                    Message("An effect has a missing Frame. Restore that reference first. No changes applied.");
                    return;
                }
        }
        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null) { Message("Sprites/Default shader was not found. No changes applied."); return; }
        string backup = Path.Combine("CombatFixBackups", "PlayerAbilities", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
        Directory.CreateDirectory(backup);
        var paths = new HashSet<string>();
        var sceneEffects = new List<Component>();
        foreach (Component effect in new Component[] { wave, rupture })
        {
            string path = AssetDatabase.GetAssetPath(effect);
            if (string.IsNullOrEmpty(path)) sceneEffects.Add(effect);
            else paths.Add(path);
        }
        foreach (string path in paths)
        {
            string destination = Path.Combine(backup, path);
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            File.Copy(path, destination, true);
            if (File.Exists(path + ".meta")) File.Copy(path + ".meta", destination + ".meta", true);
        }
        const string folder = "Assets/PlayerAbilityEffectsGenerated";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "PlayerAbilityEffectsGenerated");
        Material material = AssetDatabase.LoadAssetAtPath<Material>(folder + "/AbilityUnlit.mat");
        if (material == null)
        {
            material = new Material(shader) { name = "AbilityUnlit", enableInstancing = false };
            AssetDatabase.CreateAsset(material, folder + "/AbilityUnlit.mat");
        }
        try
        {
            foreach (string path in paths)
            {
                GameObject content = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    foreach (var effect in content.GetComponentsInChildren<ParalysisWave>(true)) Fix(effect, material, false);
                    foreach (var effect in content.GetComponentsInChildren<RuptureEcho>(true)) Fix(effect, material, false);
                    PrefabUtility.SaveAsPrefabAsset(content, path);
                }
                finally { PrefabUtility.UnloadPrefabContents(content); }
            }
            foreach (Component effect in sceneEffects)
            {
                Fix(effect, material, true);
                if (effect.gameObject.scene.IsValid()) EditorSceneManager.MarkSceneDirty(effect.gameObject.scene);
            }
            AssetDatabase.SaveAssets();
            Message("Updated the effect prefabs referenced by this Player. Rupture: at least 5 units per side and 0.85 seconds. Wave: visible contact fade, with hit detection stopped immediately. Damage and paralysis duration preserved. Save the scene (Ctrl+S). Backups: " + backup);
        }
        catch (Exception ex)
        {
            Message("Stopped: " + ex.Message + ". Some prefabs may already be updated. Restore originals from " + backup + " outside Play Mode if needed.");
        }
    }

    private static void Fix(Component effect, Material material, bool undo)
    {
        if (undo) Undo.RecordObject(effect, "Fix Player Ability Effect");
        var data = new SerializedObject(effect);
        data.FindProperty("effectMaterial").objectReferenceValue = material;
        if (effect is RuptureEcho)
        {
            var duration = data.FindProperty("duration");
            var reach = data.FindProperty("reachPerSide");
            duration.floatValue = Mathf.Max(duration.floatValue, 0.85f);
            reach.floatValue = Mathf.Max(reach.floatValue, 5f);
        }
        data.ApplyModifiedProperties();
        SpriteRenderer renderer = effect.GetComponent<SpriteRenderer>();
        if (undo) Undo.RecordObject(renderer, "Fix Ability Renderer");
        renderer.enabled = true;
        renderer.color = Color.white;
        renderer.drawMode = SpriteDrawMode.Simple;
        renderer.maskInteraction = SpriteMaskInteraction.None;
        renderer.sharedMaterial = material;
        EditorUtility.SetDirty(renderer);
        EditorUtility.SetDirty(effect);
        if (undo && PrefabUtility.IsPartOfPrefabInstance(effect))
        {
            PrefabUtility.RecordPrefabInstancePropertyModifications(effect);
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
        }
    }

    private static void Message(string text) => EditorUtility.DisplayDialog("Player Ability Effects", text, "OK");
}
