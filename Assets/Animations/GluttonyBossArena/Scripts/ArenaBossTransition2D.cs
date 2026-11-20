using System.Collections;
using UnityEngine;

namespace Echoes.GluttonyArena
{
    // The arena has no compile-time dependency on the combat package.
    public interface IArenaBossPresentation
    {
        void BeginArenaTransition();
        void PlayArenaPose(int mode);
        void ArenaDepartureSound();
        void ArenaReturnImpact(bool applyDamage);
        void EndArenaTransition();
    }

    [DisallowMultipleComponent]
    public sealed class ArenaBossTransition2D : MonoBehaviour
    {
        public BossArenaController2D arena;
        [Min(0)] public float takeoffWindup = .34f;
        [Min(.1f)] public float ascentSeconds = .65f;
        [Min(5)] public float exitHeight = 18;
        [Min(.1f)] public float fallSeconds = .8f;
        [Min(5)] public float returnHeight = 18;
        [Min(0)] public float landingSeconds = .74f;
        public bool returnSlamDealsDamage = true;
        public bool showLandingWarning = true;
        public Color warningColor = new Color(1, .45f, .12f, .85f);
        Rigidbody2D body;
        GameObject root;
        IArenaBossPresentation presentation;
        Animator animator;
        bool captured, simulation;
        RigidbodyInterpolation2D interpolation;
        Vector3 safePosition;
        LineRenderer warning;
        Material warningMaterial;

        void Capture(bool restoreSimulation)
        {
            CancelAndRestore();
            if (arena == null) arena = GetComponent<BossArenaController2D>();
            root = arena != null ? arena.bossRoot : null;
            if (root == null) return;
            safePosition = arena.bossReturnPoint != null ? arena.bossReturnPoint.position : root.transform.position;
            body = root.GetComponent<Rigidbody2D>();
            simulation = restoreSimulation;
            if (body != null)
            {
                interpolation = body.interpolation; body.interpolation = RigidbodyInterpolation2D.None;
                body.linearVelocity = Vector2.zero; body.angularVelocity = 0; body.simulated = false;
            }
            root.SetActive(true);
            // OnEnable can restore physics. Enforce ownership after activation too.
            if (body != null) { body.simulated = false; body.linearVelocity = Vector2.zero; }
            presentation = null;
            foreach (var behaviour in root.GetComponents<MonoBehaviour>())
                if (behaviour is IArenaBossPresentation supported) { presentation = supported; break; }
            animator = root.GetComponentInChildren<Animator>(true);
            captured = true; presentation?.BeginArenaTransition();
        }
        void Pose(int mode, string state)
        {
            if (presentation != null) presentation.PlayArenaPose(mode);
            else if (animator != null)
            {
                foreach (var p in animator.parameters)
                    if (p.name == "Mode" && p.type == AnimatorControllerParameterType.Int) { animator.SetInteger("Mode", mode); return; }
                if (animator.HasState(0, Animator.StringToHash(state))) animator.Play(state, 0, 0);
            }
        }
        void Position(Vector3 at)
        {
            if (root == null) return;
            root.transform.position = at;
            if (body != null) body.position = at;
        }
        public IEnumerator JumpAway(bool restoreSimulation)
        {
            Capture(restoreSimulation);
            if (root == null) yield break;
            Vector3 from = root.transform.position;
            Pose(5, "JumpStart");
            yield return new WaitForSeconds(Mathf.Max(0, takeoffWindup));
            presentation?.ArenaDepartureSound(); Pose(6, "JumpRise");
            float elapsed = 0, duration = Mathf.Max(.1f, ascentSeconds);
            float height = Mathf.Max(5, exitHeight);
            Camera camera = Camera.main;
            if (camera != null && camera.orthographic)
                height = Mathf.Max(height, camera.transform.position.y + camera.orthographicSize - from.y + 3);
            while (elapsed < duration && root != null)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                Position(from + Vector3.up * height * (1 - (1 - t) * (1 - t)));
                yield return null;
            }
            if (root != null) root.SetActive(false);
            Position(safePosition); RestorePhysics(); captured = false; presentation = null;
        }
        public IEnumerator DropIn(bool restoreSimulation)
        {
            Capture(restoreSimulation);
            if (root == null) yield break;
            Vector3 target = safePosition;
            float height = Mathf.Max(5, returnHeight);
            Camera camera = Camera.main;
            if (camera != null && camera.orthographic)
                height = Mathf.Max(height, camera.transform.position.y + camera.orthographicSize - target.y + 3);
            Vector3 from = target + Vector3.up * height;
            Position(from); Physics2D.SyncTransforms(); Pose(7, "JumpFall");
            if (showLandingWarning) DrawWarning(target);
            float elapsed = 0, duration = Mathf.Max(.1f, fallSeconds);
            while (elapsed < duration && root != null)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                Position(Vector3.LerpUnclamped(from, target, t * t));
                yield return null;
            }
            Position(target); Physics2D.SyncTransforms(); HideWarning(); Pose(8, "Land");
            presentation?.ArenaReturnImpact(returnSlamDealsDamage);
            if (arena == null || arena.Phase != BossArenaController2D.ArenaPhase.BossReturning) yield break;
            yield return new WaitForSeconds(Mathf.Max(0, landingSeconds));
            Position(target); RestorePhysics();
            presentation?.EndArenaTransition(); captured = false; presentation = null;
        }
        void RestorePhysics()
        {
            if (body == null) return;
            body.linearVelocity = Vector2.zero; body.angularVelocity = 0;
            body.simulated = simulation; body.interpolation = interpolation;
            if (simulation && body.gameObject.activeInHierarchy) body.WakeUp();
        }
        public void CancelAndRestore()
        {
            HideWarning();
            if (!captured) return;
            Position(safePosition); RestorePhysics(); presentation?.EndArenaTransition();
            captured = false; presentation = null;
        }
        void DrawWarning(Vector3 at)
        {
            if (warning == null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                if (shader == null) return;
                warningMaterial = new Material(shader);
                var go = new GameObject("Boss_Return_Landing_Warning"); go.transform.SetParent(transform, false);
                warning = go.AddComponent<LineRenderer>(); warning.sharedMaterial = warningMaterial;
                warning.useWorldSpace = true; warning.startWidth = warning.endWidth = .06f;
                warning.sortingOrder = 30;
            }
            float radius = 4.2f;
            var brain = ArenaReflection.Named(root, "GluttonyBoss2D");
            if (brain != null) radius = ArenaReflection.Read(brain, "slamRadius", radius);
            warning.startColor = warning.endColor = warningColor;
            warning.positionCount = 41; warning.enabled = true;
            for (int i = 0; i <= 40; i++)
            {
                float angle = i * Mathf.PI * 2 / 40;
                warning.SetPosition(i, at + new Vector3(Mathf.Cos(angle) * radius, .07f + Mathf.Sin(angle) * .13f, 0));
            }
        }
        void HideWarning() { if (warning != null) warning.enabled = false; }
        void OnDisable() { CancelAndRestore(); }
        void OnDestroy() { if (warningMaterial != null) Destroy(warningMaterial); }
    }
}
