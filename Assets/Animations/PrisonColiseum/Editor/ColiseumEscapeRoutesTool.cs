#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ColiseumEscapeRoutesTool
{
    [MenuItem("Tools/Prison Coliseum/Add Escape Platforms And Spawn Rests")]
    [MenuItem("Tools/Prison Coliseum/Repair Platform Passage And Add Traps")]
    [MenuItem("Tools/Prison Coliseum/Replace Spikes With Ceiling Fire Trap")]
    private static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var arena = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<PrisonColiseum2D>() : null;
        if (arena == null || arena.player == null) { Message("Select PrisonColiseum_Survival in Hierarchy."); return; }
        var source = arena.transform.Find("03_PlatformsAndGates/LeftLowerPlatform");
        var movement = arena.player.GetComponent<PlayerMovement>();
        if (source == null || movement == null) { Message("Missing original platform art or PlayerMovement."); return; }
        var property = new SerializedObject(movement).FindProperty("jumpForce");
        float gravity = Mathf.Abs(Physics2D.gravity.y * arena.player.gravityScale);
        if (property == null || gravity < .01f || property.floatValue <= 0f) { Message("Cannot derive reachable platform spacing from Player jump and gravity."); return; }
        if (!CeilingFireTrapAssets.Prepare()) return;
        float apex = property.floatValue * property.floatValue / (2f * gravity);
        float step = Mathf.Min(1.2f, apex * .65f);
        string backup = "CombatFixBackups/PlatformRepair/" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
        Directory.CreateDirectory(backup);
        if (!string.IsNullOrEmpty(arena.gameObject.scene.path)) File.Copy(arena.gameObject.scene.path, Path.Combine(backup, Path.GetFileName(arena.gameObject.scene.path)), true);
        File.Copy("ProjectSettings/TagManager.asset", Path.Combine(backup, "TagManager.asset"), true);
        Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Add Coliseum Escape Routes");
        Undo.RegisterFullObjectHierarchyUndo(arena.gameObject, "Add escape platforms");
        int layer = EnsurePlatformLayer();
        if (layer < 0) { Message("No free user layer for ColiseumPlatform. No platforms changed."); return; }
        var root = arena.transform.Find("12_EscapePlatforms");
        bool firstInstall = root == null;
        if (root == null) { var g = new GameObject("12_EscapePlatforms"); Undo.RegisterCreatedObjectUndo(g, "Add escape route"); g.transform.SetParent(arena.transform, false); root = g.transform; }
        for (int i = 0; i < 7; i++)
        {
            string name = "EscapePlatform_" + i;
            var platform = root.Find(name);
            bool created = platform == null;
            if (platform == null) { var g = Object.Instantiate(source.gameObject, root); Undo.RegisterCreatedObjectUndo(g, "Create escape platform"); g.name = name; platform = g.transform; }
            // Width keeps horizontal gaps short; every vertical step is below
            // the full-held jump apex. Native enemies retain the flat route.
            float height = (4 - Mathf.Abs(i - 3)) * step;
            if (created) platform.localPosition = new Vector3(32f + i * 6f, height - .12f);
            platform.gameObject.layer = layer;
            var box = platform.GetComponent<BoxCollider2D>(); box.size = new Vector2(5f, .24f); box.usedByEffector = true;
            var effector = platform.GetComponent<PlatformEffector2D>(); effector.useOneWay = true; effector.useOneWayGrouping = true; effector.useSideFriction = false;
            foreach (var drawing in platform.GetComponentsInChildren<SpriteRenderer>(true))
                if (drawing.sprite != null) { var scale = drawing.transform.localScale; scale.x = 5f / drawing.sprite.bounds.size.x; drawing.transform.localScale = scale; }
            var temporary = platform.GetComponent<TemporaryEscapePlatform2D>(); if (temporary == null) temporary = Undo.AddComponent<TemporaryEscapePlatform2D>(platform.gameObject);
            temporary.arena = arena; temporary.standSeconds = 2.5f; temporary.warningSeconds = 1f; temporary.returnSeconds = 3f;
            temporary.damage = 1;
            temporary.gunFrames = CeilingFireTrapAssets.gun; temporary.fireFrames = CeilingFireTrapAssets.fire; temporary.impactFrames = CeilingFireTrapAssets.impact;
            var floor = arena.transform.Find("02_PermanentFloor");
            int mask = (1 << layer) | (floor != null ? 1 << floor.gameObject.layer : 0);
            foreach (var col in arena.player.GetComponentsInChildren<Collider2D>(true)) mask |= 1 << col.gameObject.layer;
            temporary.projectileCollisionMask = mask;
            if (arena.sounds != null) temporary.warningSound = arena.sounds.lastSeconds;
            temporary.strikeSound = CeilingFireTrapAssets.Audio("FireTrap_Launch.wav");
            temporary.impactSound = CeilingFireTrapAssets.Audio("FireTrap_Impact.wav");
            var oldMarker = platform.Find("PlatformSpikeWarning"); if (oldMarker != null) Undo.DestroyObjectImmediate(oldMarker.gameObject);
            platform.gameObject.SetActive(true);
        }
        // Remove the platform from BOTH enemy wall checks and line of sight.
        foreach (var behaviour in arena.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (behaviour is EnemyPatrol || behaviour is LloronaPatrol) SetMask(behaviour, "groundLayer", layer, false);
            if (behaviour is SonicWave) SetMask(behaviour, "obstacleLayers", layer, false);
        }
        foreach (var behaviour in arena.player.GetComponentsInChildren<MonoBehaviour>(true))
            if (behaviour is PlayerMovement || behaviour is PlayerJumpAnimator) SetMask(behaviour, "groundLayer", layer, true);
        if (firstInstall) { arena.spawnGroupSize = 3; arena.spawnGroupRest = 5f; }
        EditorUtility.SetDirty(arena); EditorSceneManager.MarkSceneDirty(arena.gameObject.scene); Undo.CollapseUndoOperations(group);
        Message("Repaired platform passage: separate ColiseumPlatform layer, enemy sensor masks exclude it, and runtime collisions are ignored only for platform/enemy pairs. Removed floor markers/spikes. An animated ceiling cannon emerges and charges, then fires an animated fireball at a fixed X position after 2.5 seconds on top. Damage 1; charge 1 second; cooldown 3 seconds. Positions and existing spawn settings preserved. Save Ctrl+S and test in Play Mode. Ctrl+Z reverts scene changes.");
    }
    private static int EnsurePlatformLayer()
    {
        int existing = LayerMask.NameToLayer("ColiseumPlatform"); if (existing >= 0) return existing;
        var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
        if (assets.Length == 0) return -1;
        var settings = new SerializedObject(assets[0]); var layers = settings.FindProperty("layers");
        for (int i = 8; i < layers.arraySize; i++)
            if (string.IsNullOrEmpty(layers.GetArrayElementAtIndex(i).stringValue))
            {
                Undo.RecordObject(assets[0], "Create Coliseum platform layer");
                layers.GetArrayElementAtIndex(i).stringValue = "ColiseumPlatform";
                settings.ApplyModifiedProperties(); return i;
            }
        return -1;
    }
    private static void SetMask(MonoBehaviour target, string field, int layer, bool include)
    {
        Undo.RecordObject(target, "Configure platform sensor layers");
        var so = new SerializedObject(target); var mask = so.FindProperty(field);
        if (mask == null) return;
        mask.intValue = include ? mask.intValue | (1 << layer) : mask.intValue & ~(1 << layer);
        so.ApplyModifiedPropertiesWithoutUndo();
        if (PrefabUtility.IsPartOfPrefabInstance(target)) PrefabUtility.RecordPrefabInstancePropertyModifications(target);
        EditorUtility.SetDirty(target);
    }
    private static void Message(string text) { EditorUtility.DisplayDialog("Coliseum Escape Routes", text, "OK"); }
}
#endif
