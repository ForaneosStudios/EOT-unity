using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Echoes.GluttonyArena
{
    [DefaultExecutionOrder(-100)]
    public sealed class ArenaLever2D : MonoBehaviour
    {
        public BossArenaController2D arena;
        public TemporaryPlatformSet2D platformSet;
        public Rigidbody2D player;
        public Camera worldCamera;
        public SpriteRenderer visual;
        public Sprite offSprite, onSprite;
        [Min(1)] public int requiredClicks = 8;
        [Min(0.5f)] public float interactionDistance = 2.5f;
        [Tooltip("Lock movement and combat while the click menu is open. Enemies and wave time keep running.")]
        public bool lockPlayerDuringMenu = true;
        public bool Ready => arena != null && arena.Phase == BossArenaController2D.ArenaPhase.Wave &&
            platformSet != null && !platformSet.IsActive;
        public bool Near => player != null && Vector2.Distance(player.position, transform.position) <= interactionDistance;
        public int Clicks { get; private set; }
        public bool Charging { get; private set; }
        public float Progress => Mathf.Clamp01((float)Clicks / Mathf.Max(1, requiredClicks));
        bool[] previousStates;
        MonoBehaviour[] locked;
        CursorLockMode previousCursor;
        bool previousCursorVisible;

        void Update()
        {
            if (visual != null) visual.sprite = platformSet != null && platformSet.IsActive ? onSprite : offSprite;
            if (!Ready || !Near || Time.timeScale <= 0) { Cancel(); return; }
            if (Charging)
            {
                if (CancelPressed()) { Cancel(); return; }
                if (MousePressed()) AddClick();
                return;
            }
            if (UsePressed()) OpenMenu();
        }
        public void OpenMenu()
        {
            if (!Ready || !Near || Charging || Time.timeScale <= 0) return;
            if (player != null && Mathf.Abs(player.linearVelocity.y) > 0.5f) return;
            Charging = true; Clicks = 0;
            previousCursor = Cursor.lockState; previousCursorVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            LockControls();
        }
        public void AddClick()
        {
            if (!Charging || !Ready || !Near || Time.timeScale <= 0) return;
            Clicks++;
            if (Clicks >= requiredClicks) { platformSet.Activate(); Cancel(); }
        }
        public void Cancel()
        {
            if (!Charging) return;
            RestoreControls();
            Cursor.lockState = previousCursor; Cursor.visible = previousCursorVisible;
            Charging = false; Clicks = 0;
        }
        void LockControls()
        {
            if (player == null) return;
            var found = new List<MonoBehaviour>();
            foreach (MonoBehaviour b in player.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (b == null) continue;
                string n = b.GetType().Name;
                bool combat = n == "PlayerAttack" || n == "PlayerSoulAbsorption";
                bool movement = n == "PlayerMovement" || n == "PlayerDash" || n == "PlayerParalysisCast" || n == "PlayerSpecialAttack";
                if (combat || (lockPlayerDuringMenu && movement)) found.Add(b);
            }
            locked = found.ToArray(); previousStates = new bool[locked.Length];
            for (int i = 0; i < locked.Length; i++) { previousStates[i] = locked[i].enabled; locked[i].enabled = false; }
            player.linearVelocity = Vector2.zero;
        }
        void RestoreControls()
        {
            if (locked == null) return;
            for (int i = 0; i < locked.Length; i++) if (locked[i] != null) locked[i].enabled = previousStates[i];
            locked = null;
        }
        static bool MousePressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetMouseButtonDown(0);
#else
            return false;
#endif
        }
        static bool UsePressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.E);
#else
            return false;
#endif
        }
        static bool CancelPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.eKey.wasPressedThisFrame);
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.E);
#else
            return false;
#endif
        }
        void OnDisable() { Cancel(); }
        void OnDrawGizmosSelected() { Gizmos.color = Color.yellow; Gizmos.DrawWireSphere(transform.position, interactionDistance); }
    }
}
