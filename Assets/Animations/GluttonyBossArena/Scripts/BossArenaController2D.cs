using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Events;

namespace Echoes.GluttonyArena
{
    public sealed class BossArenaController2D : MonoBehaviour
    {
        public enum ArenaPhase { Waiting, BossFight, Wave, Victory, PlayerDefeated }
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

        [Header("Wave Thresholds - Percentage of Boss Life")]
        [Range(0.01f, 0.99f)] public float firstThreshold = 0.70f;
        [Range(0.01f, 0.99f)] public float secondThreshold = 0.35f;
        [Min(3)] public float waveSeconds = 30;
        [Min(1)] public float spawnInterval = 12;
        [Tooltip("Regular enemy cap only. The extra Llorona has a separate one-per-wave slot.")]
        [Min(2)] public int maximumLivingEnemies = 4;
        public GameObject[] enemyPrefabs;
        [Header("V4 Wave Dynamics")]
        public bool finishWaveOnKillGoal = true;
        [Min(1)] public int killsToReturnBoss = 4;
        public bool enableEnemyPlatformDescent = true;
        public bool enableLloronaAimedAttacks = true;
        [Min(0)] public float enemyDescentDelay = 1;
        [Min(0.25f)] public float lloronaAimWindup = 0.85f;
        [Min(1)] public float lloronaAimCooldown = 3.8f;
        [Min(1)] public float lloronaAimRange = 14;
        [Header("Extra Llorona - One Per Wave")]
        [Tooltip("One extra Llorona in addition to the regular enemy cap. Keeps its own original AI and animation.")]
        public GameObject lloronaPrefab;
        public Transform lloronaLeftSpawn, lloronaRightSpawn;
        [Header("Regular Enemy Spawn Points")]
        public Transform leftGroundSpawn, rightGroundSpawn;
        [HideInInspector] public Transform[] upperSpawns; // Preserved for old scene serialization; V4 never spawns here.
        public Transform patrolLeft, patrolRight;
        public Transform enemyContainer;
        [Tooltip("Useful for stationary/flying enemies. Enabled: assign Player and patrol markers to spawned EnemyPatrol/LloronaPatrol components.")]
        public bool bindEnemyReferences = true;

        [Header("Events - Connect Existing Boss AI / Cinematics Here")]
        public UnityEvent onFightStarted = new UnityEvent();
        public UnityEvent onBossHidden = new UnityEvent();
        public UnityEvent onBossReturned = new UnityEvent();
        public UnityEvent onVictory = new UnityEvent();
        public UnityEvent onPlayerDefeated = new UnityEvent();

        public ArenaPhase Phase { get; private set; } = ArenaPhase.Waiting;
        public float WaveRemaining { get; private set; }
        public int WaveNumber { get; private set; }
        public int WaveKills { get; private set; }
        public int LivingEnemies { get { Prune(); return enemies.Count + lloronas.Count; } }
        public float HealthFraction => lastMax > 0 ? Mathf.Clamp01(lastHealth / lastMax) : 1;
        public bool HealthConnected => bossReader.Bound;
        public float HealthValue => lastHealth;
        public float HealthMaximum => lastMax;
        readonly List<GameObject> enemies = new List<GameObject>();
        readonly List<GameObject> lloronas = new List<GameObject>();
        readonly ArenaHealthReader bossReader = new ArenaHealthReader();
        readonly ArenaHealthReader playerReader = new ArenaHealthReader();
        bool firstUsed, secondUsed, boundBossWasActive, previousBossSimulation;
        bool playerHealthWasBound;
        float nextSpawn, lastHealth = 1, lastMax = 1;

        void Start()
        {
            if (bossHealth == null) bossHealth = ArenaHealthReader.Find(bossRoot);
            bossReader.Bind(bossHealth);
            playerReader.Bind(player != null ? ArenaHealthReader.Find(player.gameObject) : null);
            playerHealthWasBound = playerReader.Bound;
            bossReader.SubscribeDeath(CompleteFight);
            playerReader.SubscribeDeath(DefeatPlayer);
            SetGates(false);
        }
        void Update()
        {
            if (Phase == ArenaPhase.PlayerDefeated)
            {
                if (playerReader.Read(out _, out _, out bool stillDead) && !stillDead) ResetFight();
                return;
            }
            if (Phase == ArenaPhase.Waiting || Phase == ArenaPhase.Victory) return;
            if (player == null || (playerHealthWasBound &&
                (!playerReader.Read(out _, out _, out bool playerDead) || playerDead)))
            { DefeatPlayer(); return; }
            bool readable = bossReader.Read(out float hp, out float max, out bool dead);
            if (readable) { lastHealth = hp; lastMax = max; }
            // DestroyOnDeath may remove the root before the next Update; a bound source disappearing counts as defeat.
            if ((readable && dead) || (bossReader.Source == null && boundBossWasActive)) { CompleteFight(); return; }
            if (Phase == ArenaPhase.Wave)
            {
                Prune();
                if (finishWaveOnKillGoal && WaveKills >= killsToReturnBoss) { EndWave(); return; }
                WaveRemaining = Mathf.Max(0, WaveRemaining - Time.deltaTime);
                if (WaveRemaining <= 0) { EndWave(); return; }
                if (Time.time >= nextSpawn) { SpawnGroundPair(); nextSpawn = Time.time + spawnInterval; }
                return;
            }
            if (!readable) return;
            float ratio = hp / max;
            if (!firstUsed && ratio <= firstThreshold) { firstUsed = true; StartWave(); }
            else if (firstUsed && !secondUsed && ratio <= secondThreshold) { secondUsed = true; StartWave(); }
        }
        public void BeginFight()
        {
            if (Phase != ArenaPhase.Waiting) return;
            if (player == null || bossRoot == null)
            { Debug.LogError("Boss Arena: assign Player and Boss Root before starting.", this); return; }
            if (bossHealth == null) bossHealth = ArenaHealthReader.Find(bossRoot);
            if (!bossReader.Bind(bossHealth))
            { Debug.LogError("Boss Arena: Boss Health needs public CurrentHealth and MaxHealth properties.", this); return; }
            playerReader.Bind(ArenaHealthReader.Find(player.gameObject));
            playerHealthWasBound = playerReader.Bound;
            boundBossWasActive = true;
            Phase = ArenaPhase.BossFight;
            SetGates(true);
            if (arenaCamera != null) arenaCamera.Activate();
            onFightStarted.Invoke();
        }
        void StartWave()
        {
            if (bossRoot == null) return;
            Phase = ArenaPhase.Wave; WaveNumber++; WaveRemaining = waveSeconds; WaveKills = 0;
            Rigidbody2D body = bossRoot.GetComponent<Rigidbody2D>();
            if (body != null) { previousBossSimulation = body.simulated; body.linearVelocity = Vector2.zero; body.simulated = false; }
            bossRoot.SetActive(false);
            if (lever != null) lever.Cancel();
            if (platformSet != null) platformSet.Deactivate();
            onBossHidden.Invoke();
            SpawnGroundPair();
            SpawnLlorona();
            nextSpawn = Time.time + spawnInterval;
        }
        void EndWave()
        {
            CleanupEnemies();
            if (lever != null) lever.Cancel();
            if (platformSet != null) platformSet.Deactivate(true);
            if (bossRoot != null)
            {
                if (bossReturnPoint != null) bossRoot.transform.position = bossReturnPoint.position;
                Rigidbody2D body = bossRoot.GetComponent<Rigidbody2D>();
                if (body != null) { body.position = bossRoot.transform.position; body.linearVelocity = Vector2.zero; body.simulated = previousBossSimulation; }
                bossRoot.SetActive(true);
            }
            Phase = ArenaPhase.BossFight;
            onBossReturned.Invoke();
        }
        public void CompleteFight()
        {
            if (Phase == ArenaPhase.Victory) return;
            Phase = ArenaPhase.Victory;
            lastHealth = 0;
            CleanupEnemies(); if (lever != null) lever.Cancel();
            if (platformSet != null) platformSet.Deactivate(true);
            SetGates(false); onVictory.Invoke();
        }
        void DefeatPlayer()
        {
            if (Phase == ArenaPhase.Waiting || Phase == ArenaPhase.Victory || Phase == ArenaPhase.PlayerDefeated) return;
            Phase = ArenaPhase.PlayerDefeated;
            CleanupEnemies();
            ArenaHealingSoulSpawner2D rewards = GetComponent<ArenaHealingSoulSpawner2D>();
            if (rewards != null) rewards.ResetDrops();
            if (lever != null) lever.Cancel();
            if (platformSet != null) platformSet.Deactivate(true);
            if (bossRoot != null && !bossRoot.activeSelf)
            {
                Rigidbody2D body = bossRoot.GetComponent<Rigidbody2D>();
                if (body != null) body.simulated = previousBossSimulation;
                bossRoot.SetActive(true);
            }
            SetGates(false);
            if (arenaCamera != null) arenaCamera.Release();
            onPlayerDefeated.Invoke();
        }
        public void ResetFight()
        {
            if (!Application.isPlaying) return;
            CleanupEnemies();
            ArenaHealingSoulSpawner2D rewards = GetComponent<ArenaHealingSoulSpawner2D>();
            if (rewards != null) rewards.ResetDrops();
            if (lever != null) lever.Cancel();
            if (platformSet != null) platformSet.Deactivate(true);
            firstUsed = false; secondUsed = false; WaveNumber = 0; WaveRemaining = 0; WaveKills = 0;
            if (bossRoot != null)
            {
                if (bossReturnPoint != null) bossRoot.transform.position = bossReturnPoint.position;
                bossRoot.SetActive(true);
                if (bossHealth != null) bossHealth.GetType().GetMethod("ResetHealth", Type.EmptyTypes)?.Invoke(bossHealth, null);
            }
            lastHealth = lastMax; SetGates(false);
            if (arenaCamera != null) arenaCamera.Release();
            Phase = ArenaPhase.Waiting;
        }
        void SpawnGroundPair()
        {
            Prune();
            if (maximumLivingEnemies - enemies.Count < 2) return;
            SpawnAt(leftGroundSpawn); SpawnAt(rightGroundSpawn);
        }
        void SpawnAt(Transform point)
        {
            Prune();
            if (point == null || enemyPrefabs == null || enemyPrefabs.Length == 0 || enemies.Count >= maximumLivingEnemies) return;
            var options = new List<GameObject>();
            foreach (GameObject p in enemyPrefabs) if (p != null) options.Add(p);
            if (options.Count == 0) return;
            GameObject clone = CreateEnemy(options[UnityEngine.Random.Range(0, options.Count)], point);
            enemies.Add(clone);
        }
        void SpawnLlorona()
        {
            if (lloronaPrefab == null) return;
            Transform point = WaveNumber % 2 == 1 ? lloronaRightSpawn : lloronaLeftSpawn;
            if (point == null) point = WaveNumber % 2 == 1 ? rightGroundSpawn : leftGroundSpawn;
            if (point != null) lloronas.Add(CreateEnemy(lloronaPrefab, point));
        }
        GameObject CreateEnemy(GameObject prefab, Transform point)
        {
            GameObject clone = Instantiate(prefab, point.position, Quaternion.identity, enemyContainer);
            clone.name += "_ArenaWave";
            if (bindEnemyReferences)
                foreach (MonoBehaviour b in clone.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (b == null) continue;
                    SetTransform(b, "player", player != null ? player.transform : null);
                    // Ground spawns use arena patrol markers; source prefabs remain unchanged.
                    Transform left = point.childCount > 0 ? point.GetChild(0) : patrolLeft;
                    Transform right = point.childCount > 1 ? point.GetChild(1) : patrolRight;
                    SetTransform(b, "patrolLeft", left); SetTransform(b, "patrolRight", right);
                }
            clone.SetActive(true);
            var member = clone.GetComponent<ArenaWaveMember>(); if (member == null) member = clone.AddComponent<ArenaWaveMember>();
            member.Configure(this, WaveNumber);
            if (enableEnemyPlatformDescent)
            {
                var descent = clone.GetComponent<ArenaEnemyPlatformDrop2D>(); if (descent == null) descent = clone.AddComponent<ArenaEnemyPlatformDrop2D>();
                descent.descentDelay = enemyDescentDelay; descent.Configure(this);
            }
            if (enableLloronaAimedAttacks && ArenaReflection.Named(clone, "LloronaPatrol") != null)
            {
                var aim = clone.GetComponent<ArenaLloronaAim2D>(); if (aim == null) aim = clone.AddComponent<ArenaLloronaAim2D>();
                aim.windupSeconds = lloronaAimWindup; aim.cooldownSeconds = lloronaAimCooldown; aim.attackRange = lloronaAimRange; aim.Configure(this);
            }
            return clone;
        }
        public static void SetTransform(MonoBehaviour target, string field, Transform value)
        {
            for (Type t = target.GetType(); t != null && t != typeof(MonoBehaviour); t = t.BaseType)
            {
                FieldInfo f = t.GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (f != null && f.FieldType == typeof(Transform)) { f.SetValue(target, value); return; }
            }
        }
        void Prune() { PruneList(enemies); PruneList(lloronas); }
        void PruneList(List<GameObject> list)
        {
            for (int i = list.Count - 1; i >= 0; i--)
            {
                GameObject e = list[i];
                if (e == null || !e.activeInHierarchy) { list.RemoveAt(i); continue; }
                var reader = new ArenaHealthReader(); reader.Bind(ArenaHealthReader.Find(e));
                if (reader.Read(out _, out _, out bool dead) && dead)
                {
                    ArenaWaveMember member = e.GetComponent<ArenaWaveMember>(); if (member != null) member.ReportDefeat();
                    Destroy(e); list.RemoveAt(i);
                }
            }
        }
        void CleanupEnemies()
        {
            foreach (GameObject e in enemies) RetireEnemy(e);
            foreach (GameObject e in lloronas) RetireEnemy(e);
            enemies.Clear(); lloronas.Clear();
        }
        public void NotifyEnemyDefeated(int waveId)
        {
            if (Phase == ArenaPhase.Wave && waveId == WaveNumber) WaveKills++;
        }
        void RetireEnemy(GameObject enemy)
        {
            if (enemy == null) return;
            ArenaWaveMember member = enemy.GetComponent<ArenaWaveMember>(); if (member != null) member.Retire();
            Destroy(enemy);
        }
        void SetGates(bool closed) { if (gates != null) foreach (Collider2D gate in gates) if (gate != null) gate.enabled = closed; }
        [ContextMenu("Debug/Start Fight")]
        public void DebugStart() { if (Application.isPlaying) BeginFight(); }
        [ContextMenu("Debug/Trigger Wave")]
        public void DebugWave()
        {
            if (!Application.isPlaying) return;
            if (Phase == ArenaPhase.Waiting) BeginFight();
            if (Phase == ArenaPhase.BossFight) { firstUsed = true; StartWave(); }
        }
        [ContextMenu("Debug/Finish Wave")]
        public void DebugEndWave() { if (Application.isPlaying && Phase == ArenaPhase.Wave) EndWave(); }
        void OnDisable()
        {
            CleanupEnemies();
            if (Phase == ArenaPhase.Wave && bossRoot != null)
            {
                Rigidbody2D body = bossRoot.GetComponent<Rigidbody2D>();
                if (body != null) body.simulated = previousBossSimulation;
                bossRoot.SetActive(true);
            }
            SetGates(false);
            if (arenaCamera != null) arenaCamera.Release();
        }
        void OnDestroy()
        {
            bossReader.UnsubscribeDeath(CompleteFight); playerReader.UnsubscribeDeath(DefeatPlayer);
        }
    }
}
