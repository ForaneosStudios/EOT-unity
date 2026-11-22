using System;
namespace Echoes.RunStatistics
{
    public enum RunActorKind { Auto, Ignore, Player, Esbirro, Llorona, Gluttony, OtherEnemy, OtherSpecialEnemy }
    public enum RunSoulKind { Special, Healing, DoubleJump }
    [Serializable]
    public sealed class AchievementProgress
    {
        public string id, comparison;
        public double current, target;
        public bool unlocked;
    }
    [Serializable]
    public sealed class DemoRunSnapshot
    {
        public int schemaVersion = 1;
        public string runId, startedAtUtc, finishedAtUtc, status, endReason, startScene;
        public string timePolicy = "gameplay_only_excluding_timescale_zero_pause_death_menu_loading";
        public double elapsedSeconds;
        public int enemiesDefeated, esbirrosDefeated, lloronasDefeated, gluttonyDefeatedCount, otherEnemiesDefeated, otherSpecialEnemiesDefeated;
        public int specialEnemiesDefeated;
        public int soulsAbsorbed, healingSoulsAbsorbed, doubleJumpSoulsAbsorbed, specialSoulsAbsorbed;
        public int compatibleSpecialSouls, incompatibleSpecialSouls, soulPointsEarned;
        public int playerDeaths, respawns, attempts;
        public bool firstFloorCompleted, secondFloorCompleted, gluttonyDefeated, demoCompleted;
        public AchievementProgress[] achievements;
    }
    // Pure C# model: no scene, file system or Unity dependencies.
    public sealed class DemoRunModel
    {
        DemoRunSnapshot data;
        public bool IsRunning => data != null && data.status == "in_progress";
        public bool HasRun => data != null;
        public void Begin(string id, string utc, string scene)
        {
            data = new DemoRunSnapshot {runId = id, startedAtUtc = utc, startScene = scene, status = "in_progress", attempts = 1};
        }
        public void SetElapsed(double seconds)
        {
            if (IsRunning && !double.IsNaN(seconds) && !double.IsInfinity(seconds)) data.elapsedSeconds = Math.Max(data.elapsedSeconds, Math.Max(0, seconds));
        }
        public bool RecordDeath(RunActorKind kind, string utc)
        {
            if (!IsRunning || kind == RunActorKind.Auto || kind == RunActorKind.Ignore) return false;
            if (kind == RunActorKind.Player) { data.playerDeaths++; data.attempts = data.playerDeaths + 1; return true; }
            data.enemiesDefeated++;
            switch (kind)
            {
                case RunActorKind.Esbirro: data.esbirrosDefeated++; break;
                case RunActorKind.Llorona: data.lloronasDefeated++; data.specialEnemiesDefeated++; break;
                case RunActorKind.OtherSpecialEnemy: data.otherSpecialEnemiesDefeated++; data.specialEnemiesDefeated++; break;
                case RunActorKind.Gluttony:
                    data.gluttonyDefeatedCount++; data.gluttonyDefeated = true;
                    data.firstFloorCompleted = data.secondFloorCompleted = data.demoCompleted = true;
                    data.status = "completed"; data.endReason = "gluttony_defeated"; data.finishedAtUtc = utc; break;
                default: data.otherEnemiesDefeated++; break;
            }
            return true;
        }
        public void RecordSoul(RunSoulKind kind, bool compatible, int points)
        {
            if (!IsRunning) return;
            data.soulsAbsorbed++;
            if (kind == RunSoulKind.Healing) data.healingSoulsAbsorbed++;
            else if (kind == RunSoulKind.DoubleJump) data.doubleJumpSoulsAbsorbed++;
            else
            {
                data.specialSoulsAbsorbed++;
                if (compatible) data.compatibleSpecialSouls++; else data.incompatibleSpecialSouls++;
            }
            data.soulPointsEarned = (int)Math.Min(int.MaxValue, (long)data.soulPointsEarned + Math.Max(0, points));
        }
        public void RecordRespawn() { if (IsRunning) data.respawns++; }
        public void Abandon(string utc, string reason)
        {
            if (!IsRunning) return;
            data.status = "abandoned"; data.endReason = reason; data.finishedAtUtc = utc;
        }
        public DemoRunSnapshot Snapshot()
        {
            if (data == null) return null;
            // Copy scalar fields/strings; build a fresh achievements array for each snapshot.
            var d = new DemoRunSnapshot {
                runId=data.runId, startedAtUtc=data.startedAtUtc, finishedAtUtc=data.finishedAtUtc, status=data.status, endReason=data.endReason,
                startScene=data.startScene, elapsedSeconds=data.elapsedSeconds, enemiesDefeated=data.enemiesDefeated,
                esbirrosDefeated=data.esbirrosDefeated, lloronasDefeated=data.lloronasDefeated, gluttonyDefeatedCount=data.gluttonyDefeatedCount,
                otherEnemiesDefeated=data.otherEnemiesDefeated, otherSpecialEnemiesDefeated=data.otherSpecialEnemiesDefeated,
                specialEnemiesDefeated=data.specialEnemiesDefeated, soulsAbsorbed=data.soulsAbsorbed,
                healingSoulsAbsorbed=data.healingSoulsAbsorbed, doubleJumpSoulsAbsorbed=data.doubleJumpSoulsAbsorbed,
                specialSoulsAbsorbed=data.specialSoulsAbsorbed, compatibleSpecialSouls=data.compatibleSpecialSouls,
                incompatibleSpecialSouls=data.incompatibleSpecialSouls, soulPointsEarned=data.soulPointsEarned,
                playerDeaths=data.playerDeaths, respawns=data.respawns, attempts=data.attempts,
                firstFloorCompleted=data.firstFloorCompleted, secondFloorCompleted=data.secondFloorCompleted,
                gluttonyDefeated=data.gluttonyDefeated, demoCompleted=data.demoCompleted};
            d.achievements = new[] {
                Progress("escape_underground_prison", d.firstFloorCompleted ? 1 : 0, 1, d.firstFloorCompleted),
                Progress("complete_crimson_hall", d.secondFloorCompleted ? 1 : 0, 1, d.secondFloorCompleted),
                Progress("defeat_100_enemies", d.enemiesDefeated, 100, d.enemiesDefeated >= 100),
                Progress("absorb_10_souls", d.soulsAbsorbed, 10, d.soulsAbsorbed >= 10),
                Progress("defeat_gluttony", d.gluttonyDefeated ? 1 : 0, 1, d.gluttonyDefeated),
                Progress("complete_demo_under_20_minutes", d.elapsedSeconds, 1200, d.demoCompleted && d.elapsedSeconds <= 1200, "at_most_on_completion")};
            return d;
        }
        static AchievementProgress Progress(string id, double current, double target, bool unlocked, string comparison = "at_least") =>
            new AchievementProgress {id=id, current=current, target=target, unlocked=unlocked, comparison=comparison};
    }
}
