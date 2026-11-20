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
        }
        static void Require(bool condition,string message){if(!condition)throw new InvalidOperationException("Run statistics check failed: "+message);}
    }
}
#endif
