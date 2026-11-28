#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class LiftScriptReferenceRecovery
{
    [MenuItem("Tools/Echoes/Recover Lift Script References")]
    public static void Recover()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { EditorUtility.DisplayDialog("Lift Recovery", "Exit Play Mode first.", "OK"); return; }
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || string.IsNullOrEmpty(scene.path))
        { EditorUtility.DisplayDialog("Lift Recovery", "Open your saved Chapter01 scene first.", "OK"); return; }
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene other = SceneManager.GetSceneAt(i);
            if (other != scene && other.isDirty)
            { EditorUtility.DisplayDialog("Lift Recovery", "Save the other loaded scenes first; recovery reloads Chapter01.", "OK"); return; }
        }
        string motorGuid = GetGuid("MechanismLift2D");
        string lockGuid = GetGuid("LiftControlLock2D");
        if (motorGuid == null || lockGuid == null)
        { EditorUtility.DisplayDialog("Lift Recovery", "Could not resolve both compiled lift scripts. Check Console for compilation errors or duplicate classes first. Scene was not modified.", "OK"); return; }

        string backupDirectory = Path.Combine(Directory.GetParent(Application.dataPath).FullName,
            "LiftRepairBackups", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"));
        Directory.CreateDirectory(backupDirectory);
        File.Copy(scene.path, Path.Combine(backupDirectory, "BeforeSave.unity"));
        if (!EditorSceneManager.SaveScene(scene))
        { Debug.LogError("Lift Recovery: could not save the scene. Recovery stopped."); return; }
        string original = File.ReadAllText(scene.path);
        File.WriteAllText(Path.Combine(backupDirectory, "BeforeRecovery.unity"), original);
        if (!original.StartsWith("%YAML"))
        { EditorUtility.DisplayDialog("Lift Recovery", "This recovery requires a text-serialized scene. No script references were modified.", "OK"); return; }
        int repaired = 0;
        string updated = Regex.Replace(original, @"(?ms)^--- !u!114 &.*?(?=^--- !u!|\z)", match =>
        {
            string block = match.Value;
            string expected = null;
            if (Has(block, "deckCollider") && Has(block, "bottomPoint") && Has(block, "topPoint") && Has(block, "controlLock"))
                expected = motorGuid;
            else if (Has(block, "controlsToDisable") && Has(block, "playerAnimator") && Has(block, "player") && !Has(block, "deckCollider"))
            {
                // Only recover the known LiftControlLock component on a LiftMechanism object.
                Match go = Regex.Match(block, @"(?m)^  m_GameObject: \{fileID: (-?\d+)\}");
                if (go.Success)
                {
                    string id = Regex.Escape(go.Groups[1].Value);
                    Match gameObject = Regex.Match(original, @"(?ms)^--- !u!1 &" + id + @"\r?\n.*?(?=^--- !u!|\z)");
                    if (gameObject.Success && Regex.IsMatch(gameObject.Value, @"(?m)^  m_Name: LiftMechanism(?:\s*\(\d+\))?\r?$"))
                        expected = lockGuid;
                }
            }
            if (expected == null) return block;
            Match script = Regex.Match(block, @"(?m)^  m_Script: \{fileID: (-?\d+), guid: ([0-9a-fA-F]+), type: \d+\}");
            if (!script.Success || script.Groups[2].Value == expected) return block;
            string oldPath = AssetDatabase.GUIDToAssetPath(script.Groups[2].Value);
            var oldScript = string.IsNullOrEmpty(oldPath) ? null : AssetDatabase.LoadAssetAtPath<MonoScript>(oldPath);
            // A valid existing script is never replaced.
            if (oldScript != null && oldScript.GetClass() != null) return block;
            repaired++;
            return block.Substring(0, script.Index) + "  m_Script: {fileID: 11500000, guid: " + expected + ", type: 3}" + block.Substring(script.Index + script.Length);
        });
        if (repaired == 0)
        {
            EditorUtility.DisplayDialog("Lift Recovery", "No recoverable broken lift script links were found in the active scene. Nothing was removed. If the warning remains, the missing component may belong to a prefab or its serialized fields may already be absent. Backup: " + backupDirectory, "OK");
            return;
        }
        File.WriteAllText(scene.path, updated);
        AssetDatabase.ImportAsset(scene.path, ImportAssetOptions.ForceUpdate);
        EditorSceneManager.OpenScene(scene.path, OpenSceneMode.Single);
        Debug.Log("Lift Recovery: restored " + repaired + " script links. Original serialized references and values retained. Backup: " + backupDirectory);
        EditorUtility.DisplayDialog("Lift Recovery", "Restored script links: " + repaired + ". The scene has been reloaded. Check the lift references, then enter Play Mode. Backup: " + backupDirectory, "OK");
    }
    static bool Has(string block, string field)
    { return Regex.IsMatch(block, @"(?m)^  " + Regex.Escape(field) + @":"); }
    static string GetGuid(string className)
    {
        var matches = MonoImporter.GetAllRuntimeMonoScripts().Where(s => s != null && s.GetClass() != null && s.GetClass().Name == className).ToArray();
        return matches.Length == 1 ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(matches[0])) : null;
    }
}
#endif
