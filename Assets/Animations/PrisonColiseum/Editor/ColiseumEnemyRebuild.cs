#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Asset identities verified against the user's Enemigos.unitypackage.
// Rebuilds private scene templates; never applies changes to the source variants.
public sealed class ColiseumEnemyRebuild : EditorWindow
{
    private PrisonColiseum2D arena;
    private GameObject esbirro, llorona, soul;
    [MenuItem("Tools/Prison Coliseum/Rebuild Enemy Copies")]
    private static void Open() { GetWindow<ColiseumEnemyRebuild>("Coliseum Enemies").Show(); }
    private static GameObject Source(string guid) { return AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid)); }
    private void OnEnable()
    {
        if (Selection.activeGameObject != null) arena = Selection.activeGameObject.GetComponentInParent<PrisonColiseum2D>();
        esbirro = Source("53b0adbfa17be5b42aacecb3f10a4058");
        llorona = Source("5823d11c6d41146428675f9f74169953");
        soul = Source("e3ca5c47c71bc7e4796b174e0bb85032");
    }
    private void OnGUI()
    {
        EditorGUILayout.HelpBox("Recreates only this room's private enemy copies from your working variants, including their own animations and Llorona wave. Exit Play Mode first. Save the scene afterward.", MessageType.Info);
        arena = (PrisonColiseum2D)EditorGUILayout.ObjectField("Coliseum", arena, typeof(PrisonColiseum2D), true);
        esbirro = (GameObject)EditorGUILayout.ObjectField("Esbirro Prefab", esbirro, typeof(GameObject), false);
        llorona = (GameObject)EditorGUILayout.ObjectField("Llorona Prefab", llorona, typeof(GameObject), false);
        soul = (GameObject)EditorGUILayout.ObjectField("Llorona Soul Prefab", soul, typeof(GameObject), false);
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode || arena == null || esbirro == null || llorona == null || soul == null))
            if (GUILayout.Button("REBUILD ENEMY COPIES", GUILayout.Height(48))) Rebuild();
    }
    private static void Validate(GameObject prefab, bool isLlorona)
    {
        if (prefab == null || !PrefabUtility.IsPartOfPrefabAsset(prefab) || prefab.transform.parent != null)
            throw new InvalidOperationException("Assign the full prefab root from Project, not PlaceholderBody or a scene object.");
        MonoBehaviour patrol = isLlorona ? (MonoBehaviour)prefab.GetComponent<LloronaPatrol>() : prefab.GetComponent<EnemyPatrol>();
        if (patrol == null || prefab.GetComponent<Health>() == null || prefab.GetComponent<CapsuleCollider2D>() == null)
            throw new InvalidOperationException(prefab.name + ": missing native patrol, Health or CapsuleCollider2D.");
        var property = new SerializedObject(patrol).FindProperty("patrolAnimator");
        var animator = property != null ? property.objectReferenceValue as Animator : null;
        if (animator == null || !animator.transform.IsChildOf(prefab.transform) || animator.GetComponent<SpriteRenderer>() == null)
            throw new InvalidOperationException(prefab.name + ": patrolAnimator must point to its own body Animator and SpriteRenderer.");
        string expected = isLlorona ? "58cce391d4d687e4bb1074fb58742f5b" : "24442df61ac6846419f512f76761d18f";
        if (AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(animator.runtimeAnimatorController)) != expected)
            throw new InvalidOperationException(prefab.name + ": Animator Controller differs from the verified enemy package. Assign the original working variant.");
        if (isLlorona)
        {
            var waveProperty = new SerializedObject(patrol).FindProperty("wavePrefab");
            var wave = waveProperty != null ? waveProperty.objectReferenceValue as SonicWave : null;
            if (wave == null) throw new InvalidOperationException("Llorona has no SonicWave prefab.");
            var frames = new SerializedObject(wave).FindProperty("frames");
            if (frames == null || frames.arraySize == 0) throw new InvalidOperationException("Llorona wave has no frames.");
            for (int i = 0; i < frames.arraySize; i++)
                if (!(frames.GetArrayElementAtIndex(i).objectReferenceValue is Sprite))
                    throw new InvalidOperationException("Missing Llorona wave frame " + i);
        }
    }
    private void Rebuild()
    {
        int group = -1;
        try
        {
            if (arena == null || EditorUtility.IsPersistent(arena) || arena.player == null) throw new InvalidOperationException("Assign the existing scene coliseum and its Player.");
            Validate(esbirro, false); Validate(llorona, true);
            PrisonColiseum2D.SpawnLane ground = null;
            if (arena.lanes != null) foreach (var lane in arena.lanes)
                if (lane != null && lane.left != null && lane.right != null && lane.left.name == "GroundLeftSpawn") { ground = lane; break; }
            if (ground == null) throw new InvalidOperationException("GroundLeftSpawn / GroundRightSpawn lane is missing. No templates changed.");
            if (!string.IsNullOrEmpty(arena.gameObject.scene.path))
            {
                string folder = "Temp/restore/ColiseumEnemies/" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
                Directory.CreateDirectory(folder);
                File.Copy(arena.gameObject.scene.path, Path.Combine(folder, Path.GetFileName(arena.gameObject.scene.path)), true);
            }
            Undo.IncrementCurrentGroup(); group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Rebuild Coliseum Enemy Copies");
            Undo.RegisterFullObjectHierarchyUndo(arena.gameObject, "Rebuild private enemies");
            var old = arena.transform.Find("06_PrivateEnemyTemplates");
            if (old != null) old.name = "06_PreviousEnemyTemplates";
            var root = new GameObject("06_PrivateEnemyTemplates"); Undo.RegisterCreatedObjectUndo(root, "Create private template scope");
            root.transform.SetParent(arena.transform, false); root.SetActive(false);
            var floor = arena.transform.Find("02_PermanentFloor");
            if (floor == null || floor.GetComponent<Collider2D>() == null)
                throw new InvalidOperationException("Missing permanent arena floor collider.");
            int groundLayer = floor.gameObject.layer;
            var laneCopy = new PrisonColiseum2D.SpawnLane { left = ground.left, right = ground.right, leftWarning = ground.leftWarning, rightWarning = ground.rightWarning };
            laneCopy.leftEsbirro = Make(esbirro, root.transform, laneCopy, true, false, groundLayer);
            laneCopy.rightEsbirro = Make(esbirro, root.transform, laneCopy, false, false, groundLayer);
            laneCopy.leftLlorona = Make(llorona, root.transform, laneCopy, true, true, groundLayer);
            laneCopy.rightLlorona = Make(llorona, root.transform, laneCopy, false, true, groundLayer);
            arena.lanes = new[] { laneCopy };
            if (!ColiseumRepairTool.Configure(arena)) throw new InvalidOperationException("Room repair could not finish; scene edits reverted.");
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
            EditorUtility.SetDirty(arena); EditorSceneManager.MarkSceneDirty(arena.gameObject.scene); Undo.CollapseUndoOperations(group);
            EditorUtility.DisplayDialog("Coliseum Enemies", "Rebuilt 4 private enemy templates from the working variants and 2 native wave templates. Source prefabs unchanged. Ground route retained. Save Ctrl+S and test in Play Mode. Ctrl+Z reverts scene changes.", "OK");
        }
        catch (Exception ex)
        {
            if (group >= 0) Undo.RevertAllDownToGroup(group);
            EditorUtility.DisplayDialog("Coliseum Enemies", ex.Message, "OK");
        }
    }
    private GameObject Make(GameObject source, Transform root, PrisonColiseum2D.SpawnLane lane, bool left, bool isLlorona, int layer)
    {
        return PrisonColiseumBuilder.CreateEnemyTemplate(source, root, arena, lane.left, lane.right, left, isLlorona,
            "Ground_" + (left ? "Left" : "Right") + (isLlorona ? "Llorona" : "Esbirro"), arena.player, layer, isLlorona ? soul : null);
    }
}
#endif
