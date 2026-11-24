using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Events;

namespace Echoes.GluttonyArena
{
    public sealed class BossArenaController2D : MonoBehaviour
    {
        public enum ArenaPhase
        {
            Waiting,
            BossFight,
            Wave,
            Victory,
            PlayerDefeated,
            BossLeaving,
            BossReturning
        }

        [Header("Scene References")]
        public Rigidbody2D player;
        public GameObject bossRoot;

        [Tooltip("Your existing Health component (CurrentHealth / MaxHealth).")]
        public MonoBehaviour bossHealth;

        public Transform bossReturnPoint;
        public TemporaryPlatformSet2D platformSet;
        public ArenaLever2D lever;
        public ArenaCamera2D arenaCamera;
        public Collider2D[] gates;

        [Header("Boss Departure / Return")]
        public ArenaBossTransition2D bossTransition;
        public bool animateFirstArrival = true;
        public bool EntryTransitionInProgress { get; private set; }
        public bool IsBossTransitioning => Phase == ArenaPhase.BossLeaving || Phase == ArenaPhase.BossReturning;
        Coroutine bossPhaseRoutine;
        bool entranceHidBoss;
        bool simulationCaptured;

        [Header("Wave Thresholds - Percentage of Boss Life")]
        [Range(0.01f, 0.99f)]
        public float firstThreshold = 0.70f;

        [Range(0.01f, 0.99f)]
        public float secondThreshold = 0.35f;

        [Min(3)]
        public float waveSeconds = 30;

        [Min(1)]
        public float spawnInterval = 12;

        [Tooltip("Regular enemy cap only. The extra Llorona has a separate one-per-wave slot.")]
        [Min(2)]
        public int maximumLivingEnemies = 4;

        public GameObject[] enemyPrefabs;

        [Header("V4 Wave Dynamics")]
        public bool finishWaveOnKillGoal = true;

        [Min(1)]
        public int killsToReturnBoss = 4;

        public bool enableEnemyPlatformDescent = true;
        public bool enableLloronaAimedAttacks = true;

        [Min(0)]
        public float enemyDescentDelay = 1;

        [Min(0.25f)]
        public float lloronaAimWindup = 0.85f;

        [Min(1)]
        public float lloronaAimCooldown = 3.8f;

        [Min(1)]
        public float lloronaAimRange = 14;

        [Header("Extra Llorona - One Per Wave")]
        [Tooltip("One extra Llorona in addition to the regular enemy cap. Keeps its own original AI and animation.")]
        public GameObject lloronaPrefab;

        public Transform lloronaLeftSpawn;
        public Transform lloronaRightSpawn;

        [Header("Regular Enemy Spawn Points")]
        public Transform leftGroundSpawn;
        public Transform rightGroundSpawn;

        // Conservado para escenas anteriores.
        [HideInInspector]
        public Transform[] upperSpawns;

        public Transform patrolLeft;
        public Transform patrolRight;
        public Transform enemyContainer;

        [Tooltip("Assign Player and patrol markers to spawned enemies.")]
        public bool bindEnemyReferences = true;

        [Header("Events - Connect Existing Boss AI / Cinematics Here")]
        public UnityEvent onFightStarted = new UnityEvent();
        public UnityEvent onBossHidden = new UnityEvent();
        public UnityEvent onBossReturned = new UnityEvent();
        public UnityEvent onVictory = new UnityEvent();
        public UnityEvent onPlayerDefeated = new UnityEvent();

        public ArenaPhase Phase { get; private set; } =
            ArenaPhase.Waiting;

        public float WaveRemaining { get; private set; }
        public int WaveNumber { get; private set; }
        public int WaveKills { get; private set; }

        public int LivingEnemies
        {
            get
            {
                Prune();
                return enemies.Count + lloronas.Count;
            }
        }

        public float HealthFraction =>
            lastMax > 0
                ? Mathf.Clamp01(lastHealth / lastMax)
                : 1;

        public bool HealthConnected => bossReader.Bound;
        public float HealthValue => lastHealth;
        public float HealthMaximum => lastMax;

        private readonly List<GameObject> enemies =
            new List<GameObject>();

        private readonly List<GameObject> lloronas =
            new List<GameObject>();

        private readonly ArenaHealthReader bossReader =
            new ArenaHealthReader();

        private readonly ArenaHealthReader playerReader =
            new ArenaHealthReader();

        private bool firstUsed;
        private bool secondUsed;
        private bool boundBossWasActive;
        private bool previousBossSimulation;
        private bool playerHealthWasBound;

        private float nextSpawn;
        private float lastHealth = 1;
        private float lastMax = 1;

        private void Start()
        {
            if (bossHealth == null)
                bossHealth = ArenaHealthReader.Find(bossRoot);

            bossReader.Bind(bossHealth);

            playerReader.Bind(
                player != null
                    ? ArenaHealthReader.Find(player.gameObject)
                    : null
            );

            playerHealthWasBound = playerReader.Bound;

            bossReader.SubscribeDeath(CompleteFight);
            playerReader.SubscribeDeath(DefeatPlayer);

            CaptureBossSimulation();
            SetGates(false);
        }

        private void Update()
        {
            // CAMBIO:
            // Al reaparecer, recuperar la vida del jefe,
            // reiniciar las oleadas y comenzar otra vez.
            if (Phase == ArenaPhase.PlayerDefeated)
            {
                if (playerReader.Read(
                        out _,
                        out _,
                        out bool stillDead) &&
                    !stillDead)
                {
                    ResetFight();
                    BeginFight();
                }

                return;
            }

            if (Phase == ArenaPhase.Waiting ||
                Phase == ArenaPhase.Victory)
            {
                return;
            }

            if (player == null ||
                (playerHealthWasBound &&
                 (!playerReader.Read(
                      out _,
                      out _,
                      out bool playerDead) ||
                  playerDead)))
            {
                DefeatPlayer();
                return;
            }

            bool readable = bossReader.Read(
                out float hp,
                out float max,
                out bool dead
            );

            if (readable)
            {
                lastHealth = hp;
                lastMax = max;
            }

            if ((readable && dead) ||
                (bossReader.Source == null && boundBossWasActive))
            {
                CompleteFight();
                return;
            }

            if (IsBossTransitioning) return;

            if (Phase == ArenaPhase.Wave)
            {
                Prune();

                if (finishWaveOnKillGoal &&
                    WaveKills >= killsToReturnBoss)
                {
                    EndWave();
                    return;
                }

                WaveRemaining = Mathf.Max(
                    0,
                    WaveRemaining - Time.deltaTime
                );

                if (WaveRemaining <= 0)
                {
                    EndWave();
                    return;
                }

                if (Time.time >= nextSpawn)
                {
                    SpawnGroundPair();
                    nextSpawn = Time.time + spawnInterval;
                }

                return;
            }

            if (!readable)
                return;

            float ratio = hp / max;

            if (!firstUsed && ratio <= firstThreshold)
            {
                firstUsed = true;
                StartWave();
            }
            else if (firstUsed &&
                     !secondUsed &&
                     ratio <= secondThreshold)
            {
                secondUsed = true;
                StartWave();
            }
        }

        public void BeginFight()
        {
            if (Phase != ArenaPhase.Waiting || EntryTransitionInProgress)
                return;

            if (player == null || bossRoot == null)
            {
                Debug.LogError(
                    "Boss Arena: assign Player and Boss Root before starting.",
                    this
                );
                return;
            }

            if (bossHealth == null)
                bossHealth = ArenaHealthReader.Find(bossRoot);

            if (!bossReader.Bind(bossHealth))
            {
                Debug.LogError(
                    "Boss Arena: Boss Health needs public " +
                    "CurrentHealth and MaxHealth properties.",
                    this
                );
                return;
            }

            playerReader.Bind(
                ArenaHealthReader.Find(player.gameObject)
            );

            playerHealthWasBound = playerReader.Bound;
            boundBossWasActive = true;

            CaptureBossSimulation();
            Phase = animateFirstArrival ? ArenaPhase.BossReturning : ArenaPhase.BossFight;

            SetGates(true);

            if (arenaCamera != null)
                arenaCamera.Activate();

            onFightStarted.Invoke();
            if (animateFirstArrival) bossPhaseRoutine = StartCoroutine(ReturnBoss());
            else if (bossRoot != null) bossRoot.SetActive(true);
        }

        void CaptureBossSimulation()
        {
            if (simulationCaptured || bossRoot == null) return;
            var body = bossRoot.GetComponent<Rigidbody2D>();
            previousBossSimulation = body == null || body.simulated;
            simulationCaptured = true;
        }
        ArenaBossTransition2D Motion()
        {
            if (bossTransition == null) bossTransition = GetComponent<ArenaBossTransition2D>();
            if (bossTransition == null) bossTransition = gameObject.AddComponent<ArenaBossTransition2D>();
            bossTransition.arena = this; return bossTransition;
        }
        private void StartWave()
        {
            if (bossRoot == null || Phase != ArenaPhase.BossFight) return;
            CaptureBossSimulation(); Phase = ArenaPhase.BossLeaving;
            if (lever != null) lever.Cancel();
            bossPhaseRoutine = StartCoroutine(LeaveForWave());
        }
        IEnumerator LeaveForWave()
        {
            yield return Motion().JumpAway(previousBossSimulation);
            if (Phase != ArenaPhase.BossLeaving) yield break;
            Phase = ArenaPhase.Wave;
            WaveNumber++; WaveRemaining = waveSeconds; WaveKills = 0;
            var body = bossRoot != null ? bossRoot.GetComponent<Rigidbody2D>() : null;
            if (body != null) { body.linearVelocity = Vector2.zero; body.simulated = false; }
            if (bossRoot != null) bossRoot.SetActive(false);
            if (lever != null) lever.Cancel();
            if (platformSet != null) platformSet.Deactivate();
            onBossHidden.Invoke(); SpawnGroundPair(); SpawnLlorona();
            nextSpawn = Time.time + spawnInterval; bossPhaseRoutine = null;
        }
        private void EndWave()
        {
            if (Phase != ArenaPhase.Wave) return;
            Phase = ArenaPhase.BossReturning;
            CleanupEnemies();
            if (lever != null) lever.Cancel();
            if (platformSet != null) platformSet.Deactivate(true);
            bossPhaseRoutine = StartCoroutine(ReturnBoss());
        }
        IEnumerator ReturnBoss()
        {
            yield return Motion().DropIn(previousBossSimulation);
            if (Phase != ArenaPhase.BossReturning) yield break;
            Phase = ArenaPhase.BossFight; onBossReturned.Invoke(); bossPhaseRoutine = null;
        }
        void CancelBossMotion()
        {
            if (bossPhaseRoutine != null) StopCoroutine(bossPhaseRoutine);
            bossPhaseRoutine = null;
            if (bossTransition != null) bossTransition.CancelAndRestore();
        }
        public void SetEntranceTransitionPending(bool value) { EntryTransitionInProgress = value; }
        public void PrepareEntrancePresentation()
        {
            if (Phase != ArenaPhase.Waiting) return;
            CaptureBossSimulation(); EntryTransitionInProgress = true;
            if (arenaCamera != null) arenaCamera.Activate();
            entranceHidBoss = animateFirstArrival && bossRoot != null && bossRoot.activeSelf;
            if (entranceHidBoss) bossRoot.SetActive(false);
        }
        public void FinishEntrancePresentation(bool startFight)
        {
            EntryTransitionInProgress = false;
            if (startFight) BeginFight();
            else
            {
                if (entranceHidBoss && bossRoot != null) bossRoot.SetActive(true);
                if (arenaCamera != null) arenaCamera.Release();
            }
            entranceHidBoss = false;
        }

        public void CompleteFight()
        {
            if (Phase == ArenaPhase.Victory)
                return;

            Phase = ArenaPhase.Victory;
            CancelBossMotion();
            lastHealth = 0;

            CleanupEnemies();

            if (lever != null)
                lever.Cancel();

            if (platformSet != null)
                platformSet.Deactivate(true);

            SetGates(false);
            onVictory.Invoke();
        }

        private void DefeatPlayer()
        {
            if (Phase == ArenaPhase.Waiting ||
                Phase == ArenaPhase.Victory ||
                Phase == ArenaPhase.PlayerDefeated)
            {
                return;
            }

            Phase = ArenaPhase.PlayerDefeated;
            CancelBossMotion();

            CleanupEnemies();

            ArenaHealingSoulSpawner2D rewards =
                GetComponent<ArenaHealingSoulSpawner2D>();

            if (rewards != null)
                rewards.ResetDrops();

            if (lever != null)
                lever.Cancel();

            if (platformSet != null)
                platformSet.Deactivate(true);

            if (bossRoot != null && !bossRoot.activeSelf)
            {
                Rigidbody2D body =
                    bossRoot.GetComponent<Rigidbody2D>();

                if (body != null)
                    body.simulated = previousBossSimulation;

                bossRoot.SetActive(true);
            }

            SetGates(false);

            // Keep the arena view while PlayerRespawn plays the death animation
            // and shows its menu. ResetFight releases it after the player is alive;
            // BeginFight reactivates/snaps it before that frame can render.
            // Releasing here exposes the previous camera, which can be off-room.

            onPlayerDefeated.Invoke();
        }

        public void ResetFight()
        {
            if (!Application.isPlaying)
                return;

            CancelBossMotion(); EntryTransitionInProgress = false;
            CleanupEnemies();

            ArenaHealingSoulSpawner2D rewards =
                GetComponent<ArenaHealingSoulSpawner2D>();

            if (rewards != null)
                rewards.ResetDrops();

            if (lever != null)
                lever.Cancel();

            if (platformSet != null)
                platformSet.Deactivate(true);

            firstUsed = false;
            secondUsed = false;

            WaveNumber = 0;
            WaveRemaining = 0;
            WaveKills = 0;

            if (bossRoot != null)
            {
                if (bossReturnPoint != null)
                {
                    bossRoot.transform.position =
                        bossReturnPoint.position;
                }

                var resetBody = bossRoot.GetComponent<Rigidbody2D>();
                if (resetBody != null)
                {
                    resetBody.position = bossRoot.transform.position; resetBody.linearVelocity = Vector2.zero;
                    resetBody.simulated = previousBossSimulation;
                }
                bossRoot.SetActive(true);

                if (bossHealth != null)
                {
                    bossHealth.GetType()
                        .GetMethod("ResetHealth", Type.EmptyTypes)
                        ?.Invoke(bossHealth, null);
                }
            }

            lastHealth = lastMax;

            SetGates(false);

            if (arenaCamera != null)
                arenaCamera.Release();

            Phase = ArenaPhase.Waiting;
        }

        private void SpawnGroundPair()
        {
            Prune();

            if (maximumLivingEnemies - enemies.Count < 2)
                return;

            SpawnAt(leftGroundSpawn);
            SpawnAt(rightGroundSpawn);
        }

        private void SpawnAt(Transform point)
        {
            Prune();

            if (point == null ||
                enemyPrefabs == null ||
                enemyPrefabs.Length == 0 ||
                enemies.Count >= maximumLivingEnemies)
            {
                return;
            }

            var options = new List<GameObject>();

            foreach (GameObject prefab in enemyPrefabs)
            {
                if (prefab != null)
                    options.Add(prefab);
            }

            if (options.Count == 0)
                return;

            GameObject clone = CreateEnemy(
                options[UnityEngine.Random.Range(0, options.Count)],
                point
            );

            enemies.Add(clone);
        }

        private void SpawnLlorona()
        {
            if (lloronaPrefab == null)
                return;

            Transform point = WaveNumber % 2 == 1
                ? lloronaRightSpawn
                : lloronaLeftSpawn;

            if (point == null)
            {
                point = WaveNumber % 2 == 1
                    ? rightGroundSpawn
                    : leftGroundSpawn;
            }

            if (point != null)
                lloronas.Add(CreateEnemy(lloronaPrefab, point));
        }

        private GameObject CreateEnemy(
            GameObject prefab,
            Transform point)
        {
            GameObject clone = Instantiate(
                prefab,
                point.position,
                Quaternion.identity,
                enemyContainer
            );

            clone.name += "_ArenaWave";

            if (bindEnemyReferences)
            {
                foreach (MonoBehaviour behaviour in
                         clone.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (behaviour == null)
                        continue;

                    SetTransform(
                        behaviour,
                        "player",
                        player != null ? player.transform : null
                    );

                    Transform left = point.childCount > 0
                        ? point.GetChild(0)
                        : patrolLeft;

                    Transform right = point.childCount > 1
                        ? point.GetChild(1)
                        : patrolRight;

                    SetTransform(behaviour, "patrolLeft", left);
                    SetTransform(behaviour, "patrolRight", right);
                }
            }

            clone.SetActive(true);

            ArenaWaveMember member =
                clone.GetComponent<ArenaWaveMember>();

            if (member == null)
                member = clone.AddComponent<ArenaWaveMember>();

            member.Configure(this, WaveNumber);

            if (enableEnemyPlatformDescent)
            {
                ArenaEnemyPlatformDrop2D descent =
                    clone.GetComponent<ArenaEnemyPlatformDrop2D>();

                if (descent == null)
                    descent = clone.AddComponent<ArenaEnemyPlatformDrop2D>();

                descent.descentDelay = enemyDescentDelay;
                descent.Configure(this);
            }

            if (enableLloronaAimedAttacks &&
                ArenaReflection.Named(clone, "LloronaPatrol") != null)
            {
                ArenaLloronaAim2D aim =
                    clone.GetComponent<ArenaLloronaAim2D>();

                if (aim == null)
                    aim = clone.AddComponent<ArenaLloronaAim2D>();

                aim.windupSeconds = lloronaAimWindup;
                aim.cooldownSeconds = lloronaAimCooldown;
                aim.attackRange = lloronaAimRange;
                aim.Configure(this);
            }

            return clone;
        }

        public static void SetTransform(
            MonoBehaviour target,
            string field,
            Transform value)
        {
            for (Type type = target.GetType();
                 type != null && type != typeof(MonoBehaviour);
                 type = type.BaseType)
            {
                FieldInfo info = type.GetField(
                    field,
                    BindingFlags.Instance |
                    BindingFlags.Public |
                    BindingFlags.NonPublic |
                    BindingFlags.DeclaredOnly
                );

                if (info != null &&
                    info.FieldType == typeof(Transform))
                {
                    info.SetValue(target, value);
                    return;
                }
            }
        }

        private void Prune()
        {
            PruneList(enemies);
            PruneList(lloronas);
        }

        private void PruneList(List<GameObject> list)
        {
            for (int i = list.Count - 1; i >= 0; i--)
            {
                GameObject enemy = list[i];

                if (enemy == null || !enemy.activeInHierarchy)
                {
                    list.RemoveAt(i);
                    continue;
                }

                var reader = new ArenaHealthReader();

                reader.Bind(ArenaHealthReader.Find(enemy));

                if (reader.Read(out _, out _, out bool dead) && dead)
                {
                    ArenaWaveMember member =
                        enemy.GetComponent<ArenaWaveMember>();

                    if (member != null)
                        member.ReportDefeat();

                    // Stop counting a dead enemy immediately, but let its corpse finish.
                    var death = enemy.GetComponentInChildren<EnemyDeathAnimation>(true);
                    if (death != null) death.PlayDeath();
                    else Destroy(enemy);
                    list.RemoveAt(i);
                }
            }
        }

        private void CleanupEnemies()
        {
            foreach (GameObject enemy in enemies)
                RetireEnemy(enemy);

            foreach (GameObject enemy in lloronas)
                RetireEnemy(enemy);

            enemies.Clear();
            lloronas.Clear();
        }

        public void NotifyEnemyDefeated(int waveId)
        {
            if (Phase == ArenaPhase.Wave &&
                waveId == WaveNumber)
            {
                WaveKills++;
            }
        }

        private void RetireEnemy(GameObject enemy)
        {
            if (enemy == null)
                return;

            var reader = new ArenaHealthReader();
            reader.Bind(ArenaHealthReader.Find(enemy));
            if (reader.Read(out _, out _, out bool dead) && dead)
            {
                var death = enemy.GetComponentInChildren<EnemyDeathAnimation>(true);
                if (death != null) { death.PlayDeath(); return; }
            }

            ArenaWaveMember member =
                enemy.GetComponent<ArenaWaveMember>();

            if (member != null)
                member.Retire();

            Destroy(enemy);
        }

        private void SetGates(bool closed)
        {
            if (gates == null)
                return;

            foreach (Collider2D gate in gates)
            {
                if (gate != null)
                    gate.enabled = closed;
            }
        }

        [ContextMenu("Debug/Start Fight")]
        public void DebugStart()
        {
            if (Application.isPlaying)
                BeginFight();
        }

        [ContextMenu("Debug/Trigger Wave")]
        public void DebugWave()
        {
            if (!Application.isPlaying)
                return;

            if (Phase == ArenaPhase.Waiting)
                BeginFight();

            if (Phase == ArenaPhase.BossFight)
            {
                firstUsed = true;
                StartWave();
            }
        }

        [ContextMenu("Debug/Finish Wave")]
        public void DebugEndWave()
        {
            if (Application.isPlaying &&
                Phase == ArenaPhase.Wave)
            {
                EndWave();
            }
        }

        private void OnDisable()
        {
            CancelBossMotion(); EntryTransitionInProgress = false;
            CleanupEnemies();

            if (Phase == ArenaPhase.Wave && bossRoot != null)
            {
                Rigidbody2D body =
                    bossRoot.GetComponent<Rigidbody2D>();

                if (body != null)
                    body.simulated = previousBossSimulation;

                bossRoot.SetActive(true);
            }

            SetGates(false);

            if (arenaCamera != null)
                arenaCamera.Release();
        }

        private void OnDestroy()
        {
            bossReader.UnsubscribeDeath(CompleteFight);
            playerReader.UnsubscribeDeath(DefeatPlayer);
        }
    }
}