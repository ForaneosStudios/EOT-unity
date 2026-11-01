using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Slider))]
public class HealthBarTheme : MonoBehaviour
{
    [SerializeField] private Sprite frameSprite;

    [ContextMenu("Apply Gothic Design")]
    private void ApplyDesign()
    {
        Slider slider = GetComponent<Slider>();
        RectTransform root = GetComponent<RectTransform>();

        if (frameSprite == null || slider.fillRect == null)
        {
            Debug.LogError("Assign Frame Sprite and keep the Slider Fill Rect assigned.", this);
            return;
        }

        RectTransform fillArea = slider.fillRect.parent as RectTransform;
        if (fillArea == null || fillArea == root)
        {
            Debug.LogError("Keep the hierarchy HealthBar > Fill Area > Fill.", this);
            return;
        }

        root.anchorMin = root.anchorMax = new Vector2(0f, 1f);
        root.pivot = new Vector2(0f, 1f);
        root.anchoredPosition3D = new Vector3(20f, -12f, 0f);
        root.localScale = Vector3.one;
        root.localRotation = Quaternion.identity;
        root.sizeDelta = new Vector2(480f, 160f);

        SetSlot(fillArea);

        Transform background = transform.Find("Background");
        if (background != null)
        {
            SetSlot(background.GetComponent<RectTransform>());
            Image image = background.GetComponent<Image>();
            if (image != null)
            {
                image.sprite = null;
                image.type = Image.Type.Simple;
                image.color = new Color32(15, 11, 12, 255);
                image.raycastTarget = false;
            }
        }

        RectTransform fill = slider.fillRect;
        fill.localScale = Vector3.one;
        fill.localRotation = Quaternion.identity;
        fill.offsetMin = fill.offsetMax = Vector2.zero;
        Image fillImage = fill.GetComponent<Image>();
        if (fillImage != null)
        {
            fillImage.sprite = null;
            fillImage.type = Image.Type.Simple;
            fillImage.color = new Color32(181, 18, 27, 255);
            fillImage.raycastTarget = false;
        }

        Transform existing = transform.Find("Frame");
        GameObject frame = existing != null
            ? existing.gameObject
            : new GameObject("Frame", typeof(RectTransform), typeof(Image));
        frame.transform.SetParent(transform, false);
        frame.transform.SetAsLastSibling();
        RectTransform rect = frame.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
        rect.localRotation = Quaternion.identity;
        Image frameImage = frame.GetComponent<Image>();
        frameImage.sprite = frameSprite;
        frameImage.type = Image.Type.Simple;
        frameImage.color = Color.white;
        frameImage.raycastTarget = false;

        slider.interactable = false;
        slider.transition = Selectable.Transition.None;
        if (slider.handleRect != null)
            slider.handleRect.gameObject.SetActive(false);
        slider.handleRect = null;
        slider.targetGraphic = null;
        slider.direction = Slider.Direction.LeftToRight;

        // Refresh the Slider after applying the new layout.
        float oldValue = slider.value;
        slider.SetValueWithoutNotify(oldValue == slider.minValue ? slider.maxValue : slider.minValue);
        slider.SetValueWithoutNotify(oldValue);
    }

    private static void SetSlot(RectTransform rect)
    {
        if (rect == null) return;
        // Matches the transparent opening in the supplied HealthBarFrame.png.
        rect.anchorMin = new Vector2(0.218f, 0.379f);
        rect.anchorMax = new Vector2(0.892f, 0.478f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
        rect.localRotation = Quaternion.identity;
    }
}

