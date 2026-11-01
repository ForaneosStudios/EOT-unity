#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

namespace AutoSprite.Editor
{
    public class AutoSpriteSettings : ScriptableObject
    {
        public const string ProductionApiBase = "https://www.autosprite.io";

        public string baseUrl = ProductionApiBase;
        [TextArea] public string apiKey = "";

        private const string AssetPath = "Assets/AutoSprite/Editor/AutoSpriteSettings.asset";

        public static AutoSpriteSettings LoadOrCreate()
        {
            var settings = AssetDatabase.LoadAssetAtPath<AutoSpriteSettings>(AssetPath);

            if (settings == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(AssetPath) ?? "Assets/AutoSprite/Editor");
                settings = CreateInstance<AutoSpriteSettings>();
                settings.baseUrl = ProductionApiBase;
                AssetDatabase.CreateAsset(settings, AssetPath);
                AssetDatabase.SaveAssets();
            }

            return settings;
        }

        public static void Save(AutoSpriteSettings settings)
        {
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
        }
    }
}
#endif
