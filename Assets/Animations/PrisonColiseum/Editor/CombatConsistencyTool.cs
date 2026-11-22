#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class CombatConsistencyTool
{
    [MenuItem("Tools/Combat/Apply Combo And Llorona Wave Fix")]
    [MenuItem("Tools/Combat/Apply Llorona Aim Indicator And Vertical Shots")]
    private static void Apply() { ApplyAll(); }
    public static bool ApplyAll(bool showSummary = true)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Message("Exit Play Mode first."); return false; }
        string backup = "CombatFixBackups/" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
        Directory.CreateDirectory(backup);
        var changed = new List<string>();
        int players = 0, waves = 0, aimers = 0;
        try
        {
            Material material = WaveMaterial();
            // Native prefab sources make future spawned enemies in other scenes
            // inherit the fix. Do not open/save unrelated scenes automatically.
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null || (asset.GetComponentInChildren<PlayerAttack>(true) == null
                    && asset.GetComponentInChildren<SonicWave>(true) == null && asset.GetComponentInChildren<LloronaPatrol>(true) == null)) continue;
                string copy = Path.Combine(backup, path); Directory.CreateDirectory(Path.GetDirectoryName(copy)); File.Copy(path, copy, true);
                GameObject contents = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    Fix(contents, material, false, ref players, ref waves, ref aimers);
                    PrefabUtility.SaveAsPrefabAsset(contents, path, out bool saved);
                    if (!saved) throw new IOException("Cannot save prefab: " + path);
                    changed.Add(path);
                }
                finally { PrefabUtility.UnloadPrefabContents(contents); }
            }
            Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Fix Combo And Wave Scene Overrides");
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i); if (!scene.isLoaded) continue;
                if (!string.IsNullOrEmpty(scene.path))
                {
                    string copy = Path.Combine(backup, scene.path); Directory.CreateDirectory(Path.GetDirectoryName(copy)); File.Copy(scene.path, copy, true);
                }
                foreach (var root in scene.GetRootGameObjects()) Fix(root, material, true, ref players, ref waves, ref aimers);
                EditorSceneManager.MarkSceneDirty(scene);
            }
            Undo.CollapseUndoOperations(group);
            File.WriteAllLines(Path.Combine(backup, "ChangedPrefabs.txt"), changed);
            if (showSummary) Message("Applied to " + players + " PlayerAttack components and " + waves + " SonicWave components and " + aimers + " Llorona aiming components across prefab sources and loaded scenes (including private arena templates). Save scenes Ctrl+S. Backups: " + backup + ". Test Attack 2 and waves in Play Mode. Unopened scenes with explicit overrides must be opened and the Tool run again. Source images and enemy colliders unchanged.");
            return true;
        }
        catch (Exception ex)
        {
            File.WriteAllLines(Path.Combine(backup, "ChangedPrefabs.txt"), changed);
            Message("Stopped: " + ex.Message + "\nSome prefabs may already be updated. Originals are in " + backup + ". Restore those files outside Play Mode if needed.");
            return false;
        }
    }
    private static Material WaveMaterial()
    {
        const string folder = "Assets/CombatFixGenerated";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "CombatFixGenerated");
        var material = AssetDatabase.LoadAssetAtPath<Material>(folder + "/WaveUnlit.mat");
        if (material != null) return material;
        var shader = Shader.Find("Sprites/Default");
        if (shader == null) throw new InvalidOperationException("Sprites/Default shader is missing.");
        material = new Material(shader) { name = "WaveUnlit", enableInstancing = false };
        AssetDatabase.CreateAsset(material, folder + "/WaveUnlit.mat"); return material;
    }
    private static void Fix(GameObject root, Material material, bool undo, ref int players, ref int waves, ref int aimers)
    {
        foreach (var attack in root.GetComponentsInChildren<PlayerAttack>(true))
        {
            if (undo) Undo.RecordObject(attack, "Fix Attack 2 contact window");
            var so = new SerializedObject(attack);
            var first = so.FindProperty("attackOffset"); var second = so.FindProperty("attack2Offset");
            var r1 = so.FindProperty("attackRadius"); var r2 = so.FindProperty("attack2Radius");
            var window = so.FindProperty("attack2ActiveWindow");
            if (first == null || second == null || r1 == null || r2 == null || window == null)
                throw new InvalidOperationException("Replace PlayerAttack.cs from this ZIP before running the Tool.");
            second.vector2Value = new Vector2(Mathf.Max(Mathf.Abs(first.vector2Value.x), Mathf.Abs(second.vector2Value.x)), first.vector2Value.y);
            r2.floatValue = Mathf.Max(r1.floatValue, r2.floatValue);
            window.floatValue = .14f;
            so.ApplyModifiedPropertiesWithoutUndo();
            if (undo) { if (PrefabUtility.IsPartOfPrefabInstance(attack)) PrefabUtility.RecordPrefabInstancePropertyModifications(attack); EditorUtility.SetDirty(attack); }
            players++;
        }
        foreach (var ai in root.GetComponentsInChildren<LloronaPatrol>(true))
        {
            if (undo) Undo.RecordObject(ai, "Enable Llorona aimed shots");
            var so = new SerializedObject(ai);
            var aiming = so.FindProperty("aimAtPlayer"); var indicator = so.FindProperty("showAimIndicator"); var windup = so.FindProperty("aimWarningSeconds");
            if (aiming == null || indicator == null || windup == null) throw new InvalidOperationException("Replace LloronaPatrol.cs from this ZIP before running the Tool.");
            aiming.boolValue = true; indicator.boolValue = true; windup.floatValue = .6f;
            foreach (string field in new[] { "attackRange", "detectionRange", "verticalTolerance" })
            { var value = so.FindProperty(field); if (value != null) value.floatValue = Mathf.Max(value.floatValue, 8f); }
            var lose = so.FindProperty("loseRange"); if (lose != null) lose.floatValue = Mathf.Max(lose.floatValue, 10f);
            var release = so.FindProperty("waveReleaseTime"); if (release != null) release.floatValue = .55f;
            so.ApplyModifiedPropertiesWithoutUndo();
            if (undo) { if (PrefabUtility.IsPartOfPrefabInstance(ai)) PrefabUtility.RecordPrefabInstancePropertyModifications(ai); EditorUtility.SetDirty(ai); }
            aimers++;
        }
        foreach (var wave in root.GetComponentsInChildren<SonicWave>(true))
        {
            if (undo) Undo.RecordObject(wave, "Fix Llorona wave visuals");
            var so = new SerializedObject(wave); var field = so.FindProperty("waveMaterial");
            if (field == null) throw new InvalidOperationException("Replace SonicWave.cs from this ZIP before running the Tool.");
            field.objectReferenceValue = material;
            var lifetime = so.FindProperty("lifetime"); if (lifetime != null) lifetime.floatValue = Mathf.Max(lifetime.floatValue, 1.8f);
            so.ApplyModifiedPropertiesWithoutUndo();
            var drawing = wave.GetComponent<SpriteRenderer>();
            if (drawing != null)
            {
                if (undo) Undo.RecordObject(drawing, "Fix wave renderer");
                drawing.drawMode = SpriteDrawMode.Simple; drawing.enabled = true; drawing.forceRenderingOff = false;
                drawing.color = Color.white;
                if (undo) if (PrefabUtility.IsPartOfPrefabInstance(drawing)) PrefabUtility.RecordPrefabInstancePropertyModifications(drawing);
            }
            if (undo) { if (PrefabUtility.IsPartOfPrefabInstance(wave)) PrefabUtility.RecordPrefabInstancePropertyModifications(wave); EditorUtility.SetDirty(wave); }
            waves++;
        }
    }
    private static void Message(string text) { EditorUtility.DisplayDialog("Combat Consistency", text, "OK"); }
}
#endif
