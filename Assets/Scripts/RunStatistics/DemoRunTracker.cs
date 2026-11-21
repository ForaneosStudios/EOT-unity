using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace Echoes.RunStatistics
{
    [DefaultExecutionOrder(-10000), DisallowMultipleComponent]
    public sealed class DemoRunTracker : MonoBehaviour
    {
        internal const string ConfigPath = "DemoRunStatisticsConfig";
        static DemoRunTracker instance;
        public static event Action<DemoRunSnapshot> RunCompleted;
        // Fires when a run stops for any reason (completed or abandoned); check status/endReason.
        public static event Action<DemoRunSnapshot> RunEnded;
        public string LastExportPath { get; private set; }
        public bool IsRunning => model.IsRunning;
        readonly DemoRunModel model = new DemoRunModel();
        // Gameplay time only: frames with Time.timeScale == 0 (pause, death menu, loading, upgrades) are not counted.
        double gameSeconds;
        DemoRunSettings settings;
        bool enteredGameplay, ownsSettings;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { instance = null; RunCompleted = null; RunEnded = null; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Bootstrap() { Ensure(); }
        static DemoRunTracker Ensure()
        {
            if (instance != null) return instance;
            instance = UnityEngine.Object.FindFirstObjectByType<DemoRunTracker>();
            if (instance == null) instance = new GameObject("DemoRunStatistics_Runtime").AddComponent<DemoRunTracker>();
            return instance;
        }
        void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this; DontDestroyOnLoad(gameObject);
            settings = Resources.Load<DemoRunSettings>(ConfigPath);
            if (settings == null) { settings = ScriptableObject.CreateInstance<DemoRunSettings>(); ownsSettings = true; }
            SceneManager.sceneLoaded += OnSceneLoaded;
        }
        static string Utc() => DateTime.UtcNow.ToString("o");
        public static void BeginNewRun()
        {
            try
            {
                var tracker = Ensure();
                if (tracker.model.IsRunning) tracker.EndAbandoned("new_game_selected");
                tracker.model.Begin(Guid.NewGuid().ToString("N"), Utc(), SceneManager.GetActiveScene().name);
                tracker.enteredGameplay = tracker.InGameplay(SceneManager.GetActiveScene().name);
                tracker.LastExportPath = null; tracker.gameSeconds = 0;
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning("Run statistics could not start: " + e.Message); }
        }
        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (InGameplay(scene.name))
            {
                if (!model.IsRunning) BeginNewRun();
                enteredGameplay = true;
            }
            else if (enteredGameplay && Contains(settings.menuScenes, scene.name) && model.IsRunning) EndAbandoned("returned_to_menu");
        }
        bool InGameplay(string scene) => Contains(settings.gameplayScenes, scene);
        static bool Contains(string[] values, string value) => values != null && Array.Exists(values, s => s == value);
        void Update()
        {
            // ponytail: frame capped at maximumDeltaTime so an alt-tab or hitch doesn't add its wall-clock gap.
            if (model.IsRunning && Time.timeScale > 0f) gameSeconds += Math.Min(Time.unscaledDeltaTime, Time.maximumDeltaTime);
            SyncClock();
        }
        void SyncClock() { if (model.IsRunning) model.SetElapsed(gameSeconds); }
        static DemoRunTracker ActiveFor(Component source)
        {
            var tracker = Ensure();
            if (!tracker.model.HasRun && source != null && tracker.InGameplay(source.gameObject.scene.name))
            { BeginNewRun(); tracker.enteredGameplay = true; }
            return tracker.model.IsRunning ? tracker : null;
        }
        public static void NotifyHealthDeath(Health health)
        {
            try
            {
                if (health == null) return;
                var tracker = ActiveFor(health); if (tracker == null) return;
                RunActorKind kind = Classify(health); tracker.SyncClock();
                bool wasRunning = tracker.model.IsRunning;
                if (!tracker.model.RecordDeath(kind, Utc())) return;
                if (wasRunning && !tracker.model.IsRunning)
                {
                    if (tracker.settings.exportOnCompletion) tracker.Export();
                    tracker.Raise(RunCompleted); tracker.Raise(RunEnded);
                }
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning("Run statistics could not record this death: " + e.Message); }
        }
        public static RunActorKind Classify(Health health)
        {
            if (health == null) return RunActorKind.Ignore;
            var identity = health.GetComponent<RunStatisticsIdentity>();
            if (identity != null && identity.actorKind != RunActorKind.Auto) return identity.actorKind;
            if (health.GetComponent<PlayerMovement>() != null || health.GetComponent<PlayerRespawn>() != null || health.CompareTag("Player")) return RunActorKind.Player;
            bool esbirro = false, llorona = false;
            foreach (var b in health.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (b == null) continue;
                string type = b.GetType().Name;
                if (type == "GluttonyBoss2D") return RunActorKind.Gluttony;
                if (type == "LloronaPatrol") llorona = true;
                if (type == "EnemyPatrol") esbirro = true;
            }
            if (llorona) return RunActorKind.Llorona;
            if (esbirro) return RunActorKind.Esbirro;
            int enemyLayer = LayerMask.NameToLayer("Enemy");
            return enemyLayer >= 0 && health.gameObject.layer == enemyLayer ? RunActorKind.OtherEnemy : RunActorKind.Ignore;
        }
        public static void NotifySoulAbsorbed(SpecialSoul soul, bool compatible, int awardedPoints)
        {
            try
            {
                if (soul == null) return;
                var tracker = ActiveFor(soul); if (tracker == null) return;
                tracker.SyncClock();
                tracker.model.RecordSoul(soul.IsHealingSoul ? RunSoulKind.Healing : soul.UnlocksDoubleJump ? RunSoulKind.DoubleJump : RunSoulKind.Special, compatible, awardedPoints);
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning("Run statistics could not record this soul: " + e.Message); }
        }
        public static void NotifyRespawn(Component player)
        {
            try { var tracker = ActiveFor(player); if (tracker != null) { tracker.SyncClock(); tracker.model.RecordRespawn(); } }
            catch (Exception e) { UnityEngine.Debug.LogWarning("Run statistics could not record respawn: " + e.Message); }
        }
        public static void AbandonCurrentRun(string reason = "cancelled")
        {
            if (instance != null && instance.model.IsRunning) instance.EndAbandoned(reason);
        }
        public static DemoRunSnapshot CurrentSnapshot() { var t = Ensure(); t.SyncClock(); return t.model.Snapshot(); }
        public static string CurrentJson(bool pretty = true) { var d = CurrentSnapshot(); return d != null ? JsonUtility.ToJson(d, pretty) : "{}"; }
        public static string ExportCurrent() => Ensure().Export();
        string Export()
        {
            var data = model.Snapshot(); if (data == null) return null;
            try
            {
                string directory = Path.Combine(Application.persistentDataPath, "RunStatistics"); Directory.CreateDirectory(directory);
                string path = Path.Combine(directory, data.runId + ".json");
                string temp = path + ".tmp"; File.WriteAllText(temp, JsonUtility.ToJson(data, true));
                if (File.Exists(path)) File.Delete(path); File.Move(temp, path);
                File.WriteAllText(Path.Combine(directory, "last_run.json"), JsonUtility.ToJson(data, true));
                LastExportPath = path; return path;
            }
            catch (Exception e) { UnityEngine.Debug.LogWarning("Run statistics export failed: " + e.Message); return null; }
        }
        void EndAbandoned(string reason)
        { SyncClock(); model.Abandon(Utc(), reason); if (settings.exportOnAbandon) Export(); Raise(RunEnded); }
        void Raise(Action<DemoRunSnapshot> handlers)
        {
            if (handlers == null) return;
            foreach (Action<DemoRunSnapshot> handler in handlers.GetInvocationList())
            { try { handler(model.Snapshot()); } catch (Exception e) { UnityEngine.Debug.LogException(e); } }
        }
        void OnApplicationQuit() { if (model.IsRunning) EndAbandoned("application_quit"); }
        void OnDestroy()
        {
            if (instance != this) return;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (ownsSettings && settings != null) Destroy(settings);
            instance = null;
        }
    }
}
