using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Editor-only visual copies. Never clones gameplay objects or edits DoorPassage.
public static class RedPrisonDoorVisuals
{
    private const string RootName = "Preserved_Door_Visuals_v2";
    private const string ShaderName = "Echoes/RedPrisonDoorPatch";

    [MenuItem("Tools/World Upgrades/Repair ALL Door Visuals v3")]
    public static void RepairFromMenu()
    {
        EditorApplication.delayCall += () =>
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            RedPrisonBackdropState found = null;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var state in root.GetComponentsInChildren<RedPrisonBackdropState>(true))
                {
                    if (found != null)
                    {
                        EditorUtility.DisplayDialog("Door repair", "Hay varios grupos de fondos en la escena. Usa la ventana Repair Red Prison Backgrounds para seleccionar el grupo correcto.", "OK");
                        return;
                    }
                    found = state;
                }
            RepairExisting(found);
        };
    }
    public static int Rebuild(RedPrisonBackdropState state)
    {
        if (state == null || state.originalRenderers == null)
            throw new InvalidOperationException("Apply the background repair first.");
        var shader = Shader.Find(ShaderName);
        if (shader == null || !shader.isSupported)
            throw new InvalidOperationException("Missing/unsupported RedPrisonDoorPatch shader. Import the whole correction folder.");
        var scene = state.gameObject.scene;
        var doors = new List<MonoBehaviour>();
        foreach (var sceneRoot in scene.GetRootGameObjects())
            foreach (var component in sceneRoot.GetComponentsInChildren<MonoBehaviour>(true))
                if (component != null && component.GetType().Name == "DoorPassage") doors.Add(component);

        var previous = state.transform.Find(RootName);
        if (previous != null) Undo.DestroyObjectImmediate(previous.gameObject);
        var root = new GameObject(RootName);
        Undo.RegisterCreatedObjectUndo(root, "Preserve door artwork");
        root.transform.SetParent(state.transform, false);
        int repaired = 0;
        string generated = "Assets/Animations/RedPrisonBackdrop/Generated";
        if (!AssetDatabase.IsValidFolder(generated))
            AssetDatabase.CreateFolder("Assets/Animations/RedPrisonBackdrop", "Generated");

        foreach (var door in doors)
        {
            // Calculate even for inactive/disabled colliders: Collider2D.bounds is empty then.
            var zone = door.GetComponent<BoxCollider2D>();
            if (zone == null) continue;
            Bounds area = BoxWorldBounds(zone);
            // Include the arch/frame beyond the interaction rectangle.
            area.Expand(new Vector3(4f, 4f, 0f));
            var sources = new List<SpriteRenderer>();
            for (int index = 0; index < state.originalRenderers.Length; index++)
            {
                var source = state.originalRenderers[index];
                if (source == null || source.sprite == null) continue;
                if (state.originalEnabled != null && index < state.originalEnabled.Length && !state.originalEnabled[index]) continue;
                Bounds b = source.bounds;
                if (b.max.x <= area.min.x || b.min.x >= area.max.x || b.max.y <= area.min.y || b.min.y >= area.max.y) continue;
                sources.Add(source);
            }
            if (sources.Count == 0) continue; // Doors outside the replaced section already retain their artwork.
            var group = new GameObject("Door_" + door.name);
            group.transform.SetParent(root.transform, false);
            var material = new Material(shader) { name = "Original doorway - " + door.name };
            material.SetVector("_ClipArea", new Vector4(area.min.x, area.min.y, area.max.x, area.max.y));
            material.SetFloat("_EdgeFade", .3f);
            string path = generated + "/DoorPatch_" + Guid.NewGuid().ToString("N") + ".mat";
            AssetDatabase.CreateAsset(material, path);
            // Keep relative source order while placing all patches in front of new walls (-100).
            sources.Sort((a, b) => a.sortingOrder.CompareTo(b.sortingOrder));
            int order = -99;
            foreach (var source in sources)
            {
                var visual = new GameObject(source.name + "_DoorArtwork");
                visual.transform.SetParent(source.transform, false);
                visual.transform.SetParent(group.transform, true);
                var drawing = visual.AddComponent<SpriteRenderer>();
                EditorUtility.CopySerialized(source, drawing);
                drawing.enabled = true;
                drawing.sortingOrder = order++;
                drawing.sharedMaterial = material;
                drawing.maskInteraction = SpriteMaskInteraction.None;
            }
            repaired++;
        }
        if (repaired == 0)
            throw new InvalidOperationException("No DoorPassage overlaps the original backgrounds. Undo applied; inspect the selected scene.");
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        return repaired;
    }

    private static Bounds BoxWorldBounds(BoxCollider2D zone)
    {
        Vector2 half = zone.size * .5f;
        Bounds bounds = new Bounds(zone.transform.TransformPoint(zone.offset - half), Vector3.zero);
        bounds.Encapsulate(zone.transform.TransformPoint(zone.offset + new Vector2(half.x, -half.y)));
        bounds.Encapsulate(zone.transform.TransformPoint(zone.offset + half));
        bounds.Encapsulate(zone.transform.TransformPoint(zone.offset + new Vector2(-half.x, half.y)));
        return bounds;
    }

    public static void RepairExisting(RedPrisonBackdropState state)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { EditorUtility.DisplayDialog("Door repair", "Sal de Play Mode primero.", "OK"); return; }
        if (state == null)
        { EditorUtility.DisplayDialog("Door repair", "Primero aplica los fondos nuevos con APPLY VISUAL BACKGROUND REPAIR.", "OK"); return; }
        var scene = state.gameObject.scene;
        if (scene.isDirty || string.IsNullOrEmpty(scene.path))
        { EditorUtility.DisplayDialog("Door repair", "Guarda la escena con Ctrl+S primero.", "OK"); return; }
        string backup = Path.Combine("RedPrisonBackdropBackups", DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"), scene.path);
        Directory.CreateDirectory(Path.GetDirectoryName(backup));
        File.Copy(scene.path, backup, true);
        Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Restore all doorway artwork");
        try
        {
            int count = Rebuild(state);
            Undo.CollapseUndoOperations(group);
            Selection.activeGameObject = state.transform.Find(RootName).gameObject;
            EditorUtility.DisplayDialog("Door repair v2", "Zonas de puerta recuperadas: " + count + ". Revisa los marcos en Scene y Game; guarda con Ctrl+S. Copia: " + backup, "OK");
        }
        catch (Exception error)
        {
            Undo.RevertAllDownToGroup(group);
            Debug.LogException(error);
            EditorUtility.DisplayDialog("Door repair v2", error.Message, "OK");
        }
    }
}

