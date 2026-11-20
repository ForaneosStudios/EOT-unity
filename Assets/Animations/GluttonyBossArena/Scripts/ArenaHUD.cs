using UnityEngine;

namespace Echoes.GluttonyArena
{
    public sealed class ArenaHUD : MonoBehaviour
    {
        public BossArenaController2D arena;
        public ArenaLever2D lever;
        public TemporaryPlatformSet2D platforms;
        public Sprite bossHealthFrame;
        public Font titleFont;
        [Header("Boss HUD - Independent of Player HUD")]
        public Vector2 bossBarOffset = new Vector2(24, 22);
        [Min(200)] public float bossBarMaxWidth = 500;
        [Range(0.2f, 0.5f)] public float bossBarScreenWidth = 0.40f;
        [Header("Small Lever Hint Above Player")]
        [Range(11, 20)] public int leverHintFontSize = 14;
        [Min(0)] public float leverHintWorldOffset = 0.25f;
        public Transform leverHintAnchor;
        public bool showDemoControls = true;
        GUIStyle title, text, small, menuTitle, leverHint;
        Texture2D healthGradient;
        float lagHealth = 1;

        void Update()
        {
            if (arena == null) return;
            lagHealth = Mathf.MoveTowards(lagHealth, arena.HealthFraction, Time.deltaTime * 0.55f);
            if (arena.HealthFraction > lagHealth) lagHealth = arena.HealthFraction;
        }
        void PrepareStyles()
        {
            if (title != null) return;
            title = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 21, fontStyle = FontStyle.Bold, font = titleFont };
            title.normal.textColor = new Color(0.93f, 0.83f, 0.65f);
            text = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 17, wordWrap = true };
            text.normal.textColor = new Color(0.90f, 0.85f, 0.75f);
            small = new GUIStyle(text) { fontSize = 14 };
            menuTitle = new GUIStyle(title) { fontSize = 26 };
            leverHint = new GUIStyle(title) { fontSize = leverHintFontSize };
            healthGradient = new Texture2D(1, 32, TextureFormat.RGBA32, false);
            for (int i = 0; i < 32; i++) healthGradient.SetPixel(0, i, Color.Lerp(new Color(0.23f, 0.018f, 0.025f), new Color(0.80f, 0.12f, 0.09f), i / 31f));
            healthGradient.Apply();
        }
        void OnGUI()
        {
            if (arena == null ||
                (arena.Phase != BossArenaController2D.ArenaPhase.BossFight &&
                 arena.Phase != BossArenaController2D.ArenaPhase.Wave)) return;
            PrepareStyles(); DrawBossHealth();
            if (arena.Phase == BossArenaController2D.ArenaPhase.Wave)
            {
                float w = Mathf.Min(470, Screen.width - 32), x = (Screen.width - w) / 2;
                DrawPanel(new Rect(x, Screen.height - 48, w, 34));
                GUI.Label(new Rect(x, Screen.height - 45, w, 28), "OLEADA " + arena.WaveNumber + (arena.finishWaveOnKillGoal ? "  ·  Derrotados " + arena.WaveKills + "/" + arena.killsToReturnBoss : "") + "  ·  Máximo " + Mathf.CeilToInt(arena.WaveRemaining) + " s", small);
            }
            if (lever != null)
            {
                if (lever.Charging) DrawLeverMenu();
                else if (lever.Ready && lever.Near) DrawOverheadLeverHint();
            }
            ArenaDemoHealth demo = arena.bossHealth as ArenaDemoHealth;
            if (showDemoControls && demo != null && arena.Phase == BossArenaController2D.ArenaPhase.BossFight)
                if (GUI.Button(new Rect(16, Screen.height - 48, 220, 32), "PRUEBA: quitar 20 de vida")) demo.TakeDamage(20);
        }
        void DrawOverheadLeverHint()
        {
            if (lever.player == null) return;
            Camera cam = lever.worldCamera != null ? lever.worldCamera : Camera.main;
            if (cam == null) return;
            Vector3 head = lever.player.transform.position + Vector3.up * 2.4f;
            bool found = false;
            foreach (Collider2D collider in lever.player.GetComponentsInChildren<Collider2D>())
                if (collider.enabled && !collider.isTrigger && collider.attachedRigidbody == lever.player)
                {
                    if (!found || collider.bounds.max.y > head.y)
                        head = new Vector3(lever.player.position.x, collider.bounds.max.y, lever.player.transform.position.z);
                    found = true;
                }
            foreach (SpriteRenderer sprite in lever.player.GetComponentsInChildren<SpriteRenderer>())
                if (sprite.enabled && sprite.sprite != null && sprite.gameObject.activeInHierarchy)
                    head.y = Mathf.Max(head.y, sprite.bounds.max.y);
            if (leverHintAnchor != null) head = leverHintAnchor.position;
            head.y += leverHintWorldOffset;
            Vector3 point = cam.WorldToScreenPoint(head);
            if (point.z <= 0 || point.x < 0 || point.x > Screen.width || point.y < 0 || point.y > Screen.height) return;
            leverHint.fontSize = leverHintFontSize;
            string label = "[ E ] USAR PALANCA";
            Vector2 content = leverHint.CalcSize(new GUIContent(label));
            float w = Mathf.Min(240, content.x + 24), h = 28;
            Rect r = new Rect(Mathf.Clamp(point.x - w / 2, 6, Mathf.Max(6, Screen.width - w - 6)),
                Mathf.Clamp(Screen.height - point.y - h, 6, Mathf.Max(6, Screen.height - h - 6)), w, h);
            DrawPanel(r); GUI.Label(new Rect(r.x + 6, r.y + 1, r.width - 12, r.height - 2), label, leverHint);
        }
        void DrawBossHealth()
        {
            float width = Mathf.Min(bossBarMaxWidth, Screen.width * bossBarScreenWidth);
            float x = Screen.width - width - bossBarOffset.x;
            float y = bossBarOffset.y + (Screen.width < 1000 ? 110 : 0);
            Rect name = new Rect(x, y, width, 30);
            string label = arena.Phase == BossArenaController2D.ArenaPhase.Victory ? "GULA VENCIDA" : "PECADO DE LA GULA";
            Color color = title.normal.textColor;
            title.normal.textColor = new Color(0, 0, 0, 0.9f);
            GUI.Label(new Rect(name.x + 1, name.y + 2, name.width, name.height), label, title);
            title.normal.textColor = color; GUI.Label(name, label, title);
            float h = width / 5.95f;
            Rect frame = new Rect(x, y + 30, width, h);
            if (bossHealthFrame != null) DrawSprite(frame, bossHealthFrame);
            else DrawPanel(frame);
            Rect inner = new Rect(frame.x + frame.width * 0.102f, frame.y + frame.height * 0.445f, frame.width * 0.796f, frame.height * 0.24f);
            Fill(inner, new Color(0.055f, 0.025f, 0.025f));
            Fill(new Rect(inner.x, inner.y, inner.width * lagHealth, inner.height), new Color(0.64f, 0.39f, 0.12f));
            if (healthGradient != null) GUI.DrawTexture(new Rect(inner.x, inner.y, inner.width * arena.HealthFraction, inner.height), healthGradient, ScaleMode.StretchToFill);
            GUI.Label(new Rect(inner.x, inner.y - 2, inner.width, Mathf.Max(20, inner.height)), Mathf.CeilToInt(arena.HealthValue) + " / " + Mathf.CeilToInt(arena.HealthMaximum), small);
        }
        void DrawLeverMenu()
        {
            // No GUI.Button here: each physical mouse-down is counted once by ArenaLever2D.Update.
            Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, 0.38f));
            float w = Mathf.Min(640, Screen.width - 40), h = 300;
            Rect panel = new Rect((Screen.width - w) / 2, (Screen.height - h) / 2, w, h);
            DrawPanel(panel);
            GUI.Label(new Rect(panel.x + 16, panel.y + 23, w - 32, 45), "ACTIVAR MECANISMO", menuTitle);
            GUI.Label(new Rect(panel.x + 20, panel.y + 83, w - 40, 32), "Pulsa CLIC IZQUIERDO repetidamente", text);
            Rect track = new Rect(panel.x + 52, panel.y + 143, w - 104, 27);
            Fill(track, new Color(0.24f, 0.19f, 0.12f));
            Fill(new Rect(track.x + 3, track.y + 3, (track.width - 6) * lever.Progress, track.height - 6), new Color(0.76f, 0.48f, 0.17f));
            GUI.Label(new Rect(panel.x, panel.y + 183, w, 30), "CARGA " + Mathf.RoundToInt(lever.Progress * 100) + "%  ·  " + lever.Clicks + " / " + lever.requiredClicks, text);
            GUI.Label(new Rect(panel.x + 20, panel.y + 231, w - 40, 42), "Activas hasta que vuelva el jefe.\nE o ESC para cancelar", small);
        }
        static void DrawPanel(Rect r)
        {
            Fill(r, new Color(0.31f, 0.25f, 0.16f, 0.98f));
            Fill(new Rect(r.x + 2, r.y + 2, r.width - 4, r.height - 4), new Color(0.055f, 0.045f, 0.037f, 0.97f));
            Fill(new Rect(r.x + 12, r.y + 6, r.width - 24, 1), new Color(0.60f, 0.44f, 0.24f, 0.8f));
        }
        static void Fill(Rect r, Color c)
        {
            Color old = GUI.color; GUI.color = c; GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = old;
        }
        static void DrawSprite(Rect r, Sprite sprite)
        {
            Rect uv = sprite.textureRect; uv.x /= sprite.texture.width; uv.y /= sprite.texture.height;
            uv.width /= sprite.texture.width; uv.height /= sprite.texture.height;
            GUI.DrawTextureWithTexCoords(r, sprite.texture, uv, true);
        }
        void OnDestroy() { if (healthGradient != null) Destroy(healthGradient); }
    }
}
