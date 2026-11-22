#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ColiseumRepairTool
{
    [MenuItem("Tools/Prison Coliseum/Repair Selected Coliseum")]
    private static void Repair()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Message("Exit Play Mode first."); return; }
        var arena = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<PrisonColiseum2D>() : null;
        if (arena == null || EditorUtility.IsPersistent(arena)) { Message("Select PrisonColiseum_Survival in Hierarchy."); return; }
        if (!string.IsNullOrEmpty(arena.gameObject.scene.path))
        {
            string path = "Temp/restore/ColiseumRepair/" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss_fff"); Directory.CreateDirectory(path);
            File.Copy(arena.gameObject.scene.path, Path.Combine(path, Path.GetFileName(arena.gameObject.scene.path)), true);
        }
        Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Repair Coliseum Presentation And Visibility");
        Undo.RegisterFullObjectHierarchyUndo(arena.gameObject, "Repair existing coliseum");
        if (Configure(arena))
        {
            EditorSceneManager.MarkSceneDirty(arena.gameObject.scene); Undo.CollapseUndoOperations(group);
            Message("Repaired existing room: local enemy references, Simple main sprites, supported balcony, animated portcullises and camera shots, plus sound. Save Ctrl+S. Test in Play Mode. Doors, platforms, duration and destinations were preserved. Ctrl+Z reverts scene changes.");
        }
        else Undo.RevertAllDownToGroup(group);
    }
    public static bool Configure(PrisonColiseum2D arena)
    {
        if (arena == null || arena.playerLock == null || arena.playerLock.animator == null)
        { Message("Assign Player Lock > Animator to the actual player Animator (PlaceholderBody)."); return false; }
        var reference = arena.playerLock.animator.GetComponent<SpriteRenderer>();
        if (reference == null) reference = arena.playerLock.animator.GetComponentInChildren<SpriteRenderer>(true);
        var backdrop = arena.transform.Find("01_Background/PrisonColiseumBackdrop");
        var backgroundRenderer = backdrop != null ? backdrop.GetComponent<SpriteRenderer>() : null;
        if (reference == null || backgroundRenderer == null || backgroundRenderer.sharedMaterial == null)
        { Message("Missing Player SpriteRenderer or the room backdrop/material."); return false; }
        string[] names = { "Coliseum_Gate_Close.wav", "Coliseum_Gate_Open.wav", "Coliseum_Spawn.wav", "Coliseum_Jailer.wav", "Coliseum_Escape.wav", "Coliseum_Countdown.wav" };
        var clips = new AudioClip[names.Length];
        for (int i = 0; i < names.Length; i++)
        {
            clips[i] = FindClip(arena, names[i]);
            if (clips[i] == null) { Message("Copy the new Audio folder from the ZIP and wait for import. Missing " + names[i]); return false; }
        }
        var visibility = arena.GetComponent<ColiseumVisibility2D>();
        if (visibility == null) visibility = Undo.AddComponent<ColiseumVisibility2D>(arena.gameObject);
        visibility.arena = arena; visibility.unlitMaterial = backgroundRenderer.sharedMaterial;
        visibility.sortingLayerID = reference.sortingLayerID; visibility.actorOrder = 20; visibility.useUnlitSprites = true; arena.visibility = visibility;
        // One common layer guarantees Default-layer enemies cannot hide behind the room.
        foreach (var r in arena.GetComponentsInChildren<SpriteRenderer>(true)) r.sortingLayerID = reference.sortingLayerID;
        var templates = arena.transform.Find("06_PrivateEnemyTemplates");
        int count = 0;
        if (templates != null)
        {
            templates.gameObject.SetActive(false);
            foreach (var link in templates.GetComponentsInChildren<ColiseumEnemyLink2D>(true))
            {
                link.arena = arena;
                MonoBehaviour patrol = link.GetComponent<LloronaPatrol>();
                if (patrol == null) patrol = link.GetComponent<EnemyPatrol>();
                Animator animator = null;
                if (patrol != null)
                { var p = new SerializedObject(patrol).FindProperty("patrolAnimator"); if (p != null) animator = p.objectReferenceValue as Animator; }
                if (animator != null && !animator.transform.IsChildOf(link.transform)) animator = null;
                if (animator == null) animator = link.GetComponentInChildren<Animator>(true);
                if (animator != null)
                { link.mainSprite = animator.GetComponent<SpriteRenderer>(); if (link.mainSprite == null) link.mainSprite = animator.GetComponentInChildren<SpriteRenderer>(true); }
                if (link.mainSprite == null) { Message("Cannot find the actual SpriteRenderer on enemy template " + link.name); return false; }
                link.mainSprite.enabled = true;
                link.mainSprite.drawMode = SpriteDrawMode.Simple;
                if (patrol != null)
                {
                    var ps = new SerializedObject(patrol);
                    var ap = ps.FindProperty("patrolAnimator"); if (ap != null) ap.objectReferenceValue = animator;
                    var vp = ps.FindProperty("visual");
                    if (vp != null && vp.objectReferenceValue is Transform vt && !vt.IsChildOf(link.transform)) vp.objectReferenceValue = animator.transform;
                    ps.ApplyModifiedPropertiesWithoutUndo();
                }
                foreach (var paralysis in link.GetComponentsInChildren<EnemyParalysis>(true))
                {
                    var ps = new SerializedObject(paralysis);
                    var ap = ps.FindProperty("enemyAnimator"); if (ap != null) ap.objectReferenceValue = animator;
                    var bp = ps.FindProperty("enemyBehaviour"); if (bp != null) bp.objectReferenceValue = patrol;
                    ps.ApplyModifiedPropertiesWithoutUndo();
                }
                var body = link.GetComponent<Rigidbody2D>(); if (body != null) { body.simulated = true; body.bodyType = RigidbodyType2D.Dynamic; }
                var capsule = link.GetComponent<CapsuleCollider2D>(); if (capsule != null) capsule.enabled = true;
                link.gameObject.SetActive(true); EditorUtility.SetDirty(link); count++;
            }
        }
        if (count == 0) { Message("No private enemy templates found. This repair expects the room generated by Prison Coliseum. Keep its 06_PrivateEnemyTemplates group."); return false; }
        backdrop.localPosition = new Vector3(backdrop.localPosition.x, 6f, backdrop.localPosition.z);
        var balcony = arena.transform.Find("04_JailerBalcony");
        if (balcony != null) balcony.localPosition = new Vector3(balcony.localPosition.x, 6f, balcony.localPosition.z);
        arena.openingLines = new[] { "Has abierto puertas que debieron seguir cerradas.", "Creíste que nadie había oído tus pasos... Qué ingenuo.", "¡Bajen las rejas! Quiero verlo caer." };
        arena.endingLines = new[] { "¡Maldita sea! ¡Apartaos!", "¡No dejaré que me alcances!" };
        if (arena.ui != null) { arena.ui.dialogueCenterY = 245f; EditorUtility.SetDirty(arena.ui); }
        var camera = arena.GetComponent<ColiseumRoomCamera2D>();
        if (camera != null) { camera.gameplaySize = 7.5f; camera.jailerSize = 5.5f; camera.followSpeed = 6f; EditorUtility.SetDirty(camera); }
        var sounds = arena.GetComponent<ColiseumAudio2D>(); if (sounds == null) sounds = Undo.AddComponent<ColiseumAudio2D>(arena.gameObject);
        sounds.arena = arena; sounds.gateClose = clips[0]; sounds.gateOpen = clips[1]; sounds.spawnWarning = clips[2]; sounds.jailerStinger = clips[3]; sounds.escapeFootsteps = clips[4]; sounds.lastSeconds = clips[5]; arena.sounds = sounds;
        if (!ColiseumArchitectureRepair.Apply(arena, backgroundRenderer.sharedMaterial, reference.sortingLayerID)) return false;
        ColiseumVisualAudit.WriteReport(arena);
        EditorUtility.SetDirty(visibility); EditorUtility.SetDirty(sounds); EditorUtility.SetDirty(arena);
        return true;
    }
    private static AudioClip FindClip(PrisonColiseum2D arena, string name)
    {
        string script = AssetDatabase.GetAssetPath(MonoScript.FromMonoBehaviour(arena));
        string near = (Path.GetDirectoryName(Path.GetDirectoryName(script)) + "/Audio/" + name).Replace('\\', '/');
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(near); if (clip != null) return clip;
        foreach (string guid in AssetDatabase.FindAssets(Path.GetFileNameWithoutExtension(name) + " t:AudioClip", new[] { "Assets" }))
        { string path = AssetDatabase.GUIDToAssetPath(guid); if (Path.GetFileName(path) == name) return AssetDatabase.LoadAssetAtPath<AudioClip>(path); }
        return null;
    }
    private static void Message(string message) { EditorUtility.DisplayDialog("Coliseum Repair", message, "OK"); }
}
#endif
