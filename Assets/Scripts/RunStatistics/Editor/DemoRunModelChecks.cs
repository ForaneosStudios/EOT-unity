#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;
namespace Echoes.RunStatistics.Editor
{
    public static class DemoRunModelChecks
    {
        [MenuItem("Tools/Echoes/Run Statistics/Run Model Checks")]
        public static void Run()
        {
            RunChecks(); Debug.Log("Run statistics: model checks passed (no gameplay data was modified).");
            EditorUtility.DisplayDialog("Run statistics", "Model checks passed. Still test the hooks, final video and UI in Play Mode.", "OK");
        }
        public static void RunChecks()
        {
            var m = new DemoRunModel(); m.Begin("test", "start", "Chapter01");
            for (int i=0;i<98;i++) m.RecordDeath(RunActorKind.Esbirro,"x");
            m.RecordDeath(RunActorKind.Llorona,"x");
            m.RecordDeath(RunActorKind.Player,"x"); m.RecordRespawn();
            Require(m.Snapshot().enemiesDefeated==99 && m.Snapshot().playerDeaths==1 && m.Snapshot().attempts==2 && m.Snapshot().respawns==1,"deaths / respawn preserve run totals");
            for(int i=0;i<8;i++)m.RecordSoul(RunSoulKind.Special,i%2==0,2);
            m.RecordSoul(RunSoulKind.Healing,true,0);m.RecordSoul(RunSoulKind.DoubleJump,true,0);
            m.SetElapsed(1200);m.RecordDeath(RunActorKind.Gluttony,"finish");
            var d=m.Snapshot();
            Require(d.enemiesDefeated==100 && d.gluttonyDefeatedCount==1 && d.specialEnemiesDefeated==1,"100 enemies includes boss; specials have separate count");
            Require(d.soulsAbsorbed==10 && d.soulPointsEarned==16 && d.compatibleSpecialSouls==4 && d.incompatibleSpecialSouls==4,"souls are not points and include completed incompatible absorptions");
            Require(d.firstFloorCompleted&&d.secondFloorCompleted&&d.demoCompleted,"both floors inferred only at boss defeat");
            foreach(var a in d.achievements)Require(a.unlocked,"six achievement conditions at exact 20 minute boundary");
            m.SetElapsed(1300);m.RecordDeath(RunActorKind.Esbirro,"x");m.RecordSoul(RunSoulKind.Healing,true,0);m.RecordRespawn();
            Require(m.Snapshot().elapsedSeconds==1200&&m.Snapshot().enemiesDefeated==100&&m.Snapshot().soulsAbsorbed==10&&m.Snapshot().respawns==1,"frozen completion snapshot");
            d.enemiesDefeated=-1;d.achievements[0].unlocked=false;
            Require(m.Snapshot().enemiesDefeated==100&&m.Snapshot().achievements[0].unlocked,"snapshot isolation");
            m.Begin("late","start","Chapter01");m.SetElapsed(1200.001);m.RecordDeath(RunActorKind.Gluttony,"finish");
            Require(!m.Snapshot().achievements[5].unlocked,"over 20 minutes must not unlock speed achievement");
            m.Begin("new","start","Chapter01");m.SetElapsed(50);m.RecordDeath(RunActorKind.OtherSpecialEnemy,"x");
            m.RecordDeath(RunActorKind.Ignore,"x");m.Abandon("finish","returned_to_menu");m.SetElapsed(500);
            d=m.Snapshot();Require(d.status=="abandoned"&&!d.demoCompleted&&!d.firstFloorCompleted&&d.enemiesDefeated==1&&d.elapsedSeconds==50,"abandon / ignored props / timer freeze");
            m.Begin("reset","start","Chapter01");Require(m.Snapshot().enemiesDefeated==0&&m.Snapshot().soulsAbsorbed==0&&m.Snapshot().attempts==1,"new game resets counters");
            m.SetElapsed(double.NaN);m.SetElapsed(double.PositiveInfinity);m.SetElapsed(-3);Require(m.Snapshot().elapsedSeconds==0,"invalid durations rejected");
            Require(RunStatisticsUploader.NextProgress(96,100,true,8,false)==100,"cumulative progress is clamped to the goal");
            Require(RunStatisticsUploader.NextProgress(7,10,true,5,false)==10&&RunStatisticsUploader.NextProgress(3,10,true,4,false)==7,"cumulative uses the achievement's own goal");
            Require(RunStatisticsUploader.NextProgress(40,0,true,0,false)==-1&&RunStatisticsUploader.NextProgress(100,100,true,5,true)==-1,"nothing to send when the run adds nothing or the goal is reached");
            Require(RunStatisticsUploader.NextProgress(0,0,false,1,true)==100&&RunStatisticsUploader.NextProgress(0,0,false,1,false)==-1,"one-off achievement completes only when unlocked in the run");
            Require(RunStatisticsUploader.NextProgress(0,500,true,999,false)==100,"never above 100 (backend limit)");
            Require(System.Text.RegularExpressions.Regex.IsMatch(RunStatisticsUploader.IdempotencyKey("0123456789abcdef0123456789abcdef","defeat_100_enemies"),"^[A-Za-z0-9._:-]{8,128}$"),"idempotency key matches the backend pattern");
            Require(RunStatisticsUploader.IdempotencyKey(new string('a',200),"x").Length==128&&RunStatisticsUploader.IdempotencyKey("r u/n","s").IndexOf(' ')<0,"idempotency key is trimmed and sanitized");
            Require(!RunStatisticsUploader.IsFinal(UnityEngine.Networking.UnityWebRequest.Result.ConnectionError,0)&&!RunStatisticsUploader.IsFinal(UnityEngine.Networking.UnityWebRequest.Result.ProtocolError,409)
                &&!RunStatisticsUploader.IsFinal(UnityEngine.Networking.UnityWebRequest.Result.ProtocolError,503)&&!RunStatisticsUploader.IsFinal(UnityEngine.Networking.UnityWebRequest.Result.ProtocolError,401)
                &&RunStatisticsUploader.IsFinal(UnityEngine.Networking.UnityWebRequest.Result.ProtocolError,400),"offline / in-progress / server errors retry; bad requests are dropped");
            string payload=Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("{\"aud\":\"authenticated\",\"sub\":\"5f0c2b1e-1111-4a2b-9c3d-abcdefabcdef\"}")).TrimEnd('=').Replace('+','-').Replace('/','_');
            Require(RunStatisticsUploader.TokenSub("h."+payload+".s")=="5f0c2b1e-1111-4a2b-9c3d-abcdefabcdef"&&RunStatisticsUploader.TokenSub("not-a-jwt")==null,"run owner read from the token's sub");
        }
        static void Require(bool condition,string message){if(!condition)throw new InvalidOperationException("Run statistics check failed: "+message);}
    }
}
#endif
