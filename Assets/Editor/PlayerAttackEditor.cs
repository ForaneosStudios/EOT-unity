using UnityEditor;
using UnityEngine;

// Editor-only tool. Place in Assets/Editor, NOT on a GameObject.
[CustomEditor(typeof(PlayerAttack))]
public class PlayerAttackEditor : Editor
{
    private SerializedProperty attack1Offset;
    private SerializedProperty attack1Radius;
    private SerializedProperty attack2Offset;
    private SerializedProperty attack2Radius;

    private bool editAttack2 = true;

    private void OnEnable()
    {
        attack1Offset = serializedObject.FindProperty("attackOffset");
        attack1Radius = serializedObject.FindProperty("attackRadius");
        attack2Offset = serializedObject.FindProperty("attack2Offset");
        attack2Radius = serializedObject.FindProperty("attack2Radius");
    }

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Move Attack Hitboxes", EditorStyles.boldLabel);
        editAttack2 = GUILayout.Toolbar(editAttack2 ? 1 : 0,
            new[] { "Move Attack 1 (Cyan)", "Move Attack 2 (Yellow)" }) == 1;
        EditorGUILayout.HelpBox(
            "Select Player, then drag the colored dot in Scene. " +
            "Only the selected hitbox is movable. Change Attack Radius in Inspector.",
            MessageType.Info);
    }

    private void OnSceneGUI()
    {
        if (attack1Offset == null || attack1Radius == null ||
            attack2Offset == null || attack2Radius == null)
            return;

        serializedObject.Update();
        PlayerAttack player = (PlayerAttack)target;
        Vector3 origin = player.transform.position;

        float direction = 1f;
        if (Application.isPlaying)
        {
            PlayerMovement movement = player.GetComponent<PlayerMovement>();
            if (movement != null)
                direction = movement.FacingDirection < 0 ? -1f : 1f;
        }

        // Draw both hitboxes for reference.
        DrawCircle(origin, attack1Offset.vector2Value, attack1Radius.floatValue,
            direction, Color.cyan);
        DrawCircle(origin, attack2Offset.vector2Value, attack2Radius.floatValue,
            direction, Color.yellow);

        SerializedProperty chosenOffset = editAttack2 ? attack2Offset : attack1Offset;
        Color selectedColor = editAttack2 ? Color.yellow : Color.cyan;
        Vector3 center = Center(origin, chosenOffset.vector2Value, direction);

        Handles.color = selectedColor;
        Handles.Label(center + Vector3.up * 0.28f,
            editAttack2 ? "Attack 2 - drag dot" : "Attack 1 - drag dot");

        float size = HandleUtility.GetHandleSize(center) * 0.12f;
        EditorGUI.BeginChangeCheck();
        Vector3 newCenter = Handles.FreeMoveHandle(
            center, size, Vector3.zero, Handles.SphereHandleCap);

        if (EditorGUI.EndChangeCheck())
        {
            chosenOffset.vector2Value = new Vector2(
                (newCenter.x - origin.x) / direction,
                newCenter.y - origin.y);
            serializedObject.ApplyModifiedProperties();
            SceneView.RepaintAll();
        }
    }

    private static Vector3 Center(Vector3 origin, Vector2 offset, float direction)
    {
        return new Vector3(origin.x + offset.x * direction,
            origin.y + offset.y, origin.z);
    }

    private static void DrawCircle(Vector3 origin, Vector2 offset,
        float radius, float direction, Color color)
    {
        Handles.color = color;
        Handles.DrawWireDisc(Center(origin, offset, direction),
            Vector3.forward, Mathf.Max(0f, radius));
    }
}
