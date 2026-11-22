using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public sealed class PrisonColiseum2D : MonoBehaviour
{
    [System.Serializable] public sealed class SpawnLane
    {
        public Transform left, right;
        public SpriteRenderer leftWarning, rightWarning;
        public GameObject leftEsbirro, rightEsbirro, leftLlorona, rightLlorona;
    }
    public Rigidbody2D player;
    public Health playerHealth;
    public Collider2D playerCollider;
    public ColiseumPlayerLock2D playerLock;
    public ColiseumPresentation2D ui;
    public ColiseumVisibility2D visibility;
    public ColiseumAudio2D sounds;
    public float roomLength = 100f;
    public Transform entranceSpawn, exitSpawn;
    public bool saveEntranceCheckpoint = true;
    [Header("Survival")]
    [Min(10f)] public float survivalSeconds = 120f;
    [Min(.5f)] public float spawnInterval = 3.3f;
    [Min(1)] public int maximumLivingEnemies = 8;
    [Range(0f, 1f)] public float lloronaChance = .35f;
    [Min(0)] public int maximumLivingLloronas = 3;
    private int lloronaPopulation = 0;
    [Min(.1f)] public float spawnWarningSeconds = .65f;
    [Min(1f)] public float spawnSafetyDistance = 4f;
    [Tooltip("0 keeps continuous spawning. A positive value inserts a short rest after each group.")]
    [Min(0)] public int spawnGroupSize;
    [Min(0f)] public float spawnGroupRest = 5f;
    public SpawnLane[] lanes;
    public Transform enemyContainer, projectileContainer, soulContainer;
    [Header("Gates and jailer")]
    public Collider2D leftGate, rightGate;
    public ColiseumGate2D leftAnimatedGate, rightAnimatedGate;
    public ColiseumRoomCamera2D roomView;
    public Transform leftGateVisual, rightGateVisual;
    public Transform jailer, jailerEscape;
    public SpriteRenderer jailerSprite;
    public string[] openingLines = {
        "Has abierto puertas que debieron seguir cerradas.",
        "Creíste que nadie había oído tus pasos... Qué ingenuo.",
        "¡Bajen las rejas! Quiero verlo caer." };
    public string[] endingLines = {
        "¡Maldita sea! ¡Apartaos!",
        "¡No dejaré que me alcances!" };
    [Header("Optional audio")]
    public AudioSource combatMusic;
    public UnityEvent onCombatStarted = new UnityEvent();
    public UnityEvent onSurvived = new UnityEvent();
    public UnityEvent onReset = new UnityEvent();
    private enum Stage { Waiting, Intro, Closing, Combat, Outro, Escaping, Cleared, Dead }
    private Stage stage;
    private bool entered, wasDead, completed, legacyMusicStarted;
    private float elapsed, nextSpawn;
    private int side, spawned;
    private Coroutine escape, intro;
    private Vector3 jailerHome, jailerScale;
    private bool jailerFlip;
    private readonly List<ColiseumEnemyLink2D> actors = new List<ColiseumEnemyLink2D>();
    private sealed class Pending { public SpawnLane lane; public bool left, llorona; public float time; }
    private readonly List<Pending> pending = new List<Pending>();
    public bool IsFighting => stage == Stage.Combat;
    public bool IsEscaping => stage == Stage.Escaping;
    public bool IsTalking => stage == Stage.Intro || stage == Stage.Outro;
    public bool IsCleared => completed;
    public bool AcceptDrops => stage == Stage.Combat;
    public float Remaining => Mathf.Max(0f, survivalSeconds - elapsed);
    public int LivingEnemies
    {
        get { int n = 0; foreach (var a in actors) if (a != null && a.IsAlive) n++; return n; }
    }
    private int LivingLloronas
    {
        get { int count = 0; foreach (var actor in actors) if (actor != null && actor.IsAlive && actor.GetComponent<LloronaPatrol>() != null) count++; return count; }
    }
    private int ReservedLloronas
    {
        get { int count = LivingLloronas; foreach (var spawn in pending) if (spawn.llorona) count++; return count; }
    }
    private void Awake()
    {
        if (jailer != null) { jailerHome = jailer.localPosition; jailerScale = jailer.localScale; }
        if (jailerSprite != null) jailerFlip = jailerSprite.flipX;
        SetGates(false); HideWarnings();
    }
    private void OnEnable()
    {
        if (playerHealth != null)
        { playerHealth.OnDeath += Died; playerHealth.OnHealthChanged += HealthChanged; }
    }
    private void HealthChanged(int current, int maximum)
    {
        if (current <= 0) { if (playerLock != null) playerLock.Release(); return; }
        if (!wasDead) return;
        wasDead = false;
        if (!completed) ResetAttempt(); else stage = Stage.Cleared;
    }
    private void Died()
    {
        wasDead = true;
        if (sounds != null) sounds.StopAll();
        StopJailerWalk();
        if (intro != null) StopCoroutine(intro); intro = null;
        if (roomView != null) roomView.ClearShot();
        if (escape != null) StopCoroutine(escape); escape = null;
        if (ui != null) ui.CancelDialogue();
        if (playerLock != null) playerLock.Release();
        ClearActors(); ClearChildren(soulContainer); SetGates(false);
        StopBattleMusic();
        stage = Stage.Dead;
    }
    private void Update()
    {
        if (player == null || playerHealth == null || playerHealth.IsDead || Time.timeScale <= 0f) return;
        Vector3 p = transform.InverseTransformPoint(player.position);
        bool inside = p.x >= 0f && p.x <= roomLength && p.y > -8f && p.y < 28f;
        if (!inside)
        {
            if (stage == Stage.Combat || stage == Stage.Intro || stage == Stage.Closing || stage == Stage.Outro || stage == Stage.Escaping) ResetAttempt();
            entered = false; return;
        }
        if (!entered)
        {
            entered = true;
            if (!completed && saveEntranceCheckpoint && entranceSpawn != null)
                player.GetComponent<PlayerRespawn>()?.SetCheckpoint(entranceSpawn.position);
        }
        if (stage == Stage.Waiting && Mathf.Abs(p.x - roomLength * .5f) < 4f && p.y < 13f) StartIntro();
        if (stage != Stage.Combat) return;
        elapsed = Mathf.Min(survivalSeconds, elapsed + Time.deltaTime);
        if (Remaining <= 0f) { EndCombat(); return; }
        actors.RemoveAll(a => a == null);
        TickSpawns();
        nextSpawn -= Time.deltaTime;
        if (nextSpawn <= 0f && LivingEnemies + pending.Count < maximumLivingEnemies)
        { ScheduleSpawn(); nextSpawn = Mathf.Max(.5f, spawnInterval); }
    }
    private void StartIntro()
    {
        stage = Stage.Intro;
        playerLock.Acquire();
        intro = StartCoroutine(IntroSequence());
    }
    private IEnumerator ShowGate(ColiseumGate2D gate, bool close)
    {
        if (gate == null) yield break;
        if (roomView != null) roomView.SetShot(gate.cameraFocus, gate.cameraSize);
        yield return new WaitForSeconds(.65f);
        yield return gate.Slide(close);
        yield return new WaitForSeconds(.25f);
    }
    private IEnumerator IntroSequence()
    {
        // The jailer speaks first. His command then starts the gate camera shots.
        if (roomView != null) roomView.ClearShot();
        yield return new WaitForSeconds(.8f);
        if (sounds != null) sounds.Jailer();
        intro = null;
        ui.OpenDialogue("EL CARCELERO", openingLines, () => {
            if (stage == Stage.Intro && !playerHealth.IsDead) intro = StartCoroutine(CloseAndStartCombat());
        });
    }
    private IEnumerator CloseAndStartCombat()
    {
        stage = Stage.Closing;
        if (leftGate != null) leftGate.enabled = true;
        if (rightGate != null) rightGate.enabled = true;
        if (leftAnimatedGate != null || rightAnimatedGate != null)
        {
            yield return ShowGate(leftAnimatedGate, true);
            yield return ShowGate(rightAnimatedGate, true);
        }
        else SetGates(true);
        if (roomView != null) roomView.ClearShot();
        yield return new WaitForSeconds(.7f);
        if (playerHealth == null || playerHealth.IsDead) yield break;
        intro = null; playerLock.Release(); stage = Stage.Combat; elapsed = 0f; nextSpawn = .4f; spawned = 0; lloronaPopulation = 0;
        StartBattleMusic();
        onCombatStarted.Invoke();
    }
    private void StartBattleMusic()
    {
        if (sounds != null && sounds.StartCombatMusic()) return;
        if (combatMusic != null) { combatMusic.Play(); legacyMusicStarted = true; }
    }
    private void StopBattleMusic()
    {
        if (sounds != null) sounds.EndCombatMusic();
        if (legacyMusicStarted && combatMusic != null) combatMusic.Stop();
        legacyMusicStarted = false;
    }
    private void EndCombat()
    {
        stage = Stage.Outro;
        // Remove living enemies without calling Kill: no false kills or soul rewards.
        ClearActors();
        StopBattleMusic();
        playerLock.Acquire();
        ui.OpenDialogue("EL CARCELERO", endingLines, () => {
            if (stage == Stage.Outro && !playerHealth.IsDead) { stage = Stage.Escaping; escape = StartCoroutine(Escape()); }
        });
    }
    private IEnumerator Escape()
    {
        if (sounds != null) sounds.BeginEscape();
        if (jailer != null && jailerEscape != null)
        {
            var walk = jailer.GetComponent<ColiseumJailerWalk2D>();
            bool left = jailerEscape.position.x < jailer.position.x;
            if (walk != null) walk.BeginWalk(left);
            else if (jailerSprite != null) jailerSprite.flipX = left;
            Vector3 from = jailer.position;
            Vector3 to = new Vector3(jailerEscape.position.x, from.y, from.z);
            float speed = walk != null ? Mathf.Max(.1f, walk.walkSpeed) : 2.4f;
            float duration = Mathf.Max(.5f, Vector3.Distance(from, to) / speed), time = 0f;
            while (time < duration)
            {
                time += Time.deltaTime;
                Vector3 point = Vector3.Lerp(from, to, Mathf.Clamp01(time / duration));
                jailer.position = point;
                yield return null;
            }
            if (walk != null) walk.StopWalk();
            jailer.gameObject.SetActive(false);
        }
        if (sounds != null) sounds.StopEscape();
        if (leftAnimatedGate != null || rightAnimatedGate != null)
        {
            yield return ShowGate(leftAnimatedGate, false);
            yield return ShowGate(rightAnimatedGate, false);
        }
        if (roomView != null) roomView.ClearShot();
        completed = true; stage = Stage.Cleared; escape = null;
        SetGates(false); playerLock.Release();
        onSurvived.Invoke();
        ui.ShowNotice("LAS REJAS SE ABREN", "El carcelero ha huido. La salida está libre.", 4f);
    }
    private void ScheduleSpawn()
    {
        if (lanes == null || lanes.Length == 0) return;
        side = 1 - side;
        int first = Random.Range(0, lanes.Length);
        for (int attempt = 0; attempt < lanes.Length * 2; attempt++)
        {
            var lane = lanes[(first + attempt / 2) % lanes.Length];
            bool left = (attempt % 2 == 0) ? side == 0 : side != 0;
            Transform point = left ? lane.left : lane.right;
            if (point == null || Vector2.Distance(point.position, player.position) < spawnSafetyDistance) continue;
            bool occupied = false;
            foreach (var p in pending) if (p.lane == lane && p.left == left) occupied = true;
            if (occupied) continue;
            int reserved = ReservedLloronas;
            bool replacement = reserved < Mathf.Min(lloronaPopulation, maximumLivingLloronas);
            bool chooseLlorona = reserved < maximumLivingLloronas
                && (replacement || spawned == 1 || (spawned > 1 && Random.value < lloronaChance));
            pending.Add(new Pending { lane = lane, left = left, llorona = chooseLlorona, time = 0f });
            var glow = left ? lane.leftWarning : lane.rightWarning;
            if (glow != null) glow.enabled = true;
            if (sounds != null) sounds.Spawn();
            return;
        }
    }
    private void TickSpawns()
    {
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            var p = pending[i]; p.time += Time.deltaTime;
            if (p.time < spawnWarningSeconds) continue;
            var point = p.left ? p.lane.left : p.lane.right;
            var glow = p.left ? p.lane.leftWarning : p.lane.rightWarning;
            if (glow != null) glow.enabled = false;
            pending.RemoveAt(i);
            if (point == null || Vector2.Distance(point.position, player.position) < spawnSafetyDistance) continue;
            GameObject template = p.llorona ? (p.left ? p.lane.leftLlorona : p.lane.rightLlorona) : (p.left ? p.lane.leftEsbirro : p.lane.rightEsbirro);
            if (template == null || LivingEnemies >= maximumLivingEnemies) continue;
            if (p.llorona && LivingLloronas >= maximumLivingLloronas) continue;
            Vector3 position = point.position;
            var capsule = template.GetComponent<CapsuleCollider2D>();
            if (capsule != null) position.y += (capsule.size.y * .5f - capsule.offset.y) * Mathf.Abs(template.transform.lossyScale.y) + .08f;
            var enemy = Instantiate(template, position, Quaternion.identity, enemyContainer);
            enemy.SetActive(true); spawned++;
            if (spawnGroupSize > 0 && spawned % spawnGroupSize == 0)
                nextSpawn = Mathf.Max(nextSpawn, spawnGroupRest);
            if (visibility != null) visibility.PrepareEnemy(enemy);
            // Settle the physical feet on this lane; never launch enemies upwards.
            Physics2D.SyncTransforms();
            var body = enemy.GetComponent<Rigidbody2D>();
            var physical = enemy.GetComponent<CapsuleCollider2D>();
            if (physical != null && physical.enabled)
            {
                Vector3 aligned = enemy.transform.position;
                aligned.y += point.position.y + .03f - physical.bounds.min.y;
                enemy.transform.position = aligned;
                if (body != null) { body.position = aligned; body.linearVelocity = Vector2.zero; }
            }
            KeepSpawnInsideGates(enemy, physical, body);
            var link = enemy.GetComponent<ColiseumEnemyLink2D>(); if (link != null) actors.Add(link);
            if (p.llorona) lloronaPopulation = Mathf.Max(lloronaPopulation, LivingLloronas);
            var esbirro = enemy.GetComponent<EnemyPatrol>(); if (esbirro != null) esbirro.AlertFromHit(player.transform);
            var llorona = enemy.GetComponent<LloronaPatrol>(); if (llorona != null) llorona.AlertFromHit(player.transform);
        }
    }
    private void KeepSpawnInsideGates(GameObject enemy, Collider2D physical, Rigidbody2D body)
    {
        if (physical == null || !physical.enabled) return;
        Physics2D.SyncTransforms();
        Bounds occupied = physical.bounds;
        var link = enemy.GetComponent<ColiseumEnemyLink2D>();
        if (link != null && link.mainSprite != null && link.mainSprite.sprite != null)
            occupied.Encapsulate(link.mainSprite.bounds);
        float moveX = 0f;
        const float margin = .4f;
        if (leftGate != null && leftGate.enabled)
            moveX = Mathf.Max(moveX, leftGate.bounds.max.x + margin - occupied.min.x);
        if (rightGate != null && rightGate.enabled)
            moveX = Mathf.Min(moveX, rightGate.bounds.min.x - margin - occupied.max.x);
        if (Mathf.Abs(moveX) < .001f) return;
        Vector3 position = enemy.transform.position; position.x += moveX;
        enemy.transform.position = position;
        if (body != null) { body.position = position; body.linearVelocity = Vector2.zero; }
        Physics2D.SyncTransforms();
    }
    private void HideWarnings()
    {
        if (lanes == null) return;
        foreach (var lane in lanes)
        { if (lane.leftWarning != null) lane.leftWarning.enabled = false; if (lane.rightWarning != null) lane.rightWarning.enabled = false; }
    }
    private static void ClearChildren(Transform scope)
    {
        if (scope == null) return;
        for (int i = scope.childCount - 1; i >= 0; i--)
        { var g = scope.GetChild(i).gameObject; g.SetActive(false); Destroy(g); }
    }
    private void ClearActors()
    { pending.Clear(); HideWarnings(); ClearChildren(enemyContainer); ClearChildren(projectileContainer); actors.Clear(); }
    private void StopJailerWalk()
    { if (jailer != null) { var walk = jailer.GetComponent<ColiseumJailerWalk2D>(); if (walk != null) walk.StopWalk(); } }
    private void ResetAttempt()
    {
        if (sounds != null) sounds.StopAll();
        StopJailerWalk();
        if (intro != null) StopCoroutine(intro); intro = null;
        if (roomView != null) roomView.ClearShot();
        if (escape != null) StopCoroutine(escape); escape = null;
        if (ui != null) ui.CancelDialogue();
        if (playerLock != null) playerLock.Release();
        ClearActors(); ClearChildren(soulContainer); SetGates(false);
        elapsed = nextSpawn = 0f; lloronaPopulation = 0;
        StopBattleMusic();
        if (jailer != null)
        { jailer.gameObject.SetActive(!completed); jailer.localPosition = jailerHome; jailer.localScale = jailerScale; }
        if (jailerSprite != null) jailerSprite.flipX = jailerFlip;
        stage = completed ? Stage.Cleared : Stage.Waiting;
        onReset.Invoke();
    }
    private void SetGates(bool closed)
    {
        bool animated = leftAnimatedGate != null || rightAnimatedGate != null;
        bool changed = (leftGate != null && leftGate.enabled != closed) || (rightGate != null && rightGate.enabled != closed);
        if (!animated && changed && sounds != null && Time.timeScale > 0f) sounds.Gates(closed);
        if (leftAnimatedGate != null) leftAnimatedGate.SetImmediate(closed);
        else if (leftGate != null) leftGate.enabled = closed;
        if (rightAnimatedGate != null) rightAnimatedGate.SetImmediate(closed);
        else if (rightGate != null) rightGate.enabled = closed;
        if (leftGateVisual != null) leftGateVisual.gameObject.SetActive(leftAnimatedGate == null && closed);
        if (rightGateVisual != null) rightGateVisual.gameObject.SetActive(rightAnimatedGate == null && closed);
    }
    private void OnDisable()
    {
        if (playerHealth != null) { playerHealth.OnDeath -= Died; playerHealth.OnHealthChanged -= HealthChanged; }
        ResetAttempt();
    }
}
