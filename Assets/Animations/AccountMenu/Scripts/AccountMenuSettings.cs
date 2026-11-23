using TMPro;
using UnityEngine;

[CreateAssetMenu(menuName = "Echoes/Account Menu Settings")]
public sealed class AccountMenuSettings : ScriptableObject
{
    public string gameTitle = "Echoes of the Throne";
    public string studioName = "Foraneos Studio";
    public string noticeVersion = "demo-1";
    public string responsibleName = "[COMPLETAR NOMBRE DEL RESPONSABLE]";
    public string responsibleAddress = "[COMPLETAR DOMICILIO DEL RESPONSABLE]";
    public string privacyContact = "[COMPLETAR CORREO DE CONTACTO]";
    public string fullPrivacyUrl;
    public TMP_FontAsset headingFont;
    public TMP_FontAsset bodyFont;
    public Sprite frameBackground;
    public Sprite buttonBackground;
    public TextAsset terms;
    public TextAsset privacy;
    public TextAsset credits;
    public string footer = "Foraneos Studio · Echoes of the Throne · Demo";

    public string Document(TextAsset asset)
    {
        string text = asset != null ? asset.text : "Documento no disponible.";
        return text.Replace("{GAME}", gameTitle).Replace("{STUDIO}", studioName)
            .Replace("{RESPONSIBLE}", responsibleName).Replace("{ADDRESS}", responsibleAddress)
            .Replace("{CONTACT}", privacyContact)
            .Replace("{PRIVACY_URL}", string.IsNullOrWhiteSpace(fullPrivacyUrl) ? "[COMPLETAR ENLACE AL AVISO INTEGRAL]" : fullPrivacyUrl);
    }
}
