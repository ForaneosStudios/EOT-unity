using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class SoulAbilityMenuBuilder
{
    private static readonly Color Ivory = new Color32(234, 219, 197, 255);
    private static readonly Color Muted = new Color32(193, 177, 165, 255);
    private static readonly Color Lavender = new Color32(200, 183, 224, 255);
    private static readonly Color Rule = new Color32(103, 79, 72, 255);

    [MenuItem("Tools/Echoes of the Throne/Create Soul Ability Menu")]
    private static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        Scene scene = SceneManager.GetActiveScene();
        SoulAbilityMenu existing = InScene<SoulAbilityMenu>(scene).FirstOrDefault();
        if (existing != null)
        {
            Selection.activeGameObject = existing.gameObject;
            Debug.Log("Soul Ability Menu already exists in this scene.", existing);
            return;
        }

        PlayerSoulAbsorption[] players = InScene<PlayerSoulAbsorption>(scene);
        PlayerSoulAbsorption player = players.Length == 1 ? players[0] :
            Selection.activeGameObject != null
                ? Selection.activeGameObject.GetComponentInChildren<PlayerSoulAbsorption>(true)
                : null;
        if (player == null || player.gameObject.scene != scene)
        {
            Debug.LogError("Soul Ability Menu: open the game scene and select the Player with Player Soul Absorption.");
            return;
        }

        if (TMP_Settings.defaultFontAsset == null)
        {
            Debug.LogError("Soul Ability Menu: TextMeshPro needs a default font asset in this project.");
            return;
        }

        Sprite background, panel, normal, selected, unknown, close, wave, toastPlate;
        try
        {
            string artFolder = FindArtFolder();
            background = LoadSprite(artFolder, "AbilityMenu_Background");
            panel = LoadSprite(artFolder, "AbilityMenu_Panel");
            normal = LoadSprite(artFolder, "Slot_Normal");
            selected = LoadSprite(artFolder, "Slot_Selected");
            unknown = LoadSprite(artFolder, "Slot_Unknown");
            close = LoadSprite(artFolder, "Button_Close");
            wave = LoadSprite(artFolder, "Icon_ParalysisWave");
            toastPlate = LoadSprite(artFolder, "AbilityToast_Plate");
        }
        catch (InvalidOperationException error)
        {
            Debug.LogError(error.Message);
            return;
        }

        var root = new GameObject("SoulAbilityMenu", typeof(RectTransform), typeof(Canvas),
            typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 80;
        var scaler = root.GetComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600, 900);
        scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand;

        var component = root.AddComponent<SoulAbilityMenu>();
        var data = new SerializedObject(component);
        Bind(data, "soulAbsorption", player);
        MonoBehaviour pause = InScene<MonoBehaviour>(scene)
            .FirstOrDefault(item => item != null && item.GetType().Name == "PauseMenuController");
        Bind(data, "pauseMenuController", pause);
        Bind(data, "normalFrame", normal);
        Bind(data, "selectedFrame", selected);
        Bind(data, "unknownFrame", unknown);

        RectTransform screen = Stretch(root.transform, "MenuPanel");
        Bind(data, "menuPanel", screen.gameObject);
        ImageAt(Stretch(screen, "Background"), background, true);
        RectTransform layout = Center(screen, "Layout", 1600, 900);
        TextAt(layout, "Title", "HABILIDADES DE ALMA", 107, 59, 1100, 78, 58, Ivory);
        LineAt(layout, "HeaderLine", 109, 168, 1368);
        var closeImage = ImageAt(At(layout, "CloseButton", 1409, 72, 65, 65), close, true);
        Bind(data, "closeButton", ButtonOn(closeImage));
        TextAt(layout, "CollectionLabel", "HABILIDADES DESCUBIERTAS", 113, 204, 520, 40, 22, Muted);
        Bind(data, "discoveryCount", TextAt(layout, "DiscoveryCount", "0 / 6",
            654, 204, 94, 40, 23, Ivory, TextAlignmentOptions.MidlineRight));

        SerializedProperty slots = data.FindProperty("slots");
        slots.arraySize = 6;
        for (int i = 0; i < slots.arraySize; i++)
        {
            int x = 107 + i % 3 * 220;
            int y = 265 + i / 3 * 196;
            RectTransform slot = At(layout, "Slot" + (i + 1), x, y, 207, 174);
            var frame = ImageAt(slot, i == 0 ? selected : unknown, true);
            var icon = ImageAt(At(slot, "Icon", 63, 27, 81, 81), null);
            icon.preserveAspect = true;
            icon.enabled = false;
            var question = TextAt(slot, "Question", "?", 0, 18, 207, 129, 78, Muted, TextAlignmentOptions.Center);
            var status = TextAt(slot, "Status", "Equipada", 20, 113, 167, 36, 16, Lavender, TextAlignmentOptions.Center);
            status.enabled = false;

            SerializedProperty view = slots.GetArrayElementAtIndex(i);
            Bind(view, "button", ButtonOn(frame));
            Bind(view, "frame", frame);
            Bind(view, "icon", icon);
            Bind(view, "question", question);
            Bind(view, "status", status);
        }

        ImageAt(At(layout, "DetailsPanel", 806, 206, 675, 542), panel);
        RectTransform hidden = Stretch(layout, "UnknownDetails");
        Bind(data, "unknownDetails", hidden.gameObject);
        TextAt(hidden, "UnknownIcon", "?", 1045, 275, 197, 145, 100, Muted, TextAlignmentOptions.Center);
        LineAt(hidden, "UnknownLine", 912, 434, 463);
        TextAt(hidden, "UnknownName", "Habilidad desconocida", 852, 448, 582, 64, 34, Ivory, TextAlignmentOptions.Center);
        TextAt(hidden, "UnknownDescription", "Absorbe almas para descubrir habilidades.",
            852, 513, 582, 61, 21, Muted, TextAlignmentOptions.Center);

        RectTransform details = Stretch(layout, "KnownDetails");
        Bind(data, "knownDetails", details.gameObject);
        var detailIcon = ImageAt(At(details, "DetailIcon", 864, 257, 106, 104), wave);
        detailIcon.preserveAspect = true;
        Bind(data, "detailIcon", detailIcon);
        Bind(data, "detailName", TextAt(details, "Name", "Onda de La Llorona", 996, 262, 438, 54, 34, Ivory));
        Bind(data, "detailStatus", TextAt(details, "Status", "Equipada", 998, 313, 432, 38, 18, Lavender));
        LineAt(details, "DescriptionLine", 855, 385, 581);
        Bind(data, "detailDescription", TextAt(details, "Description", "", 860, 402, 576, 91, 23, Muted, TextAlignmentOptions.TopLeft));
        Bind(data, "detailEffectLabel", TextAt(details, "EffectLabel", "", 860, 518, 360, 51, 20, Muted));
        Bind(data, "detailEffectValue", TextAt(details, "EffectValue", "", 1210, 518, 226, 51, 20, Ivory, TextAlignmentOptions.MidlineRight));
        TextAt(details, "UsesLabel", "Usos restantes", 860, 570, 360, 51, 20, Muted);
        Bind(data, "detailUses", TextAt(details, "UsesValue", "", 1210, 570, 226, 51, 20, Ivory, TextAlignmentOptions.MidlineRight));
        TextAt(details, "ActivateLabel", "Activar", 860, 622, 360, 51, 20, Muted);
        Bind(data, "detailKey", TextAt(details, "ActivateValue", "F", 1210, 622, 226, 51, 20, Ivory, TextAlignmentOptions.MidlineRight));
        for (int i = 0; i < 3; i++) LineAt(details, "DetailLine" + i, 860, 522 + i * 52, 576);

        LineAt(layout, "FooterLine", 109, 786, 1368);
        TextAt(layout, "Navigate", "Flechas   Navegar", 112, 800, 382, 62, 20, Muted);
        TextAt(layout, "Back", "H   Volver", 1280, 800, 177, 62, 20, Muted, TextAlignmentOptions.MidlineRight);

        RectTransform toast = At(root.transform, "AbilityDiscoveryToast", 0, 0, 644, 106);
        toast.anchorMin = toast.anchorMax = new Vector2(0.5f, 1f);
        toast.anchoredPosition = new Vector2(-322f, -46f);
        ImageAt(toast, toastPlate);
        Bind(data, "toast", toast.gameObject);
        Bind(data, "toastName", TextAt(toast, "AbilityName", "", 33, 13, 578, 38, 28, Ivory, TextAlignmentOptions.Center));
        TextAt(toast, "Hint", "H · Ver información de habilidad", 33, 52, 578, 35, 20, Lavender, TextAlignmentOptions.Center);

        SerializedProperty abilities = data.FindProperty("abilities");
        abilities.arraySize = 1;
        SerializedProperty first = abilities.GetArrayElementAtIndex(0);
        first.FindPropertyRelative("id").stringValue = "llorona-wave";
        first.FindPropertyRelative("displayName").stringValue = "Onda de La Llorona";
        first.FindPropertyRelative("description").stringValue = "Lanza una onda que paraliza al primer enemigo que alcanza.";
        first.FindPropertyRelative("effectLabel").stringValue = "Duración de la parálisis";
        first.FindPropertyRelative("effectValue").stringValue = "1,25 s";
        first.FindPropertyRelative("activateKey").stringValue = "F";
        Bind(first, "icon", wave);
        data.ApplyModifiedPropertiesWithoutUndo();

        details.gameObject.SetActive(false);
        toast.gameObject.SetActive(false);
        screen.gameObject.SetActive(false);
        Undo.RegisterCreatedObjectUndo(root, "Create Soul Ability Menu");
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root;
    }

    private static T[] InScene<T>(Scene scene) where T : Component
    {
        return scene.GetRootGameObjects().SelectMany(item => item.GetComponentsInChildren<T>(true)).ToArray();
    }

    private static string FindArtFolder()
    {
        foreach (string guid in AssetDatabase.FindAssets("SoulAbilityMenuBuilder t:MonoScript", new[] { "Assets" }))
        {
            string scriptPath = AssetDatabase.GUIDToAssetPath(guid);
            if (!scriptPath.EndsWith("/Editor/SoulAbilityMenuBuilder.cs", StringComparison.OrdinalIgnoreCase))
                continue;
            string sibling = scriptPath.Substring(0, scriptPath.LastIndexOf("/Editor/", StringComparison.OrdinalIgnoreCase)) + "/Art";
            if (AssetDatabase.IsValidFolder(sibling)) return sibling;
        }

        string[] toastPlates = FindPngs("AbilityToast_Plate");
        if (toastPlates.Length == 1)
            return toastPlates[0].Substring(0, toastPlates[0].LastIndexOf('/'));
        return null;
    }

    private static string[] FindPngs(string name)
    {
        return AssetDatabase.FindAssets(name, new[] { "Assets" })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(path => string.Equals(Path.GetFileName(path), name + ".png", StringComparison.OrdinalIgnoreCase))
            .Distinct()
            .ToArray();
    }

    private static Sprite LoadSprite(string artFolder, string name)
    {
        string path = artFolder != null ? artFolder + "/" + name + ".png" : null;
        if (path == null || AssetImporter.GetAtPath(path) is not TextureImporter)
        {
            string[] matches = FindPngs(name);
            if (matches.Length == 0)
                throw new InvalidOperationException(
                    $"Soul Ability Menu: falta {name}.png. Extrae y copia la carpeta Art del ZIP dentro de Assets.");
            if (matches.Length > 1)
                throw new InvalidOperationException(
                    $"Soul Ability Menu: hay varias copias de {name}.png. Coloca el Art de este ZIP junto a Editor en la carpeta del menú.");
            path = matches[0];
        }
        if (AssetImporter.GetAtPath(path) is not TextureImporter importer)
            throw new InvalidOperationException("Soul Ability Menu: Unity no pudo leer la textura " + path);
        if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path)
            ?? throw new InvalidOperationException("Soul Ability Menu: could not import " + path);
    }

    private static void Bind(SerializedObject obj, string field, UnityEngine.Object value) =>
        obj.FindProperty(field).objectReferenceValue = value;
    private static void Bind(SerializedProperty obj, string field, UnityEngine.Object value) =>
        obj.FindPropertyRelative(field).objectReferenceValue = value;

    private static RectTransform Rect(Transform parent, string name)
    {
        var node = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)node.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static RectTransform Stretch(Transform parent, string name)
    {
        RectTransform rect = Rect(parent, name);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    private static RectTransform Center(Transform parent, string name, float w, float h)
    {
        RectTransform rect = Rect(parent, name);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(w, h);
        return rect;
    }

    private static RectTransform At(Transform parent, string name, float x, float y, float w, float h)
    {
        RectTransform rect = Rect(parent, name);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(w, h);
        return rect;
    }

    private static UnityEngine.UI.Image ImageAt(RectTransform rect, Sprite sprite, bool raycast = false)
    {
        var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
        image.sprite = sprite;
        image.raycastTarget = raycast;
        return image;
    }

    private static UnityEngine.UI.Button ButtonOn(UnityEngine.UI.Image image)
    {
        var button = image.gameObject.AddComponent<UnityEngine.UI.Button>();
        button.targetGraphic = image;
        button.transition = UnityEngine.UI.Selectable.Transition.None;
        button.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
        return button;
    }

    private static void LineAt(Transform parent, string name, float x, float y, float width)
    {
        ImageAt(At(parent, name, x, y, width, 1), null).color = Rule;
    }

    private static TextMeshProUGUI TextAt(Transform parent, string name, string value,
        float x, float y, float w, float h, float size, Color color,
        TextAlignmentOptions alignment = TextAlignmentOptions.MidlineLeft)
    {
        var text = At(parent, name, x, y, w, h).gameObject.AddComponent<TextMeshProUGUI>();
        text.font = TMP_Settings.defaultFontAsset;
        text.text = value;
        text.fontSize = size;
        text.alignment = alignment;
        text.color = color;
        text.raycastTarget = false;
        return text;
    }
}
