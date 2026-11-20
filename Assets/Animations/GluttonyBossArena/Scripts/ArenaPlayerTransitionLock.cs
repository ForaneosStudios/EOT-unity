using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
namespace Echoes.GluttonyArena
{
    [DefaultExecutionOrder(32000), DisallowMultipleComponent]
    public sealed class ArenaPlayerTransitionLock : MonoBehaviour
    {
        public Rigidbody2D player;
        [Tooltip("Full Animator state path. The editor updater finds the player's Idle state.")]
        public string neutralState;
        public bool recoverMovementAfterInterruptedAttack = true;
        public bool IsLocked { get; private set; }
        class Control { public MonoBehaviour target; public bool enabled, movement; }
        readonly List<Control> controls = new List<Control>();
        Animator[] animators; bool[] animatorStates; float[] animatorSpeeds;
        bool simulation, gating, ownsState;
        float gravity;
        RigidbodyInterpolation2D interpolation;
        Coroutine gateRoutine;
        public void Begin(Rigidbody2D body, MonoBehaviour[] extraControls)
        {
            if (ownsState) RestoreImmediately();
            player = body;
            if (player == null) return;
            controls.Clear();
            var behaviours = player.GetComponentsInChildren<MonoBehaviour>(true);
            bool interrupted = false;
            foreach (var b in behaviours)
                if (b != null && (b.GetType().Name.Contains("Attack") || b.GetType().Name.Contains("Dash"))) interrupted |= IsActionBusy(b);
            foreach (var a in player.GetComponentsInChildren<Animator>(true))
                if (a != null && a.runtimeAnimatorController != null)
                    foreach (var clip in a.GetCurrentAnimatorClipInfo(0))
                        if (clip.clip != null && (clip.clip.name.ToLowerInvariant().Contains("attack") || clip.clip.name.ToLowerInvariant().Contains("dash"))) interrupted = true;
            simulation = player.simulated; interpolation = player.interpolation; gravity = player.gravityScale;
            foreach (var b in behaviours)
                if (b != null && b.GetType().Name == "PlayerDash" && IsActionBusy(b)) gravity = ArenaReflection.Read(b, "originalGravity", gravity);
            foreach (var b in behaviours) if (b != null && b != this && IsControl(b.GetType().Name)) Add(b, interrupted);
            if (extraControls != null) foreach (var b in extraControls) if (b != null && b != this) Add(b, interrupted);
            ownsState = true; IsLocked = true; gating = false;
            // Capture every enabled state before OnDisable callbacks can re-enable Movement.
            foreach (var c in controls)
            {
                c.target.StopAllCoroutines(); c.target.CancelInvoke();
                CancelAction(c.target);
            }
            foreach (var c in controls) if (c.target != null) c.target.enabled = false;
            animators = player.GetComponentsInChildren<Animator>(true);
            animatorStates = new bool[animators.Length]; animatorSpeeds = new float[animators.Length];
            for (int i = 0; i < animators.Length; i++)
            { animatorStates[i] = animators[i].enabled; animatorSpeeds[i] = interrupted ? 1 : animators[i].speed; animators[i].enabled = false; }
            player.linearVelocity = Vector2.zero; player.angularVelocity = 0;
            player.simulated = false; player.interpolation = RigidbodyInterpolation2D.None;
        }
        void Add(MonoBehaviour b, bool interrupted)
        {
            if (controls.Exists(c => c.target == b)) return;
            string name = b.GetType().Name;
            bool movement = name.Contains("Movement") || name == "PlayerInput";
            controls.Add(new Control {target = b, enabled = b.enabled || (movement && interrupted && recoverMovementAfterInterruptedAttack), movement = movement});
        }
        static bool IsControl(string name)
        {
            if (name.Contains("Respawn") || name.Contains("Upgrades") || name.Contains("SoulPoints") || name.Contains("Health") ||
                name.Contains("Inventory") || name.Contains("HUD") || name.Contains("Sfx") || name.Contains("Audio") ||
                name.Contains("Intro") || name.Contains("WakeUp") || name.Contains("Wakeup") || name.Contains("TransitionLock")) return false;
            return name.StartsWith("Player", StringComparison.Ordinal) || name.Contains("Attack") || name.Contains("Dash") || name.Contains("CombatInput");
        }
        static bool IsActionBusy(MonoBehaviour b)
        {
            foreach (string p in new[] {"IsAttacking", "IsDashing", "isAttacking", "isDashing"})
                if (ArenaReflection.BoolProperty(b, p) || ArenaReflection.Read(b, p, false)) return true;
            var field = ArenaReflection.Field(b, "currentStage");
            return field != null && field.FieldType.IsEnum && !string.Equals(field.GetValue(b)?.ToString(), "None", StringComparison.Ordinal);
        }
        static void CancelAction(MonoBehaviour b)
        {
            string name = b.GetType().Name;
            if (!name.Contains("Attack") && !name.Contains("Dash") && !name.Contains("Combat")) return;
            foreach (string method in new[] {"CancelAttack", "CancelCombo", "FinishCombo", "EndDash"})
            {
                var info = b.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                if (info == null) continue;
                try { info.Invoke(b, null); } catch (Exception e) { Debug.LogWarning("Arena: cancelling " + name + ": " + e.GetBaseException().Message, b); }
                break;
            }
            var stage = ArenaReflection.Field(b, "currentStage");
            if (stage != null && stage.FieldType.IsEnum && Enum.IsDefined(stage.FieldType, "None")) stage.SetValue(b, Enum.Parse(stage.FieldType, "None"));
            foreach (string fieldName in new[] {"isAttacking", "secondQueued", "secondTriggerSent"})
            {
                var field = ArenaReflection.Field(b, fieldName);
                if (field != null && field.FieldType == typeof(bool)) field.SetValue(b, false);
            }
            GameObject effect = ArenaReflection.Read<GameObject>(b, "attackVisual", null);
            if (effect != null && effect.transform.IsChildOf(b.transform)) effect.SetActive(false);
        }
        public void ResetPose()
        {
            if (animators == null) return;
            foreach (var animator in animators)
            {
                if (animator == null || animator.runtimeAnimatorController == null) continue;
                foreach (var p in animator.parameters)
                {
                    if (p.type == AnimatorControllerParameterType.Trigger) animator.ResetTrigger(p.nameHash);
                    else if (p.type == AnimatorControllerParameterType.Bool && (p.name.Contains("Attack") || p.name.Contains("Walk") || p.name.Contains("Running") || p.name.Contains("Dash"))) animator.SetBool(p.nameHash, false);
                }
                var candidates = new[] {neutralState, "Base Layer.Idle", "Base Layer.Player_Idle", "Base Layer.MVP_Idle", "Base Layer.PlayerIdle"};
                foreach (string state in candidates)
                    if (!string.IsNullOrEmpty(state) && animator.HasState(0, Animator.StringToHash(state)))
                    { animator.Play(state, 0, 0); animator.Update(0); break; }
            }
        }
        void LateUpdate()
        {
            if (!ownsState) return;
            foreach (var c in controls)
                if (c.target != null && (IsLocked || (gating && !c.movement)) && c.target.enabled) c.target.enabled = false;
            if (IsLocked)
            {
                if (player != null) { player.linearVelocity = Vector2.zero; player.simulated = false; }
                if (animators != null) foreach (var a in animators) if (a != null) a.enabled = false;
            }
        }
        public void Release()
        {
            if (!ownsState) return;
            ResetPose(); IsLocked = false;
            RestoreBodyAndAnimators();
            // Movement is restored immediately; attack/dash wait for held buttons to be released.
            foreach (var c in controls) if (c.target != null && c.movement) c.target.enabled = c.enabled;
            gating = true; gateRoutine = StartCoroutine(ReleaseActionButtons());
        }
        IEnumerator ReleaseActionButtons()
        {
            int neutralFrames = 0;
            while (neutralFrames < 2)
            {
                neutralFrames = ButtonsReleased() ? neutralFrames + 1 : 0;
                yield return null;
            }
            foreach (var c in controls) if (c.target != null && !c.movement) c.target.enabled = c.enabled;
            gating = false; ownsState = false; gateRoutine = null; controls.Clear();
        }
        static bool ButtonsReleased()
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current; var m = Mouse.current; var g = Gamepad.current;
            if (m != null && (m.leftButton.isPressed || m.rightButton.isPressed)) return false;
            if (k != null && (k.jKey.isPressed || k.kKey.isPressed || k.qKey.isPressed || k.eKey.isPressed || k.fKey.isPressed || k.spaceKey.isPressed)) return false;
            if (g != null && (g.buttonSouth.isPressed || g.buttonWest.isPressed || g.buttonEast.isPressed || g.buttonNorth.isPressed || g.rightTrigger.isPressed || g.leftTrigger.isPressed || g.rightShoulder.isPressed || g.leftShoulder.isPressed)) return false;
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetMouseButton(0) || Input.GetMouseButton(1) || Input.GetKey(KeyCode.J) || Input.GetKey(KeyCode.K) || Input.GetKey(KeyCode.Q) || Input.GetKey(KeyCode.E) || Input.GetKey(KeyCode.F) || Input.GetKey(KeyCode.Space)) return false;
#endif
            return true;
        }
        void RestoreBodyAndAnimators()
        {
            if (player != null)
            {
                player.gravityScale = gravity; player.linearVelocity = Vector2.zero; player.angularVelocity = 0;
                player.simulated = simulation; player.interpolation = interpolation;
                if (simulation && player.gameObject.activeInHierarchy) player.WakeUp();
            }
            if (animators != null) for (int i = 0; i < animators.Length; i++) if (animators[i] != null)
            { animators[i].speed = animatorSpeeds[i]; animators[i].enabled = animatorStates[i]; }
        }
        public void RestoreImmediately()
        {
            if (!ownsState) return;
            if (gateRoutine != null) StopCoroutine(gateRoutine);
            IsLocked = false; gating = false; ResetPose(); RestoreBodyAndAnimators();
            // Enable action components first, movement last to survive OnEnable callbacks.
            foreach (var c in controls) if (c.target != null && !c.movement) c.target.enabled = c.enabled;
            foreach (var c in controls) if (c.target != null && c.movement) c.target.enabled = c.enabled;
            ownsState = false; controls.Clear(); gateRoutine = null;
        }
        void OnDisable() { RestoreImmediately(); }
    }
}
