using TMPro;
using UnityEngine;
using UnityEngine.UI;

public static class AccountMenuBuilder
{
    static readonly Color Ink = new Color32(15, 13, 14, 255);
    static readonly Color Bone = new Color32(239, 222, 198, 255);
    static readonly Color Gold = new Color32(190, 145, 94, 255);
    static readonly Color Muted = new Color32(181, 168, 155, 255);
    static readonly Color Red = new Color32(100, 31, 30, 255);

    public static void Build(AccountMenuController c)
    {
        RectTransform shade = Rect(c.transform, "AccountOverlay", 0, 0, 1366, 768);
        Stretch(shade);
        var dim = shade.gameObject.AddComponent<UnityEngine.UI.Image>();
        dim.color = new Color(0, 0, 0, .82f);
        shade.gameObject.AddComponent<CanvasGroup>();
        c.panel = shade.gameObject;
        RectTransform card = Rect(shade, "AccountCard", 0, 0, 1120, 680);
        card.anchorMin = card.anchorMax = card.pivot = new Vector2(.5f, .5f);
        card.anchoredPosition = Vector2.zero;
        var bg = card.gameObject.AddComponent<UnityEngine.UI.Image>();
        bg.sprite = c.settings.frameBackground;
        bg.color = bg.sprite != null ? Color.white : Ink;
        Text(c, card, "GameTitle", c.settings.gameTitle.ToUpperInvariant(), 54, 35, 960, 44, 30, Bone, true);
        Text(c, card, "Subtitle", "TU ALMA. TU LEGADO.", 56, 83, 930, 24, 15, Gold);
        Line(card, "HeaderRule", 56, 119, 1008, 1);
        c.back = Button(c, card, "CloseButton", "VOLVER", 963, 39, 103, 36, false);
        Text(c, card, "LoginTitle", "ACCEDE A TU LEGADO", 60, 143, 560, 34, 23, Bone, true);
        Text(c, card, "EmailLabel", "CORREO ELECTRÓNICO", 60, 190, 560, 22, 14, Muted);
        c.email = Input(c, card, "EmailInput", "tu@correo.com", 60, 219, 560, 49, false);
        Text(c, card, "PasswordLabel", "CONTRASEÑA", 60, 282, 560, 22, 14, Muted);
        c.password = Input(c, card, "PasswordInput", "Tu contraseña", 60, 310, 423, 49, true);
        c.showPassword = Button(c, card, "ShowPasswordButton", "VER / OCULTAR", 495, 310, 125, 49, false);
        Text(c, card, "WebsiteAccountHint", "Usa tu cuenta del sitio web de la demo.", 60, 382, 420, 40, 17, Muted);
        c.mainPrivacyLink = Button(c, card, "MainPrivacyButton", "PRIVACIDAD", 490, 375, 130, 34, false);
        Text(c, card, "ConsentHint", "Inicia sesión para validar tus datos. El modo offline entra directamente, sin aceptar condiciones.", 60, 427, 560, 43, 16, Muted);
        c.status = Text(c, card, "Status", "Revisa tu correo y contraseña antes de iniciar sesión.", 60, 480, 560, 82, 17, Muted);
        c.status.enableAutoSizing = true; c.status.fontSizeMin = 13; c.status.fontSizeMax = 17;
        c.signIn = Button(c, card, "SignInButton", "Iniciar sesión y jugar", 60, 572, 560, 53, true);
        c.signInLabel = c.signIn.GetComponentInChildren<TMP_Text>();
        Line(card, "ColumnRule", 663, 150, 1, 465);
        Text(c, card, "GuestTitle", "ELIGE TU CAMINO", 706, 159, 350, 65, 25, Gold, true);
        Text(c, card, "OnlineInfo", "CON UNA CUENTA\nConserva tus mejores tiempos y logros online.\n\nTu sesión se recuerda en este dispositivo.", 708, 244, 344, 142, 18, Bone);
        c.changeAccount = Button(c, card, "ChangeAccountButton", "Cambiar de cuenta", 708, 393, 344, 34, false);
        Text(c, card, "GuestInfo", "SIN CUENTA\nEsta partida no contará para récords ni logros online. Se cerrará la sesión guardada en este dispositivo.", 708, 443, 344, 119, 16, Muted);
        c.offline = Button(c, card, "OfflineButton", "Jugar offline", 706, 572, 350, 53, false);
        Text(c, card, "Footer", c.settings.footer, 60, 644, 732, 20, 12, Muted);
        c.creditsLink = Button(c, card, "CreditsButton", "CRÉDITOS Y DERECHOS", 824, 638, 232, 31, false);
        BuildConsent(c, card);
        BuildDocument(c, card);
        c.documents.SetActive(false);
        c.panel.SetActive(false);
    }

    static void BuildConsent(AccountMenuController c, RectTransform card)
    {
        RectTransform overlay = Rect(card, "ConsentWindow", 0, 0, 1120, 680);
        Stretch(overlay);
        overlay.gameObject.AddComponent<UnityEngine.UI.Image>().color = new Color(0, 0, 0, .9f);
        overlay.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups = true;
        c.consentWindow = overlay.gameObject;
        RectTransform dialog = Rect(overlay, "ConsentCard", 160, 130, 800, 420);
        dialog.gameObject.AddComponent<UnityEngine.UI.Image>().color = Ink;
        Border(dialog, Gold);
        Text(c, dialog, "ConsentTitle", "ANTES DE CONTINUAR", 40, 30, 720, 42, 26, Gold, true);
        c.consentDescription = Text(c, dialog, "Description", "Lee los documentos antes de continuar.", 40, 91, 720, 78, 18, Bone);
        c.termsAccepted = Check(c, dialog, "AcceptTerms", "Acepto las condiciones de la demo.", 40, 190, 580);
        c.termsLink = Button(c, dialog, "TermsButton", "LEER", 650, 187, 110, 35, false);
        c.privacyAccepted = Check(c, dialog, "ReadPrivacy", "He leído el aviso de privacidad.", 40, 242, 580);
        c.privacyLink = Button(c, dialog, "PrivacyButton", "LEER", 650, 239, 110, 35, false);
        c.consentCancel = Button(c, dialog, "ConsentCancelButton", "Cancelar", 40, 330, 220, 50, false);
        c.consentConfirm = Button(c, dialog, "ConsentConfirmButton", "Aceptar y continuar", 286, 330, 474, 50, true);
        c.consentConfirm.interactable = false;
        c.consentWindow.SetActive(false);
    }

    static void BuildDocument(AccountMenuController c, RectTransform card)
    {
        RectTransform overlay = Rect(card, "LegalDocuments", 0, 0, 1120, 680);
        Stretch(overlay);
        overlay.gameObject.AddComponent<UnityEngine.UI.Image>().color = Ink;
        overlay.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups = true;
        c.documents = overlay.gameObject;
        c.documentTitle = Text(c, overlay, "DocumentTitle", "Información", 56, 41, 870, 51, 29, Bone, true);
        c.documentBack = Button(c, overlay, "DocumentBackButton", "VOLVER", 927, 43, 138, 42, false);
        Line(overlay, "DocumentRule", 56, 112, 1008, 1);
        RectTransform scroll = Rect(overlay, "DocumentScroll", 56, 142, 1008, 460);
        scroll.gameObject.AddComponent<UnityEngine.UI.Image>().color = new Color32(25, 21, 22, 255);
        c.documentScroll = scroll.gameObject.AddComponent<ScrollRect>();
        c.documentScroll.horizontal = false;
        c.documentScroll.movementType = ScrollRect.MovementType.Clamped;
        c.documentScroll.scrollSensitivity = 32;
        RectTransform viewport = Rect(scroll, "Viewport", 0, 0, 980, 460);
        viewport.gameObject.AddComponent<RectMask2D>();
        RectTransform content = Rect(viewport, "Content", 18, 0, 946, 0);
        c.documentText = Text(c, content, "Body", "", 0, 0, 946, 0, 19, Bone);
        Stretch(c.documentText.rectTransform);
        c.documentText.margin = new Vector4(0, 12, 0, 20);
        var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        // The content itself provides the preferred height; no competing layout controller.
        var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.childControlHeight = true;
        layout.childControlWidth = true;
        layout.childForceExpandHeight = false;
        layout.childForceExpandWidth = true;
        c.documentScroll.content = content;
        c.documentScroll.viewport = viewport;
        RectTransform bar = Rect(scroll, "Scrollbar", 988, 0, 20, 460);
        var track = bar.gameObject.AddComponent<UnityEngine.UI.Image>(); track.color = new Color32(51, 42, 39, 255);
        var scrollbar = bar.gameObject.AddComponent<Scrollbar>();
        RectTransform sliding = Rect(bar, "SlidingArea", 2, 2, 16, 456); Stretch(sliding);
        RectTransform handle = Rect(sliding, "Handle", 0, 0, 0, 0); Stretch(handle);
        var graphic = handle.gameObject.AddComponent<UnityEngine.UI.Image>(); graphic.color = Gold;
        scrollbar.targetGraphic = graphic; scrollbar.handleRect = handle;
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        c.documentScroll.verticalScrollbar = scrollbar;
        Text(c, overlay, "DocumentFooter", "Puedes consultar estos documentos antes de elegir cómo jugar.", 56, 630, 1008, 26, 15, Muted);
    }

    static TMP_InputField Input(AccountMenuController c, Transform parent, string name, string placeholder,
        float x, float y, float width, float height, bool secret)
    {
        RectTransform box = Rect(parent, name, x, y, width, height);
        var image = box.gameObject.AddComponent<UnityEngine.UI.Image>(); image.color = new Color32(32, 26, 27, 255);
        Border(box, new Color32(108, 79, 65, 255));
        var input = box.gameObject.AddComponent<TMP_InputField>(); input.targetGraphic = image;
        RectTransform viewport = Rect(box, "TextArea", 14, 6, width - 28, height - 12);
        viewport.gameObject.AddComponent<RectMask2D>();
        var text = Text(c, viewport, "Text", "", 0, 0, width - 28, height - 12, 21, Bone);
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        var hint = Text(c, viewport, "Placeholder", placeholder, 0, 0, width - 28, height - 12, 20, Muted);
        hint.alignment = TextAlignmentOptions.MidlineLeft;
        input.textViewport = viewport; input.textComponent = (TextMeshProUGUI)text; input.placeholder = hint;
        input.contentType = secret ? TMP_InputField.ContentType.Password : TMP_InputField.ContentType.EmailAddress;
        input.characterLimit = secret ? 256 : 254;
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.caretColor = Gold; input.customCaretColor = true;
        input.selectionColor = new Color(.5f, .16f, .12f, .65f);
        return input;
    }

    static Toggle Check(AccountMenuController c, Transform parent, string name, string label, float x, float y, float width)
    {
        RectTransform row = Rect(parent, name, x, y, width, 31);
        var background = row.gameObject.AddComponent<UnityEngine.UI.Image>(); background.color = new Color(0, 0, 0, .01f);
        var toggle = row.gameObject.AddComponent<Toggle>(); toggle.targetGraphic = background;
        RectTransform square = Rect(row, "Box", 0, 1, 27, 27);
        square.gameObject.AddComponent<UnityEngine.UI.Image>().color = new Color32(37, 29, 29, 255);
        Border(square, Gold);
        var mark = Text(c, square, "Check", "X", 0, 0, 27, 27, 20, Bone);
        mark.alignment = TextAlignmentOptions.Center;
        toggle.graphic = mark;
        toggle.isOn = false;
        Text(c, row, "Label", label, 40, 1, width - 40, 30, 17, Bone);
        return toggle;
    }

    static UnityEngine.UI.Button Button(AccountMenuController c, Transform parent, string name, string label,
        float x, float y, float width, float height, bool primary)
    {
        RectTransform box = Rect(parent, name, x, y, width, height);
        var image = box.gameObject.AddComponent<UnityEngine.UI.Image>();
        image.sprite = c.settings.buttonBackground;
        image.color = image.sprite != null ? (primary ? new Color(1f, .75f, .7f) : Color.white) : primary ? Red : new Color32(38, 31, 30, 255);
        if (image.sprite == null) Border(box, Gold);
        var button = box.gameObject.AddComponent<UnityEngine.UI.Button>(); button.targetGraphic = image;
        var colors = button.colors; colors.highlightedColor = new Color(1f, .85f, .72f); colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = new Color(.48f, .48f, .48f, .65f); button.colors = colors;
        var text = Text(c, box, "Label", label, 8, 0, width - 16, height, height > 40 ? 20 : 14, Bone);
        text.alignment = TextAlignmentOptions.Center; text.enableAutoSizing = true; text.fontSizeMin = 11; text.fontSizeMax = text.fontSize;
        return button;
    }

    static TMP_Text Text(AccountMenuController c, Transform parent, string name, string value,
        float x, float y, float w, float h, float size, Color color, bool heading = false)
    {
        RectTransform rect = Rect(parent, name, x, y, w, h);
        var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.font = heading ? c.settings.headingFont : c.settings.bodyFont;
        text.text = value; text.fontSize = size; text.color = color;
        text.alignment = TextAlignmentOptions.TopLeft; text.raycastTarget = false;
        text.richText = false; text.textWrappingMode = TextWrappingModes.Normal;
        return text;
    }

    static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
    {
        var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
        var rect = (RectTransform)go.transform; rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
        rect.pivot = new Vector2(0, 1); rect.anchoredPosition = new Vector2(x, -y); rect.sizeDelta = new Vector2(w, h);
        return rect;
    }
    static void Stretch(RectTransform rect) { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero; }
    static void Line(Transform parent, string name, float x, float y, float w, float h) { Rect(parent, name, x, y, w, h).gameObject.AddComponent<UnityEngine.UI.Image>().color = new Color32(102, 72, 53, 255); }
    static void Border(RectTransform rect, Color color) { var outline = rect.gameObject.AddComponent<UnityEngine.UI.Outline>(); outline.effectColor = color; outline.effectDistance = new Vector2(1, -1); }
}
