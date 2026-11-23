using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;
namespace Echoes.RunStatistics
{
    // Sends finished runs (completed, or quit from the death menu) to EOT-backend with the existing endpoints:
    //   GET  /user-achievements/me      current progress per achievement (+ the backend userId)
    //   PUT  /user-achievements/progress current + this run, clamped to the goal (the backend rejects more)
    //   POST /time-records               completion time; the backend keeps only the best one
    // A run is planned once (one GET -> the exact requests) and saved as a pending file; every retry resends
    // the same bodies with the same Idempotency-Key, so a run is never added twice. Runs go oldest first and
    // a failure stops the queue, so an older run can't overwrite a newer run's sum.
    public sealed class RunStatisticsUploader : MonoBehaviour
    {
        static RunStatisticsUploader instance;
        static bool offlineMode;
        UnityWebRequest activeRequest;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetUploadSession() { instance = null; offlineMode = false; }

        public static void SetOfflineMode(bool offline)
        {
            offlineMode = offline;
            if (instance == null) return;
            if (offline)
            {
                if (instance.activeRequest != null)
                {
                    UnityWebRequest request = instance.activeRequest;
                    instance.activeRequest = null;
                    try { request.Abort(); }
                    catch (ObjectDisposedException) { }
                    catch (NullReferenceException) { } // Unity native request already released.
                }
                instance.StopAllCoroutines();
                instance.flushing = instance.flushAgain = instance.uploadOk = false;
            }
            else FlushPending();
        }
        DemoRunSettings settings;
        bool flushing, flushAgain, uploadOk;

        [Serializable] sealed class Step { public string id, method, path, body, achId; public int progress; }
        [Serializable] sealed class Pending
        {
            public DemoRunSnapshot run;
            public string owner; // JWT sub of the player who finished the run
            public string userId;
            public bool planned;
            public List<Step> steps = new List<Step>();
            public List<string> done = new List<string>();
        }
        [Serializable] sealed class RemoteAchievement { public string userId, achId, achName; public int targetValue, progress; public bool isUnlocked; }
        [Serializable] sealed class RemoteList { public RemoteAchievement[] items; }
        [Serializable] sealed class ProgressBody { public string userId, achId; public int progress; }
        [Serializable] sealed class TimeBody { public long timeMs; }

        static readonly Regex NullNumbers = new Regex("\"(targetValue|progress)\"\\s*:\\s*null");
        static readonly Regex JwtSub = new Regex("\"sub\"\\s*:\\s*\"([^\"]+)\"");
        static string PendingDir => Path.Combine(Application.persistentDataPath, "RunStatistics", "pending");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (instance != null) return;
            var go = new GameObject("RunStatisticsUploader_Runtime");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<RunStatisticsUploader>();
        }

        // Call after login so runs queued while offline / logged out are sent.
        public static void FlushPending() { if (instance != null) instance.StartCoroutine(instance.Flush()); }

        // Progress to PUT, or -1 when this run adds nothing. Goal = targetValue (no counter = 100), never above 100.
        public static int NextProgress(int current, int targetValue, bool cumulative, double runValue, bool runUnlocked)
        {
            int goal = targetValue > 0 ? Math.Min(targetValue, 100) : 100;
            int gain = cumulative ? (int)Math.Min(Math.Max(0, runValue), int.MaxValue) : runUnlocked ? goal : 0;
            if (gain <= 0 || current >= goal) return -1;
            return (int)Math.Min((long)Math.Max(0, current) + gain, goal);
        }

        // Header value accepted by the backend: [A-Za-z0-9._:-]{8,128}.
        public static string IdempotencyKey(string runId, string stepId)
        {
            string key = Regex.Replace("run." + runId + "." + stepId, "[^A-Za-z0-9._:-]", "-");
            return key.Length > 128 ? key.Substring(0, 128) : key;
        }

        // Supabase user id (JWT "sub"), decoded locally; null if the token isn't a JWT. Never logged or stored whole.
        public static string TokenSub(string jwt)
        {
            try
            {
                string[] parts = (jwt ?? "").Split('.');
                if (parts.Length < 2) return null;
                string s = parts[1].Replace('-', '+').Replace('_', '/');
                s = s.PadRight(s.Length + (4 - s.Length % 4) % 4, '=');
                var m = JwtSub.Match(Encoding.UTF8.GetString(Convert.FromBase64String(s)));
                return m.Success ? m.Groups[1].Value : null;
            }
            catch { return null; }
        }

        void Awake()
        {
            settings = Resources.Load<DemoRunSettings>(DemoRunTracker.ConfigPath);
            if (settings == null) settings = ScriptableObject.CreateInstance<DemoRunSettings>();
        }
        void OnEnable() { DemoRunTracker.RunEnded += OnRunEnded; }
        void OnDisable() { DemoRunTracker.RunEnded -= OnRunEnded; }
        void OnDestroy() { if (instance == this) instance = null; }
        void Start() { StartCoroutine(Flush()); }

        void OnRunEnded(DemoRunSnapshot run)
        {
            if (offlineMode || run == null || string.IsNullOrEmpty(run.runId) || string.IsNullOrEmpty(PlayerSession.AccessToken)) return; // guest: nothing is recorded
            if (run.status != "completed" && run.endReason != "player_death") return;
            try
            {
                Directory.CreateDirectory(PendingDir);
                // Ticks prefix keeps the queue in the order the runs ended.
                string file = Path.Combine(PendingDir, DateTime.UtcNow.Ticks.ToString("D19") + "_" + run.runId + ".json");
                File.WriteAllText(file, JsonUtility.ToJson(new Pending {run = run, owner = TokenSub(PlayerSession.AccessToken)}));
            }
            catch (Exception e) { Debug.LogWarning("Run upload could not be queued: " + e.Message); return; }
            StartCoroutine(Flush());
        }

        IEnumerator Flush()
        {
            if (offlineMode) yield break;
            if (flushing) { flushAgain = true; yield break; }
            flushing = true;
            try
            {
                do
                {
                    flushAgain = false;
                    string[] files = Directory.Exists(PendingDir) ? Directory.GetFiles(PendingDir, "*.json") : new string[0];
                    Array.Sort(files, StringComparer.Ordinal);
                    foreach (string file in files)
                    {
                        yield return Upload(file);
                        if (!uploadOk) break; // offline, no session or server down: retry on the next run / login / launch
                    }
                } while (flushAgain);
            }
            finally { flushing = false; }
        }

        IEnumerator Upload(string file)
        {
            uploadOk = false;
            string token = PlayerSession.AccessToken, api = (settings.apiBaseUrl ?? "").Trim().TrimEnd('/');
            if (offlineMode || string.IsNullOrEmpty(token) || string.IsNullOrEmpty(api)) yield break;
            if (!Uri.TryCreate(api, UriKind.Absolute, out _)) { Debug.LogWarning("Run upload: apiBaseUrl is not a valid URL."); yield break; }

            Pending p;
            try { p = JsonUtility.FromJson<Pending>(File.ReadAllText(file)); }
            catch (Exception e) { Debug.LogWarning("Run upload: unreadable pending file " + Path.GetFileName(file) + ": " + e.Message); uploadOk = true; yield break; }
            if (p == null || p.run == null) { Delete(file); uploadOk = true; yield break; }
            if (p.steps == null) p.steps = new List<Step>();
            if (p.done == null) p.done = new List<string>();
            if (!string.IsNullOrEmpty(p.owner) && p.owner != TokenSub(token)) { uploadOk = true; yield break; } // another account's run: keep it for them

            // Current progress for planning and for the stale-plan check below; userId is a second account guard.
            RemoteAchievement[] remote;
            using (var req = Request("GET", api + "/user-achievements/me", null, token, null))
            {
                yield return SendTracked(req);
                if (req.result != UnityWebRequest.Result.Success) { Log(req); yield break; }
                try { remote = JsonUtility.FromJson<RemoteList>("{\"items\":" + NullNumbers.Replace(req.downloadHandler.text, "\"$1\":0") + "}").items ?? new RemoteAchievement[0]; }
                catch (Exception e) { Debug.LogWarning("Run upload: unexpected achievements response: " + e.Message); yield break; }
            }
            string userId = remote.Length > 0 ? remote[0].userId : null;
            if (!string.IsNullOrEmpty(p.userId) && userId != null && p.userId != userId) { uploadOk = true; yield break; } // another account's run: keep it for them

            if (!p.planned)
            {
                p.userId = userId;
                p.steps = Plan(p.run, remote);
                p.planned = true;
                if (!Save(file, p)) yield break; // never send a plan that isn't stored: a retry would compute a second one
            }

            foreach (var step in p.steps)
            {
                if (step == null || p.done.Contains(step.id)) continue;
                if (step.method == "PUT" && !string.IsNullOrEmpty(step.achId))
                {
                    // The plan holds an absolute value: never let a late retry lower progress made since.
                    // ponytail: if another device advanced it meanwhile, this run's gain is dropped; a backend increment endpoint would keep it.
                    var now = Array.Find(remote, a => string.Equals(a.achId, step.achId, StringComparison.OrdinalIgnoreCase));
                    if (now != null && (now.isUnlocked || now.progress >= step.progress)) { p.done.Add(step.id); Save(file, p); continue; }
                }
                using (var req = Request(step.method, api + step.path, step.body, token, IdempotencyKey(p.run.runId, step.id)))
                {
                    yield return SendTracked(req);
                    if (!Settled(req)) yield break;
                }
                p.done.Add(step.id); Save(file, p);
            }

            Delete(file);
            uploadOk = true;
        }

        List<Step> Plan(DemoRunSnapshot run, RemoteAchievement[] remote)
        {
            var steps = new List<Step>();
            foreach (var link in settings.achievementLinks ?? new AchievementLink[0])
            {
                if (link == null || string.IsNullOrEmpty(link.runAchievementId)) continue;
                var local = Array.Find(run.achievements ?? new AchievementProgress[0], a => a.id == link.runAchievementId);
                var target = Find(remote, link);
                if (target == null)
                {
                    if (local != null && (local.unlocked || link.cumulative && local.current > 0))
                        Debug.LogWarning("Run upload: no backend achievement linked to " + link.runAchievementId + "; skipped.");
                    continue;
                }
                int next = local == null || target.isUnlocked ? -1
                    : NextProgress(target.progress, target.targetValue, link.cumulative, local.current, local.unlocked);
                if (next < 0) continue;
                steps.Add(new Step {id = link.runAchievementId, method = "PUT", path = "/user-achievements/progress", achId = target.achId, progress = next,
                    body = JsonUtility.ToJson(new ProgressBody {userId = target.userId, achId = target.achId, progress = next})});
            }
            long timeMs = (long)Math.Round(run.elapsedSeconds * 1000);
            if (run.demoCompleted && timeMs > 0)
                steps.Add(new Step {id = "best_time", method = "POST", path = "/time-records", body = JsonUtility.ToJson(new TimeBody {timeMs = timeMs})});
            return steps;
        }

        static RemoteAchievement Find(RemoteAchievement[] remote, AchievementLink link)
        {
            if (!string.IsNullOrWhiteSpace(link.achId))
                return Array.Find(remote, a => string.Equals(a.achId, link.achId.Trim(), StringComparison.OrdinalIgnoreCase));
            if (string.IsNullOrWhiteSpace(link.achName)) return null;
            return Array.Find(remote, a => string.Equals((a.achName ?? "").Trim(), link.achName.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        // Clear the handle before the caller disposes the native request.
        IEnumerator SendTracked(UnityWebRequest request)
        {
            activeRequest = request;
            try { yield return request.SendWebRequest(); }
            finally
            {
                if (ReferenceEquals(activeRequest, request)) activeRequest = null;
            }
        }

        static UnityWebRequest Request(string method, string url, string json, string token, string idempotencyKey)
        {
            // ponytail: 60 s timeout covers a Render free-tier cold start.
            var req = new UnityWebRequest(url, method) {downloadHandler = new DownloadHandlerBuffer(), timeout = 60};
            if (json != null)
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                req.SetRequestHeader("Content-Type", "application/json");
            }
            req.SetRequestHeader("Authorization", "Bearer " + token);
            if (idempotencyKey != null) req.SetRequestHeader("Idempotency-Key", idempotencyKey);
                return req;
        }

        // true = step finished (sent, or rejected for good so retrying can't help); false = retry later.
        public static bool IsFinal(UnityWebRequest.Result result, long code) =>
            result == UnityWebRequest.Result.Success
            || code >= 400 && code < 500 && code != 401 && code != 403 && code != 408 && code != 409 && code != 429;

        static bool Settled(UnityWebRequest req)
        {
            if (req.result == UnityWebRequest.Result.Success) return true;
            Log(req);
            return IsFinal(req.result, req.responseCode);
        }

        static void Log(UnityWebRequest req) =>
            Debug.LogWarning("Run upload: " + req.method + " " + new Uri(req.url).AbsolutePath + " -> " + req.responseCode + " " + req.error);

        static bool Save(string file, Pending p)
        {
            try { File.WriteAllText(file, JsonUtility.ToJson(p)); return true; }
            catch (Exception e) { Debug.LogWarning("Run upload: could not update pending file: " + e.Message); return false; }
        }

        static void Delete(string file)
        {
            try { File.Delete(file); }
            catch (Exception e) { Debug.LogWarning("Run upload: could not remove pending file: " + e.Message); }
        }
    }
}
