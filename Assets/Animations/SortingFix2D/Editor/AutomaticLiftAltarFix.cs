using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
namespace Echoes.SortingFix2D.Editor
{
    public static class AutomaticLiftAltarFix
    {
        [MenuItem("Tools/Echoes/Fix Lift And Save Altar Automatically")]
        static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { EditorUtility.DisplayDialog("Sorting Fix", "Exit Play Mode first.", "OK"); return; }
            var all = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(x => x != null && x.gameObject.scene.IsValid() && x.gameObject.scene.isLoaded).ToArray();
            var lifts = all.Where(x => x.GetType().Name == "MechanismLift2D").ToArray();
            if (lifts.Length == 0) { EditorUtility.DisplayDialog("Sorting Fix", "No MechanismLift2D found in the loaded scenes. Open Chapter01 first.", "OK"); return; }
            Undo.IncrementCurrentGroup(); int undo = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Fix lift and altar draw order");
            int fixedCount = 0;
            foreach (var lift in lifts)
            {
                var settings = new SerializedObject(lift);
                var player = settings.FindProperty("player")?.objectReferenceValue as Rigidbody2D;
                var collider = settings.FindProperty("playerCollider")?.objectReferenceValue as Collider2D;
                var deck = settings.FindProperty("deckCollider")?.objectReferenceValue as Collider2D;
                var platform = lift.GetComponent<SpriteRenderer>();
                if (player == null || collider == null || deck == null || platform == null)
                { Debug.LogWarning("Sorting Fix: lift references missing; skipped " + lift.name, lift); continue; }
                var visuals = player.GetComponentsInChildren<SpriteRenderer>(true);
                var animator = player.GetComponentInChildren<Animator>(true);
                var body = animator != null ? animator.GetComponent<SpriteRenderer>() : null;
                if (body == null) body = visuals.Where(x => x.sprite != null).OrderByDescending(x => x.bounds.size.sqrMagnitude).FirstOrDefault();
                if (body == null) { Debug.LogWarning("Sorting Fix: no player body sprite found.", player); continue; }
                var group = body.GetComponentsInParent<SortingGroup>(true).LastOrDefault(x => x.enabled);
                foreach (var legacy in all.Where(x => x.GetType().Name == "YSortByAnchor2D" &&
                    (x.transform == player.transform || x.transform == lift.transform || x.transform.IsChildOf(player.transform))))
                { Undo.RecordObject(legacy, "Disable previous Y sorting"); legacy.enabled = false; PrefabUtility.RecordPrefabInstancePropertyModifications(legacy); }
                var fix = lift.GetComponent<LiftAltarDrawOrder2D>();
                if (fix == null) fix = Undo.AddComponent<LiftAltarDrawOrder2D>(lift.gameObject);
                Undo.RecordObject(fix, "Configure automatic sorting");
                fix.playerVisual = body; fix.playerGroup = group; fix.playerCollider = collider;
                fix.deck = deck; fix.platform = platform;
                fix.platformGroup = platform.GetComponentsInParent<SortingGroup>(true).LastOrDefault(x => x.enabled);
                var altars = all.Where(x => x.GetType().Name == "SaveAltar" && x.gameObject.scene == lift.gameObject.scene).ToArray();
                fix.altarVisuals = altars.SelectMany(x => x.GetComponentsInChildren<SpriteRenderer>(true)).ToArray();
                fix.altarGroups = altars.SelectMany(x => x.GetComponentsInChildren<SortingGroup>(true)).Distinct().ToArray();
                foreach (var r in fix.altarVisuals) Undo.RecordObject(r, "Altar order");
                foreach (var g in fix.altarGroups) Undo.RecordObject(g, "Altar group order");
                Undo.RecordObject(platform, "Lift order");
                if (fix.platformGroup != null) Undo.RecordObject(fix.platformGroup, "Lift group order");
                fix.Refresh();
                foreach (var r in fix.altarVisuals) PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                foreach (var g in fix.altarGroups) PrefabUtility.RecordPrefabInstancePropertyModifications(g);
                PrefabUtility.RecordPrefabInstancePropertyModifications(platform);
                if (fix.platformGroup != null) PrefabUtility.RecordPrefabInstancePropertyModifications(fix.platformGroup);
                PrefabUtility.RecordPrefabInstancePropertyModifications(fix);
                EditorUtility.SetDirty(fix); EditorSceneManager.MarkSceneDirty(lift.gameObject.scene); fixedCount++;
            }
            Undo.CollapseUndoOperations(undo);
            EditorUtility.DisplayDialog("Sorting Fix", "Configured lifts: " + fixedCount + ". Save the scene with Ctrl+S. Check the Console if a lift was skipped.", "OK");
        }
    }
}
