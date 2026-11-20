#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Echoes.GluttonyArena.Editor
{
    [CustomEditor(typeof(ArenaVictoryFlow))]
    public sealed class ArenaVictoryFlowInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            var flow = (ArenaVictoryFlow)target;
            EditorGUILayout.Space();
            EditorGUILayout.HelpBox("Boss defeat -> Defeat Video -> fade to black -> run statistics -> Return to menu. Assign the movie and menu scene below.", MessageType.Info);
            SceneAsset current = null;
            if (!string.IsNullOrEmpty(flow.menuSceneName))
            {
                current = AssetDatabase.LoadAssetAtPath<SceneAsset>(flow.menuSceneName);
                if (current == null)
                    foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
                        if (Path.GetFileNameWithoutExtension(s.path) == flow.menuSceneName) { current = AssetDatabase.LoadAssetAtPath<SceneAsset>(s.path); break; }
            }
            EditorGUI.BeginChangeCheck();
            SceneAsset selected = (SceneAsset)EditorGUILayout.ObjectField("Menu Scene Asset", current, typeof(SceneAsset), false);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(flow, "Assign victory menu scene");
                flow.menuSceneName = selected != null ? AssetDatabase.GetAssetPath(selected) : string.Empty;
                EditorUtility.SetDirty(flow);
            }
            using (new EditorGUI.DisabledScope(selected == null || Application.isPlaying))
                if (GUILayout.Button("Add / Enable Menu Scene in Build List"))
                {
                    string path = AssetDatabase.GetAssetPath(selected);
                    var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
                    int index = scenes.FindIndex(x => x.path == path);
                    if (index >= 0) scenes[index] = new EditorBuildSettingsScene(path, true);
                    else scenes.Add(new EditorBuildSettingsScene(path, true));
                    EditorBuildSettings.scenes = scenes.ToArray();
                    Debug.Log("Menu scene enabled in the shared build scene list. If your Build Profile overrides the scene list, enable it there too.", flow);
                }
            using (new EditorGUI.DisabledScope(!Application.isPlaying))
                if (GUILayout.Button("TEST: Boss Defeated -> Movie -> Victory")) flow.DebugPreview();
        }
    }
}
#endif
