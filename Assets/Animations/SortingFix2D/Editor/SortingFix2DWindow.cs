using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Echoes.SortingFix2D;

namespace Echoes.SortingFix2D.Editor
{
    public sealed class SortingFix2DWindow : EditorWindow
    {
        [SerializeField] private Transform playerRoot;
        [SerializeField] private Transform playerFeet;
        [SerializeField] private Transform elevatorFrontRoot;
        [SerializeField] private Transform elevatorSortPoint;
        [SerializeField] private Transform savePointVisualRoot;
        [SerializeField] private string characterLayer = "Characters";
        [SerializeField] private string behindLayer = "Background";
        [SerializeField] private float orderPrecision = 100f;

        [MenuItem("Tools/Echoes/Sorting Fix 2D")]
        private static void Open()
        {
            GetWindow<SortingFix2DWindow>("Sorting Fix 2D");
        }

        private void OnGUI()
        {
            EditorGUILayout.HelpBox(
                "Assign the scene objects, then press Apply. The player and elevator front are sorted by their anchor height. The save point visual stays behind the Characters layer.",
                MessageType.Info);

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Player", EditorStyles.boldLabel);
            playerRoot = (Transform)EditorGUILayout.ObjectField("Player Root", playerRoot, typeof(Transform), true);
            playerFeet = (Transform)EditorGUILayout.ObjectField("Feet Sort Point", playerFeet, typeof(Transform), true);

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Elevator", EditorStyles.boldLabel);
            elevatorFrontRoot = (Transform)EditorGUILayout.ObjectField("Front Visual Root", elevatorFrontRoot, typeof(Transform), true);
            elevatorSortPoint = (Transform)EditorGUILayout.ObjectField("Front Edge Sort Point", elevatorSortPoint, typeof(Transform), true);

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Save Point", EditorStyles.boldLabel);
            savePointVisualRoot = (Transform)EditorGUILayout.ObjectField("Visual Root Only", savePointVisualRoot, typeof(Transform), true);

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("Sorting", EditorStyles.boldLabel);
            characterLayer = DrawLayerPopup("Character Layer", characterLayer);
            behindLayer = DrawLayerPopup("Behind Layer", behindLayer);
            orderPrecision = Mathf.Max(1f, EditorGUILayout.FloatField("Y Order Precision", orderPrecision));

            EditorGUILayout.HelpBox(
                "Create empty child Transforms for the sort points if needed. Put the player's point at the feet and the elevator point at the top/front edge of its platform. The elevator front must be a separate visual from its chains and rear structure. Exclude the [E] prompt from the save point visual root.",
                MessageType.Warning);

            using (new EditorGUI.DisabledScope(!CanApply()))
            {
                if (GUILayout.Button("Apply Sorting Fix", GUILayout.Height(32)))
                    ApplyFix();
            }
        }

        private string DrawLayerPopup(string label, string current)
        {
            string[] names = SortingLayer.layers.Select(layer => layer.name).ToArray();
            if (names.Length == 0)
                return current;

            int index = System.Array.IndexOf(names, current);
            if (index < 0)
                index = 0;
            return names[EditorGUILayout.Popup(label, index, names)];
        }

        private bool CanApply()
        {
            return playerRoot != null && playerFeet != null &&
                   elevatorFrontRoot != null && elevatorSortPoint != null &&
                   savePointVisualRoot != null;
        }

        private void ApplyFix()
        {
            string[] availableLayers = SortingLayer.layers.Select(layer => layer.name).ToArray();
            if (!availableLayers.Contains(characterLayer) || !availableLayers.Contains(behindLayer))
            {
                EditorUtility.DisplayDialog("Sorting Fix 2D", "Choose existing Sorting Layers for Character Layer and Behind Layer.", "OK");
                return;
            }

            SortingLayer character = SortingLayer.layers.FirstOrDefault(layer => layer.name == characterLayer);
            SortingLayer behind = SortingLayer.layers.FirstOrDefault(layer => layer.name == behindLayer);

            if (behind.value >= character.value)
            {
                EditorUtility.DisplayDialog("Sorting Fix 2D", "Behind Layer must be listed below Character Layer in Project Settings > Tags and Layers > Sorting Layers.", "OK");
                return;
            }

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Apply Sorting Fix 2D");
            int undoGroup = Undo.GetCurrentGroup();

            ConfigureYSortedObject(playerRoot.gameObject, playerFeet, characterLayer, 1);
            ConfigureYSortedObject(elevatorFrontRoot.gameObject, elevatorSortPoint, characterLayer, 0);
            ConfigureBehindObject(savePointVisualRoot.gameObject, behindLayer);

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(playerRoot.gameObject.scene);
            EditorSceneManager.MarkSceneDirty(elevatorFrontRoot.gameObject.scene);
            EditorSceneManager.MarkSceneDirty(savePointVisualRoot.gameObject.scene);
            EditorUtility.DisplayDialog("Sorting Fix 2D", "Sorting was applied. Save the scene and test the player below and on the elevator.", "OK");
        }

        private void ConfigureYSortedObject(GameObject target, Transform sortPoint, string layerName, int tieOffset)
        {
            SortingGroup group = target.GetComponent<SortingGroup>();
            if (group == null)
                group = Undo.AddComponent<SortingGroup>(target);
            Undo.RecordObject(group, "Set Sorting Group");
            group.sortingLayerName = layerName;
            group.sortingOrder = 0;

            YSortByAnchor2D ySort = target.GetComponent<YSortByAnchor2D>();
            if (ySort == null)
                ySort = Undo.AddComponent<YSortByAnchor2D>(target);
            Undo.RecordObject(ySort, "Set Y Sort");
            ySort.sortPoint = sortPoint;
            ySort.orderPrecision = orderPrecision;
            ySort.orderOffset = tieOffset;
            EditorUtility.SetDirty(group);
            EditorUtility.SetDirty(ySort);
        }

        private void ConfigureBehindObject(GameObject target, string layerName)
        {
            SortingGroup group = target.GetComponent<SortingGroup>();
            if (group == null)
                group = Undo.AddComponent<SortingGroup>(target);
            Undo.RecordObject(group, "Set Save Point Sorting");
            group.sortingLayerName = layerName;
            group.sortingOrder = 0;
            EditorUtility.SetDirty(group);
        }
    }
}
