using System;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

internal static class SoulPromptLayout
{
    private const string MenuPath = "Tools/Echoes of the Throne/Style Soul Prompt";
    private const string UndoName = "Style Soul Prompt";
    private static readonly Color Ivory = new Color32(237, 219, 192, 255);
    private static readonly Color Muted = new Color32(182, 162, 145, 255);

    [MenuItem(MenuPath)]
    private static void StyleSelectedPrompt()
    {
        GameObject selected = Selection.activeGameObject;
        PlayerSoulAbsorption absorption = selected != null
            ? selected.GetComponent<PlayerSoulAbsorption>() : null;
        if (absorption == null || EditorUtility.IsPersistent(absorption))
        {
            EditorUtility.DisplayDialog("Soul Prompt", "Selecciona en Hierarchy el PlaceholderBody que tiene Player Soul Absorption.", "OK");
            return;
        }

        SerializedObject configuration = new SerializedObject(absorption);
        GameObject panel = configuration.FindProperty("promptPanel").objectReferenceValue as GameObject;
        TMP_Text question = configuration.FindProperty("promptText").objectReferenceValue as TMP_Text;
        Button yes = configuration.FindProperty("confirmButton").objectReferenceValue as Button;
        Button no = configuration.FindProperty("cancelButton").objectReferenceValue as Button;
        RectTransform panelRect = panel != null ? panel.GetComponent<RectTransform>() : null;
        if (panelRect == null || panel.transform.parent == null || question == null || yes == null || no == null
            || !question.transform.IsChildOf(panel.transform) || !yes.transform.IsChildOf(panel.transform)
            || !no.transform.IsChildOf(panel.transform) || yes == no)
        {
            EditorUtility.DisplayDialog("Soul Prompt", "Asigna SoulPrompt, PromptText y los dos botones que están dentro del panel en Player Soul Absorption.", "OK");
            return;
        }

        Sprite frame = FindFrame();
        if (frame == null)
        {
            EditorUtility.DisplayDialog("Soul Prompt", "Importa SoulPrompt_Frame.png en Assets. Selecciónalo y configura Texture Type = Sprite (2D and UI), Sprite Mode = Single y Apply.", "OK");
            return;
        }

        Undo.IncrementCurrentGroup();
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(UndoName);

        Layout(panelRect, new Vector2(560, 232), Vector2.zero, new Vector2(0.5f, 0.5f));
        Image background = panel.GetComponent<Image>();
        if (background == null) background = Undo.AddComponent<Image>(panel);
        Undo.RecordObject(background, UndoName);
        background.sprite = frame;
        background.type = Image.Type.Simple;
        background.color = Color.white;
        background.preserveAspect = false;
        PrefabUtility.RecordPrefabInstancePropertyModifications(background);

        Layout(question.rectTransform, new Vector2(500, 94), new Vector2(0, 43), new Vector2(0.5f, 0.5f));
        StyleText(question, "¿Absorber el alma?", Ivory, 27);
        Undo.RecordObject(question, UndoName);
        question.enableAutoSizing = true;
        question.fontSizeMin = 16;
        question.fontSizeMax = 27;
        PrefabUtility.RecordPrefabInstancePropertyModifications(question);

        StyleButton(yes, "Sí", -83, new Color32(39, 35, 35, 255), question.font);
        StyleButton(no, "No", 83, new Color32(113, 31, 32, 255), question.font);

        TMP_Text controls = FindOrCreateText(panel.transform, "SoulPromptControls");
        Layout(controls.rectTransform, new Vector2(490, 25), new Vector2(0, -83), new Vector2(0.5f, 0.5f));
        StyleText(controls, "A / D  ·  ← / →  Elegir     ENTER  Confirmar", Muted, 15, question.font);

        TMP_Text hint = FindOrCreateText(panel.transform.parent, "SoulInteractHint");
        Layout(hint.rectTransform, new Vector2(420, 35), new Vector2(0, 100), new Vector2(0.5f, 0f));
        StyleText(hint, "[E]  Absorber alma", Ivory, 23, question.font);
        Undo.RecordObject(hint.gameObject, UndoName);
        hint.gameObject.SetActive(false);
        PrefabUtility.RecordPrefabInstancePropertyModifications(hint.gameObject);
        configuration.FindProperty("interactionHint").objectReferenceValue = hint;
        configuration.ApplyModifiedProperties();
        PrefabUtility.RecordPrefabInstancePropertyModifications(absorption);

        // Show the layout in the editor. PlayerSoulAbsorption hides it in Awake.
        Undo.RecordObject(panel, UndoName);
        panel.SetActive(true);
        PrefabUtility.RecordPrefabInstancePropertyModifications(panel);
        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(panel.scene);
        Selection.activeGameObject = panel;
    }

    [MenuItem(MenuPath, true)]
    private static bool CanStyleSelectedPrompt() => !EditorApplication.isPlayingOrWillChangePlaymode;

    private static Sprite FindFrame()
    {
        foreach (string guid in AssetDatabase.FindAssets("SoulPrompt_Frame t:Texture2D"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith("/SoulPrompt_Frame.png", StringComparison.OrdinalIgnoreCase)) continue;
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (sprite != null) return sprite;
        }
        return null;
    }

    private static TMP_Text FindOrCreateText(Transform parent, string name)
    {
        Transform child = parent.Find(name);
        if (child != null && child.TryGetComponent(out TMP_Text existing)) return existing;

        GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);
        Undo.RegisterCreatedObjectUndo(textObject, UndoName);
        return textObject.GetComponent<TextMeshProUGUI>();
    }

    private static void StyleButton(Button button, string title, float x, Color color, TMP_FontAsset font)
    {
        Layout((RectTransform)button.transform, new Vector2(138, 40), new Vector2(x, -36), new Vector2(0.5f, 0.5f));
        Undo.RecordObject(button, UndoName);
        Image image = button.GetComponent<Image>();
        if (image == null) image = Undo.AddComponent<Image>(button.gameObject);
        Undo.RecordObject(image, UndoName);
        image.sprite = null;
        image.type = Image.Type.Simple;
        image.color = color;
        image.raycastTarget = true;
        button.targetGraphic = image;
        button.transition = Selectable.Transition.None;
        PrefabUtility.RecordPrefabInstancePropertyModifications(image);
        PrefabUtility.RecordPrefabInstancePropertyModifications(button);

        TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
        if (label == null) label = FindOrCreateText(button.transform, "Label");
        Layout(label.rectTransform, new Vector2(128, 36), Vector2.zero, new Vector2(0.5f, 0.5f));
        StyleText(label, title, Ivory, 22, font);
    }

    private static void StyleText(TMP_Text text, string value, Color color, float size, TMP_FontAsset font = null)
    {
        Undo.RecordObject(text, UndoName);
        if (font != null) text.font = font;
        text.text = value;
        text.color = color;
        text.enableAutoSizing = false;
        text.fontSize = size;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        PrefabUtility.RecordPrefabInstancePropertyModifications(text);
    }

    private static void Layout(RectTransform rect, Vector2 size, Vector2 position, Vector2 anchor)
    {
        Undo.RecordObject(rect, UndoName);
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.localRotation = Quaternion.identity;
        rect.localScale = Vector3.one;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        PrefabUtility.RecordPrefabInstancePropertyModifications(rect);
    }
}
