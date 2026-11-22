#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class InfernalDetectionFixTool
{
    [MenuItem("Tools/Infernal Watcher/Apply Fast Detection And Guard")]
    private static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { EditorUtility.DisplayDialog("Watcher Detection", "Exit Play Mode first.", "OK"); return; }
        var z = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<InfernalGazeZone2D>() : null;
        if (z == null || EditorUtility.IsPersistent(z) || !z.gameObject.scene.IsValid())
        { EditorUtility.DisplayDialog("Watcher Detection", "Select the complete Watcher Corridor in Hierarchy.", "OK"); return; }
        var animator = z.playerAnimator;
        if (animator == null && z.player != null)
        {
            foreach (var a in z.player.GetComponentsInChildren<Animator>(true))
                if (a.runtimeAnimatorController != null) { animator = a; break; }
        }
        SpriteRenderer renderer = null;
        if (animator != null)
        {
            renderer = animator.GetComponent<SpriteRenderer>();
            if (renderer == null) renderer = animator.GetComponentInChildren<SpriteRenderer>(true);
        }
        if (z.player == null || z.playerHealth == null || animator == null || renderer == null)
        { EditorUtility.DisplayDialog("Watcher Detection", "Assign Player, Player Health and the correct Player Animator with its SpriteRenderer first.", "OK"); return; }
        var frames = new List<Sprite>();
        for (int i = 1; i <= 5; i++)
        {
            string name = "Watcher_Guard_" + i.ToString("00");
            string path = null;
            foreach (string guid in AssetDatabase.FindAssets(name + " t:Texture2D", new[] { "Assets" }))
            {
                string candidate = AssetDatabase.GUIDToAssetPath(guid);
                if (Path.GetFileNameWithoutExtension(candidate) == name) { path = candidate; break; }
            }
            var importer = path != null ? AssetImporter.GetAtPath(path) as TextureImporter : null;
            if (importer == null)
            { EditorUtility.DisplayDialog("Watcher Detection", "Copy the new Art/PlayerGuard folder from the ZIP into your project. Missing " + name + ".png", "OK"); return; }
            importer.textureType = TextureImporterType.Sprite; importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true; importer.mipmapEnabled = false;
            importer.spritePixelsPerUnit = renderer.sprite != null ? renderer.sprite.pixelsPerUnit : 100f;
            var settings = new TextureImporterSettings(); importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect; settings.spriteAlignment = (int)SpriteAlignment.Center;
            importer.SetTextureSettings(settings); importer.SaveAndReimport();
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite == null) { EditorUtility.DisplayDialog("Watcher Detection", "Sprite import failed: " + path, "OK"); return; }
            frames.Add(sprite);
        }
        if (!string.IsNullOrEmpty(z.gameObject.scene.path))
        {
            string backup = "Temp/restore/WatcherDetection/" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            Directory.CreateDirectory(backup);
            File.Copy(z.gameObject.scene.path, Path.Combine(backup, Path.GetFileName(z.gameObject.scene.path)), true);
        }
        Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Fast Watcher Detection And Guard");
        Undo.RecordObject(z, "Configure immediate detection");
        z.detectAtFullNoise = true; z.quickCrush = true;
        z.quickWindupSeconds = .07f; z.quickFallSeconds = .14f;
        z.detectedText = "TE HA DETECTADO"; z.playerAnimator = animator;
        var reaction = z.GetComponent<InfernalCrushReaction2D>();
        if (reaction == null) reaction = Undo.AddComponent<InfernalCrushReaction2D>(z.gameObject);
        Undo.RecordObject(reaction, "Configure raised weapon reaction");
        reaction.enabled = true; reaction.playerAnimator = animator; reaction.playerSprite = renderer;
        reaction.guardFrames = frames.ToArray(); reaction.raiseSeconds = .12f;
        z.crushReaction = reaction;
        var controls = new List<MonoBehaviour>();
        if (z.controlsToDisable != null) controls.AddRange(z.controlsToDisable);
        foreach (var c in z.player.GetComponentsInChildren<MonoBehaviour>(true))
            if ((c is PlayerMovement || c is PlayerAttack || c is PlayerDash || c is PlayerParalysisCast) && !controls.Contains(c)) controls.Add(c);
        z.controlsToDisable = controls.ToArray();
        EditorUtility.SetDirty(z); EditorUtility.SetDirty(reaction);
        PrefabUtility.RecordPrefabInstancePropertyModifications(z);
        PrefabUtility.RecordPrefabInstancePropertyModifications(reaction);
        EditorSceneManager.MarkSceneDirty(z.gameObject.scene);
        Undo.CollapseUndoOperations(group);
        EditorUtility.DisplayDialog("Watcher Detection", "Applied: full noise outside refuge immediately locks the player; impact kills after about 0.21s. Detection remains at 100 until restored health. Raised-weapon reaction added. Save Ctrl+S and test death/respawn. Appearance and breath settings were preserved.", "OK");
    }
}
#endif
