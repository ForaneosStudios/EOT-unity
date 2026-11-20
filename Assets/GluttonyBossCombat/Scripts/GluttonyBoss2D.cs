using System.Collections.Generic;
using UnityEngine;
using Echoes.GluttonyArena;

namespace Echoes.GluttonyBossCombat
{
    [RequireComponent(typeof(Rigidbody2D), typeof(CapsuleCollider2D))]
    public sealed class GluttonyBoss2D : MonoBehaviour, IArenaBossPresentation
    {
        [Header("Scene / Existing Health")]
        public BossArenaController2D arena;
        public Rigidbody2D player;
        public MonoBehaviour health;
        public Animator animator;
        public SpriteRenderer visual;
        public AudioSource audioSource;
        public Material effectsMaterial;
        public LayerMask groundLayers;
        [Header("Movement")]
        [Min(0.1f)] public float walkSpeed = 3.5f;
        [Min(0.1f)] public float runSpeed = 6;
        [Min(1)] public float runBeyond = 6;
        [HideInInspector]
        [Min(0.1f)] public float runAnimationReferenceSpeed = 5f;
        [Tooltip("Solid against Player when grounded. Dash and the airborne slam still allow passing.")]
        public bool blockWalkingThrough = true;
        public float leftLimit = -18.5f, rightLimit = 18.5f;
        [Header("Claw - Animation Frames 6 to 8")]
        [Min(0.5f)] public float clawRange = 4.1f;
        public Vector2 clawOffset = new Vector2(2.3f, 1.7f);
        public Vector2 clawSize = new Vector2(3.6f, 3.2f);
        [Min(1)] public int damage = 1;
        [Min(0)] public float recovery = 0.35f;
        [Header("Second Melee - Belly Bash")]
        public bool enableBellyBash = true;
        [Min(0.5f)] public float bellyRange = 3.8f;
        public Vector2 bellyOffset = new Vector2(1.8f, 1.8f);
        public Vector2 bellySize = new Vector2(3.6f, 3.2f);
        [Min(1)] public int bellyDamage = 1;
        [Min(0.1f)] public float bellyCooldown = 4.5f;
        [Min(0)] public float bellyRecovery = 0.6f;
        public AudioClip bellyWindupSound, bellyImpactSound;
        [Header("High Jump / Landing")]
        [Min(1)] public float jumpHeight = 7;
        [Min(1)] public float jumpCooldown = 8;
        [Min(1)] public float maximumJumpTravel = 10;
        [Min(0.1f)] public float slamRadius = 4.2f;
        [Min(0.1f)] public float slamHeight = 0.85f;
        [Header("Acid - Aim Then Lock Before Firing")]
        [Min(1)] public float acidCooldown = 4.5f;
        [Min(1)] public float acidRange = 23;
        [Min(0.2f)] public float acidAimSeconds = 0.45f;
        [Min(0.1f)] public float acidLockSeconds = 0.18f;
        [Min(1)] public float acidSpeed = 16;
        public Vector2 acidMuzzleOffset = new Vector2(1.05f, 3.5f);
        public Sprite[] acidFrames, acidImpactFrames, slamFrames;
        [Header("Stylized Sound Effects")]
        public AudioClip[] footsteps;
        public AudioClip clawWhoosh, jumpLaunch, slamImpact, acidSpit, acidImpact, hurtSound;
        [Range(0, 1)] public float volume = 0.75f;

        enum Action { None, Claw, Acid, JumpWindup, Airborne, Landing, BellyBash }
        Action action;
        Rigidbody2D body;
        CapsuleCollider2D capsule;
        readonly ArenaHealthReader reader = new ArenaHealthReader();
        readonly List<GluttonyAcid2D> projectiles = new List<GluttonyAcid2D>();
        readonly List<Collider2D> jumpIgnoredBodies = new List<Collider2D>();
        LineRenderer aimLine, landingRing;
        int facing = -1;
        bool clawOpen, clawAttempted, launched, wasAirborne, wasFighting;
        float nextAction, nextAcid, nextJump, actionStarted, actionDeadline;
        float lastHP, nextHurtSound;
        Vector2 lockedAim;
        int footstepIndex;
        bool bellyOpen, bellyAttempted, preferBellyNext;
        bool externalArenaTransition;
        float nextBelly;
        public bool Fighting => arena != null && arena.Phase == BossArenaController2D.ArenaPhase.BossFight &&
            player != null && reader.Read(out _, out _, out bool dead) && !dead;

        void Awake()
        {
            body = GetComponent<Rigidbody2D>(); capsule = GetComponent<CapsuleCollider2D>();
            if (health == null) health = ArenaHealthReader.Find(gameObject);
            if (player == null && arena != null) player = arena.player;
            reader.Bind(health);
            aimLine = MakeLine("Acid_Aim_Warning", new Color(0.7f, 1, 0.15f, 0.9f), 0.045f);
            landingRing = MakeLine("Landing_Warning", new Color(1, 0.35f, 0.08f, 0.7f), 0.045f);
        }
        void OnEnable()
        {
            if (body == null) body = GetComponent<Rigidbody2D>();
            if (capsule == null) capsule = GetComponent<CapsuleCollider2D>();
            reader.Bind(health);
            externalArenaTransition = false;
            bellyOpen = false; bellyAttempted = false; preferBellyNext = false; nextBelly = Time.time + 1;
            action = Action.None; clawOpen = false; launched = false; wasAirborne = false; wasFighting = false;
            nextAction = Time.time + 1; nextAcid = Time.time + 2.8f; nextJump = Time.time + 5;
            if (reader.Read(out float hp, out _, out _)) lastHP = hp;
            if (animator != null) { animator.Rebind(); animator.SetInteger("Mode", 0); animator.Play("Idle", 0, 0); }
            if (visual != null) visual.flipX = facing > 0;
            HideWarnings();
            ConfigureSolidBody();
            IgnoreArenaDecks();
            if (arena != null && arena.platformSet != null) arena.platformSet.onActivated.AddListener(IgnoreArenaDecks);
        }
        void OnDisable()
        {
            if (arena != null && arena.platformSet != null) arena.platformSet.onActivated.RemoveListener(IgnoreArenaDecks);
            HideWarnings(); clawOpen = false; bellyOpen = false; action = Action.None;
            if (body != null && body.simulated) body.linearVelocity = Vector2.zero;
            foreach (GluttonyAcid2D shot in projectiles) if (shot != null) Destroy(shot.gameObject);
            projectiles.Clear();
            RestoreJumpCollisions(true);
            if (audioSource != null) audioSource.Stop();
        }
        void Update()
        {
            if (externalArenaTransition) return;
            if (!Fighting)
            {
                if (wasFighting) { CancelAction(); wasFighting = false; }
                return;
            }
            if (!wasFighting) { wasFighting = true; nextAction = Mathf.Max(nextAction, Time.time + 0.5f); }
            if (reader.Read(out float hp, out _, out _))
            {
                if (hp < lastHP && Time.time >= nextHurtSound) { Sound(hurtSound, 0.5f); nextHurtSound = Time.time + 0.5f; }
                lastHP = hp;
            }
            if (action == Action.Acid) UpdateAcidAim();
            if (action == Action.Airborne)
            {
                if (!OnGround()) wasAirborne = true;
                SetMode(body.linearVelocity.y > 0 ? 6 : 7);
                if (wasAirborne && body.linearVelocity.y <= 0.05f && OnGround()) Land();
            }
            if (action != Action.None)
            {
                // No timeout may force a still-airborne boss into a ground attack.
                if (Time.time > actionDeadline && action != Action.Airborne) FinishAction();
                return;
            }
            FacePlayer();
            float distance = Mathf.Abs(player.position.x - body.position.x);
            if (Time.time >= nextAction && OnGround())
            {
                if (Time.time >= nextJump && distance <= 16) BeginJump();
                else if (distance <= Mathf.Max(clawRange, enableBellyBash ? bellyRange : 0))
                {
                    bool bellyReady = enableBellyBash && distance <= bellyRange && Time.time >= nextBelly;
                    if (bellyReady && (preferBellyNext || distance > clawRange)) BeginBellyBash();
                    else if (distance <= clawRange) BeginClaw();
                }
                else if (distance <= acidRange && Time.time >= nextAcid) BeginAcid();
            }
        }
        void FixedUpdate()
        {
            if (externalArenaTransition) return;
            // A heavy falling rigidbody must not land on the player's head and never reach the floor.
            if (action == Action.Airborne && Fighting) IgnorePlayerDuringJump();
            else
            {
                MaintainGroundCollision();
                RestoreJumpCollisions(false);
            }
            if (!Fighting)
            {
                if (body.simulated) body.linearVelocity = new Vector2(0, body.linearVelocity.y);
                SetMode(0); return;
            }
            if (action == Action.None)
            {
                float distance = Mathf.Abs(player.position.x - body.position.x);
                float speed = Time.time < nextAction || distance <= clawRange * 0.88f ? 0 : distance > runBeyond ? runSpeed : walkSpeed;
                float vx = facing * speed;
                if (body.position.x <= leftLimit && vx < 0 || body.position.x >= rightLimit && vx > 0) vx = 0;
                body.linearVelocity = new Vector2(vx, body.linearVelocity.y);
                SetMode(Mathf.Abs(vx) < 0.01f ? 0 : speed >= runSpeed ? 2 : 1);
            }
            else if (action != Action.Airborne) body.linearVelocity = new Vector2(0, body.linearVelocity.y);
            if (bellyOpen && !bellyAttempted && action == Action.BellyBash)
            {
                Vector2 center = body.position + new Vector2(bellyOffset.x * facing, bellyOffset.y);
                foreach (Collider2D col in Physics2D.OverlapBoxAll(center, bellySize, 0))
                    if (GluttonyDamage.IsPlayerBody(col, player))
                    {
                        bellyAttempted = true;
                        GluttonyDamage.Apply(player, bellyDamage);
                        break;
                    }
            }
            if (clawOpen && !clawAttempted)
            {
                Vector2 center = body.position + new Vector2(clawOffset.x * facing, clawOffset.y);
                foreach (Collider2D col in Physics2D.OverlapBoxAll(center, clawSize, 0))
                    if (GluttonyDamage.IsPlayerBody(col, player)) { clawAttempted = true; GluttonyDamage.Apply(player, damage); break; }
            }
        }
        void BeginClaw()
        {
            action = Action.Claw; actionDeadline = Time.time + 3; clawAttempted = false; clawOpen = false;
            bellyOpen = false; preferBellyNext = true;
            SetMode(3);
        }
        void BeginBellyBash()
        {
            action = Action.BellyBash; actionDeadline = Time.time + 3;
            bellyOpen = false; bellyAttempted = false; clawOpen = false;
            preferBellyNext = false; nextBelly = Time.time + bellyCooldown;
            body.linearVelocity = new Vector2(0, body.linearVelocity.y);
            SetMode(9);
        }
        public void AnimationBellyWindup()
        {
            if (Fighting && action == Action.BellyBash)
                Sound(bellyWindupSound != null ? bellyWindupSound : clawWhoosh, 0.7f);
        }
        public void AnimationBellyOpen()
        {
            if (!Fighting || action != Action.BellyBash) return;
            bellyOpen = true;
            Sound(bellyImpactSound != null ? bellyImpactSound : slamImpact, 0.65f);
        }
        public void AnimationBellyClose() { bellyOpen = false; }
        void BeginJump()
        {
            action = Action.JumpWindup; actionStarted = Time.time; actionDeadline = Time.time + 2;
            launched = false; wasAirborne = false; nextJump = Time.time + jumpCooldown;
            float x = Mathf.Clamp(player.position.x, body.position.x - maximumJumpTravel, body.position.x + maximumJumpTravel);
            lockedAim = new Vector2(Mathf.Clamp(x, leftLimit, rightLimit), arena.transform.position.y + 0.06f);
            DrawLandingRing(); SetMode(5);
        }
        void BeginAcid()
        {
            action = Action.Acid; actionStarted = Time.time; actionDeadline = Time.time + acidAimSeconds + 3;
            lockedAim = TargetPoint(); nextAcid = Time.time + acidCooldown;
            // Show the planted-foot Idle clip during the warning instead of freezing a walking pose.
            animator.speed = 1; SetMode(0);
            UpdateAcidAim();
        }
        void UpdateAcidAim()
        {
            float elapsed = Time.time - actionStarted;
            if (elapsed < Mathf.Max(0, acidAimSeconds - acidLockSeconds)) lockedAim = TargetPoint();
            if (elapsed < acidAimSeconds)
            {
                aimLine.enabled = true; aimLine.positionCount = 2;
                aimLine.SetPosition(0, Muzzle()); aimLine.SetPosition(1, lockedAim);
                aimLine.startColor = aimLine.endColor = elapsed < acidAimSeconds - acidLockSeconds ?
                    new Color(0.7f, 1, 0.15f, 0.85f) : new Color(1, 0.65f, 0.08f, 1);
            }
            else { animator.speed = 1; SetMode(4); }
        }
        public void AnimationClawOpen() { if (Fighting && action == Action.Claw) { clawOpen = true; Sound(clawWhoosh); } }
        public void AnimationClawClose() { clawOpen = false; }
        public void AnimationFootstep() { if (Fighting && action == Action.None && OnGround() && footsteps != null && footsteps.Length > 0) Sound(footsteps[footstepIndex++ % footsteps.Length], 0.6f); }
        public void AnimationLaunch()
        {
            if (!Fighting || action != Action.JumpWindup || launched) return;
            float gravity = Mathf.Abs(Physics2D.gravity.y * body.gravityScale);
            if (gravity < 0.01f) { FinishAction(); return; }
            launched = true; action = Action.Airborne; actionDeadline = float.PositiveInfinity;
            float vy = Mathf.Sqrt(2 * gravity * jumpHeight);
            float flight = (vy + Mathf.Sqrt(vy * vy + 2 * gravity * Mathf.Max(0, body.position.y - lockedAim.y))) / gravity;
            body.linearVelocity = new Vector2((lockedAim.x - body.position.x) / Mathf.Max(0.1f, flight), vy);
            IgnorePlayerDuringJump();
            body.WakeUp(); SetMode(6); Sound(jumpLaunch);
        }
        void Land()
        {
            action = Action.Landing; actionDeadline = Time.time + 2;
            body.linearVelocity = Vector2.zero; landingRing.enabled = false; SetMode(8); Sound(slamImpact);
            GluttonyFrameFX.Spawn(slamFrames, body.position + Vector2.up * 0.1f, 12, new Vector3(2.4f, 1.5f, 1), visual, effectsMaterial);
            Vector2 center = body.position + Vector2.up * slamHeight * 0.5f;
            foreach (Collider2D col in Physics2D.OverlapBoxAll(center, new Vector2(slamRadius * 2, slamHeight), 0))
                if (GluttonyDamage.IsPlayerBody(col, player)) { GluttonyDamage.Apply(player, damage); break; }
        }
        public void AnimationAcidRelease()
        {
            if (!Fighting || action != Action.Acid) return;
            aimLine.enabled = false; Sound(acidSpit);
            var shotGO = new GameObject("Gluttony_Acid_Ball"); shotGO.transform.position = Muzzle();
            var shot = shotGO.AddComponent<GluttonyAcid2D>();
            shot.Configure(this, lockedAim); projectiles.RemoveAll(x => x == null); projectiles.Add(shot);
        }
        public void AnimationActionEnd()
        {
            if (action == Action.Claw || action == Action.Acid || action == Action.Landing || action == Action.BellyBash) FinishAction();
        }
        void FinishAction()
        {
            float delay = action == Action.BellyBash ? bellyRecovery : recovery;
            action = Action.None; clawOpen = false; bellyOpen = false; HideWarnings(); animator.speed = 1;
            nextAction = Time.time + delay; SetMode(0);
        }
        void CancelAction()
        {
            action = Action.None; clawOpen = false; bellyOpen = false; HideWarnings();
            if (animator != null) { animator.speed = 1; animator.SetInteger("Mode", 0); }
            foreach (GluttonyAcid2D shot in projectiles) if (shot != null) Destroy(shot.gameObject);
            projectiles.Clear();
        }
        void FacePlayer() { if (Mathf.Abs(player.position.x - body.position.x) > 0.1f) facing = player.position.x < body.position.x ? -1 : 1; if (visual != null) visual.flipX = facing > 0; }
        Vector2 Muzzle() => body.position + new Vector2(acidMuzzleOffset.x * facing, acidMuzzleOffset.y);
        Vector2 TargetPoint() { Collider2D col = ArenaReflection.BodyCollider(player); return col != null ? (Vector2)col.bounds.center : player.position + Vector2.up; }
        bool OnGround()
        {
            Bounds b = capsule.bounds;
            Vector2 center = new Vector2(b.center.x, b.min.y + 0.035f);
            foreach (Collider2D col in Physics2D.OverlapBoxAll(center, new Vector2(b.size.x * 0.72f, 0.16f), 0, groundLayers))
                if (col != capsule && !col.isTrigger && !col.transform.IsChildOf(transform) && !ArenaReflection.TemporaryPlatform(arena, col)) return true;
            return false;
        }
        void SetMode(int mode) { if (animator != null) animator.SetInteger("Mode", mode); }
        public void BeginArenaTransition()
        {
            CancelAction(); externalArenaTransition = true;
            RestoreJumpCollisions(true);
            if (animator != null) animator.speed = 1;
        }
        public void PlayArenaPose(int mode) { SetMode(mode); }
        public void ArenaDepartureSound() { Sound(jumpLaunch); }
        public void ArenaReturnImpact(bool applyDamage)
        {
            Sound(slamImpact);
            GluttonyFrameFX.Spawn(slamFrames, body.position + Vector2.up * .1f, 12, new Vector3(2.4f, 1.5f, 1), visual, effectsMaterial);
            if (!applyDamage || player == null) return;
            Vector2 center = body.position + Vector2.up * slamHeight * .5f;
            foreach (Collider2D col in Physics2D.OverlapBoxAll(center, new Vector2(slamRadius * 2, slamHeight), 0))
                if (GluttonyDamage.IsPlayerBody(col, player)) { GluttonyDamage.Apply(player, damage); break; }
        }
        public void EndArenaTransition()
        {
            externalArenaTransition = false; action = Action.None;
            clawOpen = false; bellyOpen = false; wasFighting = false;
            nextAction = Time.time + Mathf.Max(.35f, recovery);
            if (animator != null) { animator.speed = 1; SetMode(0); }
        }
        public void Sound(AudioClip clip, float multiplier = 1) { if (clip != null && audioSource != null) audioSource.PlayOneShot(clip, volume * multiplier); }
        LineRenderer MakeLine(string label, Color color, float width)
        {
            var go = new GameObject(label); go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>(); line.useWorldSpace = true; line.sharedMaterial = effectsMaterial;
            line.startWidth = line.endWidth = width; line.startColor = line.endColor = color;
            line.sortingLayerID = visual.sortingLayerID; line.sortingOrder = visual.sortingOrder + 8; line.enabled = false;
            return line;
        }
        void DrawLandingRing()
        {
            landingRing.enabled = true; landingRing.positionCount = 41;
            for (int i = 0; i <= 40; i++)
            {
                float a = i * Mathf.PI * 2 / 40;
                landingRing.SetPosition(i, new Vector3(lockedAim.x + Mathf.Cos(a) * slamRadius, lockedAim.y + Mathf.Sin(a) * 0.12f, 0));
            }
        }
        void HideWarnings() { if (aimLine != null) aimLine.enabled = false; if (landingRing != null) landingRing.enabled = false; if (animator != null) animator.speed = 1; }
        void IgnoreArenaDecks()
        {
            if (arena == null || arena.platformSet == null || arena.platformSet.platforms == null || capsule == null) return;
            foreach (Transform platform in arena.platformSet.platforms)
                if (platform != null) foreach (Collider2D col in platform.GetComponentsInChildren<Collider2D>(true)) Physics2D.IgnoreCollision(capsule, col, true);
        }
        void IgnorePlayerDuringJump()
        {
            if (player == null) return;
            foreach (Collider2D col in player.GetComponentsInChildren<Collider2D>())
                if (GluttonyDamage.IsPlayerBody(col, player) && !Physics2D.GetIgnoreCollision(capsule, col))
                {
                    Physics2D.IgnoreCollision(capsule, col, true);
                    if (!jumpIgnoredBodies.Contains(col)) jumpIgnoredBodies.Add(col);
                }
        }
        void ConfigureSolidBody()
        {
            if (!blockWalkingThrough || player == null || capsule == null) return;
            capsule.isTrigger = false;
            int layers = groundLayers.value;
            int priority = 100;
            foreach (Collider2D col in player.GetComponentsInChildren<Collider2D>())
                if (GluttonyDamage.IsPlayerBody(col, player))
                {
                    layers |= 1 << col.gameObject.layer;
                    priority = Mathf.Max(priority, col.layerOverridePriority < int.MaxValue ? col.layerOverridePriority + 1 : int.MaxValue);
                }
            // Unity 6 per-collider overrides: no global collision matrix change for other enemies.
            capsule.includeLayers = capsule.includeLayers.value | layers;
            capsule.excludeLayers = capsule.excludeLayers.value & ~layers;
            capsule.layerOverridePriority = priority;
        }
        void MaintainGroundCollision()
        {
            if (!blockWalkingThrough || player == null || capsule == null || !body.simulated || !OnGround() ||
                ArenaReflection.BoolProperty(ArenaReflection.Named(player.gameObject, "PlayerDash"), "IsDashing")) return;
            foreach (Collider2D col in player.GetComponentsInChildren<Collider2D>())
            {
                if (!GluttonyDamage.IsPlayerBody(col, player) || !col.enabled || !col.gameObject.activeInHierarchy) continue;
                if (Physics2D.GetIgnoreCollision(capsule, col))
                {
                    // Resolve a landing overlap before restoring solid contact. Move the boss, not the player.
                    if (capsule.Distance(col).isOverlapped)
                    {
                        Bounds b = capsule.bounds, p = col.bounds;
                        float dxRight = p.max.x - b.min.x + 0.04f;
                        float dxLeft = p.min.x - b.max.x - 0.04f;
                        bool playerLeft = p.center.x < b.center.x;
                        float dx = playerLeft ? dxRight : dxLeft;
                        float alternate = playerLeft ? dxLeft : dxRight;
                        float targetX = body.position.x + dx;
                        if (targetX < leftLimit || targetX > rightLimit) targetX = body.position.x + alternate;
                        targetX = Mathf.Clamp(targetX, leftLimit, rightLimit);
                        float shift = targetX - body.position.x;
                        // Ignore only the player pair; never push the boss through permanent walls.
                        bool wall = false;
                        foreach (RaycastHit2D hit in Physics2D.BoxCastAll(b.center, b.size * 0.95f, 0,
                            shift < 0 ? Vector2.left : Vector2.right, Mathf.Abs(shift), groundLayers))
                            if (hit.collider != null && !hit.collider.isTrigger && !hit.collider.transform.IsChildOf(transform) &&
                                !ArenaReflection.TemporaryPlatform(arena, hit.collider) && hit.normal.y < 0.5f)
                            { wall = true; break; }
                        if (!wall) body.position = new Vector2(targetX, body.position.y);
                    }
                    // If a wall prevents separation, remain pending rather than re-enable inside a body.
                    if (!capsule.Distance(col).isOverlapped) Physics2D.IgnoreCollision(capsule, col, false);
                }
            }
        }
        void RestoreJumpCollisions(bool force)
        {
            for (int i = jumpIgnoredBodies.Count - 1; i >= 0; i--)
            {
                Collider2D col = jumpIgnoredBodies[i];
                if (col == null) { jumpIgnoredBodies.RemoveAt(i); continue; }
                if (!force && ((player != null && ArenaReflection.BoolProperty(ArenaReflection.Named(player.gameObject, "PlayerDash"), "IsDashing")) || capsule.bounds.Intersects(col.bounds))) continue;
                if (capsule.gameObject.activeInHierarchy && col.gameObject.activeInHierarchy) Physics2D.IgnoreCollision(capsule, col, false);
                jumpIgnoredBodies.RemoveAt(i);
            }
        }
        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red; Gizmos.DrawWireCube(transform.position + new Vector3(clawOffset.x * facing, clawOffset.y), clawSize);
            Gizmos.color = Color.cyan; Gizmos.DrawWireCube(transform.position + new Vector3(bellyOffset.x * facing, bellyOffset.y), bellySize);
            Gizmos.color = Color.yellow; Gizmos.DrawWireCube(transform.position + Vector3.up * slamHeight * 0.5f, new Vector3(slamRadius * 2, slamHeight));
        }
    }
}
