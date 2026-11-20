using UnityEngine;
using UnityEngine.UI;
using TMPro;
namespace Echoes.GluttonyArena
{
    public sealed class ArenaLoadingScreen : MonoBehaviour
    {
        RectTransform fill;
        TMP_Text label, tip;
        ArenaEntrancePortal2D settings;
        int tipIndex = -1;
        float nextTip, started;
        public static ArenaLoadingScreen Create(Transform parent, ArenaEntrancePortal2D configuration)
        {
            var root = new GameObject("ArenaLoadingScreen", typeof(RectTransform), typeof(Image));
            root.transform.SetParent(parent, false); Stretch(root.GetComponent<RectTransform>());
            root.GetComponent<Image>().color = Color.black;
            var screen = root.AddComponent<ArenaLoadingScreen>(); screen.settings = configuration; screen.Build(); return screen;
        }
        void Build()
        {
            if (settings.loadingBackground != null)
            {
                Image background = MakeImage("LoadingBackground", transform); Stretch(background.rectTransform);
                background.sprite = settings.loadingBackground; background.preserveAspect = true;
            }
            label = MakeText("LoadingText", new Vector2(0, 101), new Vector2(700, 65), 30, new Color32(244, 221, 198, 255));
            label.text = "CARGANDO...";
            BuildBar();
            tip = MakeText("LoadingTip", new Vector2(0, 17), new Vector2(1100, 46), 21, new Color32(209, 196, 176, 255));
            started = Time.realtimeSinceStartup; ChangeTip(); nextTip = started + Mathf.Max(.5f, settings.tipChangeInterval);
        }
        TMP_Text MakeText(string name, Vector2 at, Vector2 size, int fontSize, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)); go.transform.SetParent(transform, false);
            var rect = go.GetComponent<RectTransform>(); rect.anchorMin = rect.anchorMax = new Vector2(.5f, 0);
            rect.pivot = new Vector2(.5f, 0); rect.anchoredPosition = at; rect.sizeDelta = size;
            var text = go.GetComponent<TextMeshProUGUI>(); if (settings.loadingFont != null) text.font = settings.loadingFont;
            text.fontSize = fontSize; text.alignment = TextAlignmentOptions.Center; text.color = color; text.raycastTarget = false; return text;
        }
        Image MakeImage(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>(); image.raycastTarget = false; return image;
        }
        void BuildBar()
        {
            Image bar = MakeImage("LoadingBar", transform);
            bar.rectTransform.anchorMin = bar.rectTransform.anchorMax = new Vector2(.5f, 0);
            bar.rectTransform.pivot = new Vector2(.5f, .5f);
            bar.rectTransform.anchoredPosition = new Vector2(0, settings.loadingBarFrameSprite != null ? 83 : 73);
            bar.rectTransform.sizeDelta = settings.loadingBarFrameSprite != null ? new Vector2(560, 210) : new Vector2(500, 20);
            bar.color = settings.loadingBarFrameSprite != null ? Color.clear : new Color32(80, 65, 59, 255);
            Image track = MakeImage("Track", bar.transform); Stretch(track.rectTransform);
            if (settings.loadingBarFrameSprite != null)
            { track.rectTransform.anchorMin = new Vector2(.083f, .462f); track.rectTransform.anchorMax = new Vector2(.917f, .535f); }
            else { track.rectTransform.offsetMin = Vector2.one * 2; track.rectTransform.offsetMax = Vector2.one * -2; }
            track.color = new Color32(14, 8, 9, 255);
            Image red = MakeImage("Fill", track.transform); fill = red.rectTransform;
            fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(0, 1); fill.offsetMin = fill.offsetMax = Vector2.zero;
            red.sprite = settings.loadingFillSprite; red.color = red.sprite != null ? Color.white : new Color32(181, 18, 27, 255);
            if (settings.loadingBarFrameSprite != null)
            { Image frame = MakeImage("Frame", bar.transform); Stretch(frame.rectTransform); frame.sprite = settings.loadingBarFrameSprite; }
        }
        public void SetProgress(float progress) { if (fill != null) fill.anchorMax = new Vector2(Mathf.Clamp01(progress), 1); }
        void Update()
        {
            if (label != null) label.text = "CARGANDO" + new string('.', 1 + ((int)((Time.realtimeSinceStartup - started) * 2) % 3));
            if (Time.realtimeSinceStartup >= nextTip) { ChangeTip(); nextTip = Time.realtimeSinceStartup + Mathf.Max(.5f, settings.tipChangeInterval); }
        }
        void ChangeTip()
        {
            if (tip == null || settings.loadingTips == null || settings.loadingTips.Length == 0) return;
            int count = settings.loadingTips.Length;
            tipIndex = count == 1 ? 0 : tipIndex < 0 ? Random.Range(0, count) : (tipIndex + Random.Range(1, count)) % count;
            tip.text = settings.loadingTips[tipIndex];
        }
        static void Stretch(RectTransform rect)
        { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero; }
    }
}
