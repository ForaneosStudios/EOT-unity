#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class LiftLeverCallRepair
{
    [MenuItem("Tools/Echoes/Fix Lift Call At Lever")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { EditorUtility.DisplayDialog("Lift Repair", "Exit Play Mode first.", "OK"); return; }
        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Move lift call to lever");
        int repaired = 0;
        foreach (var mini in Object.FindObjectsByType<LiftLeverMinigame>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!mini.gameObject.scene.IsValid() || !mini.gameObject.scene.isLoaded) continue;
            var so = new SerializedObject(mini);
            var lever = so.FindProperty("leverPoint").objectReferenceValue as Transform;
            var bottom = so.FindProperty("bottomCallPoint").objectReferenceValue as Transform;
            if (lever == null) { Debug.LogWarning("Lift repair: Lever Point missing.", mini); continue; }
            if (bottom != null)
            {
                Undo.RecordObject(bottom, "Move lower call beside lever");
                bottom.position = lever.position;
                PrefabUtility.RecordPrefabInstancePropertyModifications(bottom);
            }
            else
            {
                Undo.RecordObject(mini, "Assign lower call to lever");
                so.FindProperty("bottomCallPoint").objectReferenceValue = lever;
                so.ApplyModifiedProperties();
                PrefabUtility.RecordPrefabInstancePropertyModifications(mini);
            }
            EditorSceneManager.MarkSceneDirty(mini.gameObject.scene); repaired++;
        }
        Undo.CollapseUndoOperations(group);
        EditorUtility.DisplayDialog("Lift Repair", "Lower call moved beside the lever on " + repaired + " lift(s). Save with Ctrl+S.", "OK");
    }
}
#endif
