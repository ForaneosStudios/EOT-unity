#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace Echoes.RunStatistics.Editor
{
    public static class DemoRunStatisticsTools
    {
        [MenuItem("Tools/Echoes/Run Statistics/Configure Current Demo")]
        public static void Configure()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode){Message("Exit Play Mode first.");return;}
            Directory.CreateDirectory("Assets/Resources");AssetDatabase.Refresh();
            const string path="Assets/Resources/DemoRunStatisticsConfig.asset";
            var config=AssetDatabase.LoadAssetAtPath<DemoRunSettings>(path);
            if(config==null){config=ScriptableObject.CreateInstance<DemoRunSettings>();AssetDatabase.CreateAsset(config,path);}
            int flows=0;
            foreach(var b in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                if(b==null||b.GetType().Name!="ArenaVictoryFlow")continue;
                Undo.RecordObject(b,"Final statistics and black transition");var so=new SerializedObject(b);
                var stats=so.FindProperty("showRunStatistics");if(stats!=null)stats.boolValue=true;
                var hold=so.FindProperty("postMovieBlackSeconds");if(hold!=null&&hold.floatValue<=0)hold.floatValue=.65f;
                so.ApplyModifiedProperties();EditorUtility.SetDirty(b);
                if(PrefabUtility.IsPartOfPrefabInstance(b))PrefabUtility.RecordPrefabInstancePropertyModifications(b);
                EditorSceneManager.MarkSceneDirty(b.gameObject.scene);flows++;
            }
            AssetDatabase.SaveAssets();Selection.activeObject=config;
            Message("Statistics configured. Final victory flows found: "+flows+". Save with Ctrl+S. Start from Menu > Play to time the intro too; direct Play in Chapter01 starts a fresh run automatically. No tracker GameObject is needed. Check gameplay/menu scene names on the selected settings asset.");
        }
        [MenuItem("Tools/Echoes/Run Statistics/Validate Current Scene")]
        public static void Validate()
        {
            int players=0,enemies=0,ignored=0;var report=new System.Text.StringBuilder();
            foreach(var h in Object.FindObjectsByType<Health>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                var kind=DemoRunTracker.Classify(h);
                if(kind==RunActorKind.Player)players++;else if(kind==RunActorKind.Ignore)ignored++;else enemies++;
                report.AppendLine(h.name+" -> "+kind);
            }
            Debug.Log("Run statistics classification (does NOT change counters):\n"+report);
            Message("Players: "+players+"; enemy Health components: "+enemies+"; ignored: "+ignored+". Full type list in Console. Spawned waves are classified at death through Health; they do not need individual setup.");
        }
        [MenuItem("Tools/Echoes/Run Statistics/Export Current Run JSON")]
        public static void Export()
        {
            if(!Application.isPlaying){Message("Use this in Play Mode.");return;}
            string path=DemoRunTracker.ExportCurrent();
            if(string.IsNullOrEmpty(path)){Message("No run to export, or writing failed. Check Console.");return;}
            EditorUtility.RevealInFinder(path);
        }
        static void Message(string text)=>EditorUtility.DisplayDialog("Run Statistics",text,"OK");
    }
}
#endif
