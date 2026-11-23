using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Echoes.RunStatistics;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public sealed class AccountMenuController : MonoBehaviour
{
    public AccountMenuSettings settings;
    public string gameplayScene = "Chapter01";
    public UnityEvent onContinue = new UnityEvent();
    public UnityEngine.UI.Button playButton;
    public GameObject panel, documents, consentWindow;
    public TMP_InputField email, password;
    public Toggle termsAccepted, privacyAccepted;
    public UnityEngine.UI.Button signIn, offline, back, showPassword, changeAccount;
    public UnityEngine.UI.Button termsLink, privacyLink, creditsLink, documentBack, mainPrivacyLink;
    public TMP_Text status, signInLabel, documentTitle, documentText;
    public ScrollRect documentScroll;
    public UnityEngine.UI.Button consentConfirm, consentCancel;
    public TMP_Text consentDescription;
    bool consentVisible;
    GameObject documentSelection;
    const string AccountReminder = "Asegúrate de estar registrado en el sitio web de la demo y de que tu correo y contraseña sean correctos.";
    CanvasGroup overlayGroup;
    GameObject previousSelection;
    bool loading, visible;
    int requestVersion;
    Coroutine fade;
    GameObject notificationWindow;
    TMP_Text notificationTitle, notificationMessage, notificationButtonLabel;
    UnityEngine.UI.Button notificationButton;
    Selectable notificationReturnFocus;
    bool notificationContinuesToConsent;

    void Awake()
    {
        if (settings == null || panel == null || consentWindow == null || consentConfirm == null || mainPrivacyLink == null)
        {
            Debug.LogError("Install or update Account Menu from Tools > Account Menu before playing.", this);
            enabled = false;
            return;
        }
        // Keep previously queued account records intact, but don't send them before this menu's choice.
        RunStatisticsUploader.SetOfflineMode(true);
        overlayGroup = panel.GetComponent<CanvasGroup>();
        BuildNotificationWindow();
        panel.SetActive(false);
        documents.SetActive(false);
        signIn.onClick.AddListener(SignIn);
        offline.onClick.AddListener(Offline);
        back.onClick.AddListener(Close);
        showPassword.onClick.AddListener(TogglePassword);
        consentConfirm.onClick.AddListener(ConfirmConsent);
        consentCancel.onClick.AddListener(CancelConsent);
        consentWindow.SetActive(false);
        changeAccount.onClick.AddListener(ChangeAccount);
        termsLink.onClick.AddListener(() => OpenDocument("Condiciones de la demo", settings.terms));
        privacyLink.onClick.AddListener(() => OpenDocument("Aviso de privacidad", settings.privacy));
        mainPrivacyLink.onClick.AddListener(() => OpenDocument("Aviso de privacidad", settings.privacy));
        creditsLink.onClick.AddListener(() => OpenDocument("Créditos y derechos", settings.credits));
        documentBack.onClick.AddListener(CloseDocument);
        termsAccepted.onValueChanged.AddListener(_ => Refresh());
        privacyAccepted.onValueChanged.AddListener(_ => Refresh());
        email.onSubmit.AddListener(_ => password.Select());
        password.onSubmit.AddListener(_ => SignIn());
    }

    void OnEnable() { GameAuth.Changed += Refresh; }
    void OnDisable()
    {
        GameAuth.Changed -= Refresh;
        requestVersion++;
        if (password != null) password.SetTextWithoutNotify("");
    }

    void Update()
    {
        if (!visible) return;
        bool escape = false;
#if ENABLE_INPUT_SYSTEM
        escape = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        escape = Input.GetKeyDown(KeyCode.Escape);
#endif
        if (!escape) return;
        if (notificationWindow != null && notificationWindow.activeSelf) CloseNotification(false);
        else if (documents.activeSelf) CloseDocument(); else if (consentVisible) CancelConsent(); else Close();
    }

    public void Open()
    {
        if (!enabled || panel == null || loading) return;
        previousSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        visible = true;
        panel.SetActive(true);
        overlayGroup.interactable = true;
        documents.SetActive(false);
        notificationWindow.SetActive(false);
        notificationContinuesToConsent = false;
        consentWindow.SetActive(false);
        consentVisible = false;
        password.SetTextWithoutNotify("");
        password.contentType = TMP_InputField.ContentType.Password;
        password.ForceLabelUpdate();
        email.SetTextWithoutNotify(GameAuth.Email ?? "");
        termsAccepted.SetIsOnWithoutNotify(false);
        privacyAccepted.SetIsOnWithoutNotify(false);
        status.text = GameAuth.SignedIn ? "Bienvenido de nuevo, " + (GameAuth.Username ?? "viajero") + "." : AccountReminder;
        Refresh();
        if (fade != null) StopCoroutine(fade);
        fade = StartCoroutine(FadeIn());
        if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(email.gameObject);
    }

    IEnumerator FadeIn()
    {
        overlayGroup.alpha = 0f;
        for (float t = 0; t < .18f; t += Time.unscaledDeltaTime)
        {
            overlayGroup.alpha = Mathf.Clamp01(t / .18f);
            yield return null;
        }
        overlayGroup.alpha = 1f;
        fade = null;
    }

    public void Close()
    {
        if (loading) return;
        requestVersion++;
        if (GameAuth.Busy) GameAuth.EnterOfflineMode();
        visible = false;
        password.SetTextWithoutNotify("");
        panel.SetActive(false);
        if (fade != null) { StopCoroutine(fade); fade = null; }
        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(previousSelection != null ? previousSelection : playButton.gameObject);
    }

    void Refresh()
    {
        if (panel == null || !visible) return;
        bool busy = GameAuth.Busy || loading;
        bool accepted = termsAccepted.isOn && privacyAccepted.isOn;
        signIn.interactable = !busy;
        offline.interactable = !loading;
        consentConfirm.interactable = !busy && accepted;
        email.interactable = password.interactable = !busy && !GameAuth.SignedIn;
        termsAccepted.interactable = privacyAccepted.interactable = !busy;
        showPassword.interactable = !busy && !GameAuth.SignedIn;
        changeAccount.interactable = !busy && GameAuth.SignedIn;
        back.interactable = !loading;
        signInLabel.text = busy ? "Conectando…" : GameAuth.SignedIn ? "Continuar con mi cuenta" : "Iniciar sesión y jugar";
    }

    void SignIn() { Authenticate(); }
    void Offline() { StartOffline(); }

    void OpenConsent()
    {
        // SignIn invokes its completion callback before GameAuth clears Busy.
        if (loading || consentVisible || !GameAuth.SignedIn) return;
        consentVisible = true;
        termsAccepted.SetIsOnWithoutNotify(false);
        privacyAccepted.SetIsOnWithoutNotify(false);
        consentDescription.text = "Tu sesión está iniciada. Antes de jugar con tu cuenta, lee los documentos y marca las dos casillas para continuar.";
        consentWindow.SetActive(true);
        overlayGroup.interactable = false;
        Refresh();
        termsAccepted.Select();
    }

    void CancelConsent()
    {
        consentVisible = false;
        consentWindow.SetActive(false);
        overlayGroup.interactable = true;
        signIn.Select();
    }

    void ConfirmConsent()
    {
        if (!consentVisible || loading || GameAuth.Busy || !termsAccepted.isOn || !privacyAccepted.isOn) return;
        if (!GameAuth.SignedIn)
        {
            CancelConsent();
            ShowNotification("SESIÓN NO DISPONIBLE", "La sesión ya no está disponible. " + AccountReminder, false, signIn);
            Refresh();
            return;
        }
        CancelConsent();
        BeginGame(false);
    }

    void Authenticate()
    {
        if (loading || GameAuth.Busy || consentVisible || notificationWindow.activeSelf) return;
        if (GameAuth.SignedIn) { ShowLoginSuccess(); return; }
        string error = GameAuth.ValidateEmail(email.text);
        if (error != null) { ShowNotification("REVISA TUS DATOS", error + "\n\n" + AccountReminder, false, email); return; }
        if (string.IsNullOrEmpty(password.text)) { ShowNotification("FALTA TU CONTRASEÑA", "Escribe tu contraseña.\n\n" + AccountReminder, false, password); return; }
        int version = ++requestVersion;
        status.text = "Conectando con tu cuenta… Puedes volver si deseas cancelar.";
        GameAuth.SignIn(email.text, password.text, result =>
        {
            if (this == null || version != requestVersion || !visible) return;
            password.SetTextWithoutNotify("");
            if (!result.ok)
            {
                ShowNotification("NO SE PUDO INICIAR SESIÓN", result.message + "\n\n" + AccountReminder,
                    false, result.field == "email" ? (Selectable)email : password);
                Refresh();
                return;
            }
            ShowLoginSuccess();
        });
        Refresh();
    }

    void StartOffline()
    {
        if (loading) return;
        // Ignore any late callback from a sign-in the player chose to cancel.
        requestVersion++;
        RunStatisticsUploader.SetOfflineMode(true);
        GameAuth.EnterOfflineMode();
        BeginGame(true);
    }

    void BeginGame(bool guest)
    {
        if (loading) return;
        if (!Application.CanStreamedLevelBeLoaded(gameplayScene))
        {
            ShowNotification("AVENTURA NO DISPONIBLE", "La escena de juego no está disponible en esta versión.", false, signIn);
            Refresh();
            return;
        }
        loading = true;
        if (!guest)
        {
            PlayerPrefs.SetString("eot.menu.terms-version", settings.noticeVersion);
            PlayerPrefs.SetString("eot.menu.privacy-version", settings.noticeVersion);
            PlayerPrefs.Save();
        }
        RunStatisticsUploader.SetOfflineMode(guest);
        visible = false;
        password.SetTextWithoutNotify("");
        panel.SetActive(false);
        onContinue.Invoke();
    }

    void ShowLoginSuccess()
    {
        status.text = "Sesión iniciada correctamente.";
        ShowNotification("SESIÓN INICIADA", "¡Todo listo para comenzar tu aventura!\n\nContinúa para revisar las condiciones de la demo y entrar con tu cuenta.", true, signIn);
    }

    void ShowNotification(string title, string message, bool success, Selectable returnFocus)
    {
        notificationTitle.text = title;
        notificationTitle.color = success ? new Color32(218, 176, 115, 255) : new Color32(233, 153, 133, 255);
        notificationMessage.text = message;
        notificationButtonLabel.text = success ? "Continuar" : "Entendido";
        notificationContinuesToConsent = success;
        notificationReturnFocus = returnFocus;
        documents.SetActive(false);
        notificationWindow.SetActive(true);
        notificationWindow.transform.SetAsLastSibling();
        overlayGroup.interactable = false;
        if (!success) status.text = "Revisa los datos de tu cuenta para continuar.";
        notificationButton.Select();
    }

    void CloseNotification(bool proceed)
    {
        bool continueToConsent = proceed && notificationContinuesToConsent;
        notificationWindow.SetActive(false);
        notificationContinuesToConsent = false;
        overlayGroup.interactable = true;
        if (continueToConsent)
        {
            if (GameAuth.SignedIn) OpenConsent();
            else ShowNotification("SESIÓN NO DISPONIBLE", AccountReminder, false, signIn);
            return;
        }
        if (notificationReturnFocus != null && notificationReturnFocus.IsInteractable())
            notificationReturnFocus.Select();
        else signIn.Select();
    }

    // Built inside the existing panel at runtime: updating this script alone is enough.
    void BuildNotificationWindow()
    {
        RectTransform shade = NotificationRect(panel.transform, "LoginNotification", Vector2.zero, Vector2.zero);
        shade.anchorMin = Vector2.zero; shade.anchorMax = Vector2.one;
        shade.offsetMin = shade.offsetMax = Vector2.zero;
        shade.gameObject.AddComponent<UnityEngine.UI.Image>().color = new Color(0f, 0f, 0f, .88f);
        shade.gameObject.AddComponent<CanvasGroup>().ignoreParentGroups = true;
        notificationWindow = shade.gameObject;
        RectTransform card = NotificationRect(shade, "NotificationCard", Vector2.zero, new Vector2(780, 370));
        card.anchorMin = card.anchorMax = card.pivot = new Vector2(.5f, .5f);
        card.anchoredPosition = Vector2.zero;
        var background = card.gameObject.AddComponent<UnityEngine.UI.Image>();
        background.sprite = settings.frameBackground;
        background.color = background.sprite != null ? Color.white : new Color32(19, 15, 16, 255);
        if (background.sprite == null)
        {
            var border = card.gameObject.AddComponent<UnityEngine.UI.Outline>();
            border.effectColor = new Color32(180, 130, 85, 255); border.effectDistance = new Vector2(2, -2);
        }
        notificationTitle = NotificationText(card, "Title", new Vector2(45, -35), new Vector2(690, 52), 27, true);
        notificationMessage = NotificationText(card, "Message", new Vector2(55, -111), new Vector2(670, 150), 21, false);
        RectTransform button = NotificationRect(card, "AcknowledgeButton", new Vector2(210, -284), new Vector2(360, 52));
        var image = button.gameObject.AddComponent<UnityEngine.UI.Image>();
        image.sprite = settings.buttonBackground;
        image.color = image.sprite != null ? Color.white : new Color32(104, 33, 31, 255);
        notificationButton = button.gameObject.AddComponent<UnityEngine.UI.Button>();
        notificationButton.targetGraphic = image;
        var colors = notificationButton.colors;
        colors.highlightedColor = colors.selectedColor = new Color(1f, .82f, .68f);
        notificationButton.colors = colors;
        notificationButtonLabel = NotificationText(button, "Label", new Vector2(10, 0), new Vector2(340, 52), 22, false);
        notificationButtonLabel.alignment = TextAlignmentOptions.Center;
        notificationButton.onClick.AddListener(() => CloseNotification(true));
        notificationWindow.SetActive(false);
    }

    TMP_Text NotificationText(Transform parent, string name, Vector2 position, Vector2 size, float fontSize, bool heading)
    {
        var text = NotificationRect(parent, name, position, size).gameObject.AddComponent<TextMeshProUGUI>();
        text.font = heading ? settings.headingFont : settings.bodyFont;
        text.fontSize = fontSize; text.fontSizeMax = fontSize; text.fontSizeMin = heading ? 20 : 16;
        text.enableAutoSizing = true;
        text.color = new Color32(239, 222, 198, 255);
        text.alignment = TextAlignmentOptions.TopLeft;
        text.textWrappingMode = TextWrappingModes.Normal;
        text.richText = false; text.raycastTarget = false;
        return text;
    }

    static RectTransform NotificationRect(Transform parent, string name, Vector2 position, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = position; rect.sizeDelta = size;
        return rect;
    }

    void ChangeAccount()
    {
        if (GameAuth.Busy || loading) return;
        RunStatisticsUploader.SetOfflineMode(true);
        GameAuth.EnterOfflineMode();
        email.SetTextWithoutNotify("");
        password.SetTextWithoutNotify("");
        status.text = "Escribe los datos de la otra cuenta.";
        Refresh();
        email.Select();
    }

    void TogglePassword()
    {
        password.contentType = password.contentType == TMP_InputField.ContentType.Password
            ? TMP_InputField.ContentType.Standard : TMP_InputField.ContentType.Password;
        password.ForceLabelUpdate();
    }

    void OpenDocument(string title, TextAsset asset)
    {
        documentSelection = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (consentVisible) consentWindow.GetComponent<CanvasGroup>().interactable = false;
        documentTitle.text = title;
        documentText.text = settings.Document(asset);
        documents.SetActive(true);
        overlayGroup.interactable = false;
        Canvas.ForceUpdateCanvases();
        documentScroll.verticalNormalizedPosition = 1f;
        documentBack.Select();
    }

    void CloseDocument()
    {
        documents.SetActive(false);
        overlayGroup.interactable = !consentVisible;
        consentWindow.GetComponent<CanvasGroup>().interactable = true;
        if (EventSystem.current != null && documentSelection != null)
            EventSystem.current.SetSelectedGameObject(documentSelection);
    }
}
