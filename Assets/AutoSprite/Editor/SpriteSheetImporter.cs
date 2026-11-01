#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace AutoSprite.Editor
{
    public static class SpriteSheetImporter
    {
        [Serializable] public class FrameRect { public int x; public int y; public int w; public int h; }
        [Serializable] public class Frame
        {
            public string name;
            public FrameRect rect;
            public Vector2 pivot = new Vector2(0.5f, 0.5f);
            public float duration = 0.1f;
        }

        [Serializable] public class AnimDef
        {
            public string name;
            public string[] frames;
            public bool loop = true;
            public float fps = 12f;
            public bool usePerFrameDurations = false;
        }

        [Serializable] public class SpriteSheetMeta
        {
            public string characterName;
            public int sheetWidth;
            public int sheetHeight;
            public int pixelsPerUnit = 32;
            public bool yIsTopLeft = true;
            public Frame[] frames;
            public AnimDef[] animations;
        }

        public struct ImportResult
        {
            public int CreatedSprites;
            public int CreatedClips;
            public string AssetFolderPath;
        }

        public static ImportResult ImportSpritesheetFromLocal(
            string pngFsPath,
            string jsonFsPath,
            string outRootFs,
            bool buildAnimator)
        {
            if (!File.Exists(pngFsPath)) throw new FileNotFoundException("PNG not found", pngFsPath);
            if (!File.Exists(jsonFsPath)) throw new FileNotFoundException("JSON not found", jsonFsPath);

            var fileBase = Path.GetFileNameWithoutExtension(pngFsPath);
            var outFsFolder = Path.Combine(outRootFs, Sanitize(fileBase));
            Directory.CreateDirectory(outFsFolder);

            var destPngFs = Path.Combine(outFsFolder, Path.GetFileName(pngFsPath));
            var destJsonFs = Path.Combine(outFsFolder, Path.GetFileName(jsonFsPath));
            File.Copy(pngFsPath, destPngFs, true);
            File.Copy(jsonFsPath, destJsonFs, true);

            return ImportFromAssetFiles(destPngFs, destJsonFs, outFsFolder, buildAnimator);
        }

        public static ImportResult ImportSpritesheetFromBytes(
            byte[] pngBytes,
            string json,
            string outRootFs,
            string folderHint,
            bool buildAnimator)
        {
            if (pngBytes == null || pngBytes.Length == 0)
                throw new ArgumentException("PNG data is empty.", nameof(pngBytes));
            if (string.IsNullOrEmpty(json))
                throw new ArgumentException("Metadata JSON is empty.", nameof(json));

            var folderName = string.IsNullOrEmpty(folderHint) ? "ImportedSpritesheet" : folderHint;
            folderName = Sanitize(folderName);

            var outFsFolder = Path.Combine(outRootFs, folderName);
            Directory.CreateDirectory(outFsFolder);

            var pngFsPath = Path.Combine(outFsFolder, $"{folderName}.png");
            var jsonFsPath = Path.Combine(outFsFolder, $"{folderName}.json");
            File.WriteAllBytes(pngFsPath, pngBytes);
            File.WriteAllText(jsonFsPath, json);

            return ImportFromAssetFiles(pngFsPath, jsonFsPath, outFsFolder, buildAnimator);
        }

        public static ImportResult ImportSpritesheetFromAtlas(
            string pngFsPath,
            string atlasJsonFsPath,
            string outRootFs,
            string characterName,
            string animationName,
            bool buildAnimator)
        {
            if (!File.Exists(pngFsPath)) throw new FileNotFoundException("PNG not found", pngFsPath);
            if (!File.Exists(atlasJsonFsPath)) throw new FileNotFoundException("atlas.json not found", atlasJsonFsPath);

            var atlasJson = File.ReadAllText(atlasJsonFsPath);
            var meta = ConvertAtlasToMeta(atlasJson, characterName, animationName);

            var folderHint = $"{characterName}_{animationName}".Trim('_');
            if (string.IsNullOrEmpty(folderHint))
                folderHint = Path.GetFileNameWithoutExtension(pngFsPath);

            var sanitizedFolder = Sanitize(folderHint);
            var result = ImportSpritesheetFromBytes(File.ReadAllBytes(pngFsPath), JsonUtility.ToJson(meta, true), outRootFs, folderHint, buildAnimator);

            try
            {
                var destAtlas = Path.Combine(outRootFs, sanitizedFolder, Path.GetFileName(atlasJsonFsPath));
                File.Copy(atlasJsonFsPath, destAtlas, true);
            }
            catch (Exception copyEx)
            {
                Debug.LogWarning($"[AutoSprite] Could not copy atlas.json to imported folder: {copyEx.Message}");
            }

            return result;
        }

        private static ImportResult ImportFromAssetFiles(
            string pngFsPath,
            string jsonFsPath,
            string outFsFolder,
            bool buildAnimator)
        {
            var assetFolder = FsToAssetPath(outFsFolder);
            var pngAssetPath = FsToAssetPath(pngFsPath);

            var jsonText = File.ReadAllText(jsonFsPath);
            var meta = ParseMeta(jsonText, pngFsPath);

            if (string.IsNullOrEmpty(meta.characterName))
                meta.characterName = Path.GetFileNameWithoutExtension(pngFsPath);

            AssetDatabase.ImportAsset(pngAssetPath, ImportAssetOptions.ForceSynchronousImport);
            var textureImporter = (TextureImporter)AssetImporter.GetAtPath(pngAssetPath);
            if (textureImporter == null)
                throw new Exception($"TextureImporter not found at {pngAssetPath}");

            textureImporter.textureType = TextureImporterType.Sprite;
            textureImporter.spriteImportMode = SpriteImportMode.Multiple;
            textureImporter.mipmapEnabled = false;
            textureImporter.filterMode = FilterMode.Point;
            textureImporter.alphaIsTransparency = true;
            textureImporter.spritePixelsPerUnit = Mathf.Max(1, meta.pixelsPerUnit);
            var factory = new SpriteDataProviderFactories();
            factory.Init();

            var dataProvider = factory.GetSpriteEditorDataProviderFromObject(textureImporter);
            dataProvider.InitSpriteEditorDataProvider();

            var spriteRects = BuildSpriteRects(meta);
            dataProvider.SetSpriteRects(spriteRects);

            var nameFileIdProvider = dataProvider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            if (nameFileIdProvider != null)
            {
                var nameFileIdPairs = spriteRects.Select(spriteRect =>
                    new SpriteNameFileIdPair(spriteRect.name, spriteRect.spriteID));
                nameFileIdProvider.SetNameFileIdPairs(nameFileIdPairs);
            }

            dataProvider.Apply();

            EditorUtility.DisplayProgressBar("AutoSprite", "Slicing sprites...", 0.45f);
            textureImporter.SaveAndReimport();
            EditorUtility.ClearProgressBar();

            var sprites = AssetDatabase.LoadAllAssetsAtPath(pngAssetPath).OfType<Sprite>().ToArray();
            var spriteByName = sprites.ToDictionary(s => s.name, s => s);

            int clipCount = 0;
            if (meta.animations != null && meta.animations.Length > 0)
            {
                foreach (var anim in meta.animations)
                {
                    var clip = AnimationBuilder.BuildSpriteClip(anim, meta, spriteByName);
                    var clipPath = Path.Combine(assetFolder, $"{meta.characterName}_{anim.name}.anim").Replace("\\", "/");
                    AssetDatabase.CreateAsset(clip, clipPath);
                    clipCount++;
                }
            }

            if (buildAnimator && clipCount > 0)
            {
                var controller = AnimationBuilder.CreateOrUpdateAnimator(assetFolder, meta);
                var defaultSprite = ResolveDefaultSprite(meta, spriteByName, sprites);
                AnimationBuilder.CreateOrUpdatePrefab(assetFolder, meta, controller, defaultSprite);
            }

            AssetDatabase.SaveAssets();

            return new ImportResult
            {
                CreatedSprites = sprites.Length,
                CreatedClips = clipCount,
                AssetFolderPath = assetFolder
            };
        }

        private static SpriteRect[] BuildSpriteRects(SpriteSheetMeta meta)
        {
            var rects = new SpriteRect[meta.frames.Length];

            for (int i = 0; i < meta.frames.Length; i++)
            {
                var frame = meta.frames[i];
                int x = frame.rect.x;
                int y = frame.rect.y;
                int w = frame.rect.w;
                int h = frame.rect.h;

                if (meta.yIsTopLeft)
                {
                    y = meta.sheetHeight - (frame.rect.y + frame.rect.h);
                }

                var spriteRect = new SpriteRect
                {
                    name = string.IsNullOrEmpty(frame.name) ? Guid.NewGuid().ToString("N") : frame.name,
                    rect = new Rect(x, y, w, h),
                    alignment = SpriteAlignment.Custom,
                    pivot = new Vector2(
                        Mathf.Clamp01(frame.pivot.x),
                        Mathf.Clamp01(frame.pivot.y))
                };

                spriteRect.spriteID = GUID.Generate();
                rects[i] = spriteRect;
            }

            return rects;
        }

        private static Sprite ResolveDefaultSprite(
            SpriteSheetMeta meta,
            Dictionary<string, Sprite> spriteByName,
            Sprite[] sprites)
        {
            if (meta.animations != null)
            {
                foreach (var anim in meta.animations)
                {
                    if (anim?.frames == null) continue;
                    foreach (var frame in anim.frames)
                    {
                        if (string.IsNullOrEmpty(frame)) continue;
                        if (spriteByName.TryGetValue(frame, out var sprite))
                            return sprite;
                    }
                }
            }

            return sprites != null && sprites.Length > 0 ? sprites[0] : null;
        }

        private static SpriteSheetMeta ParseMeta(string jsonText, string pngFsPath)
        {
            SpriteSheetMeta meta = null;
            Exception lastError = null;

            try
            {
                meta = JsonUtility.FromJson<SpriteSheetMeta>(jsonText);
            }
            catch (Exception ex)
            {
                lastError = ex;
            }

            if (meta != null && meta.frames != null && meta.frames.Length > 0)
                return meta;

            try
            {
                var atlasMeta = ConvertAtlasToMeta(jsonText, meta?.characterName, meta?.animations?.FirstOrDefault()?.name);
                if (atlasMeta != null && atlasMeta.frames != null && atlasMeta.frames.Length > 0)
                {
                    if (meta != null)
                    {
                        // JsonUtility leaves pixelsPerUnit at its default of 32 when the key is
                        // absent, so only honor it when the JSON actually contained the key.
                        // Otherwise the atlas-derived value would always be discarded.
                        if (meta.pixelsPerUnit > 0 && JsonHasKey(jsonText, "pixelsPerUnit"))
                            atlasMeta.pixelsPerUnit = meta.pixelsPerUnit;
                        if (meta.sheetWidth > 0)
                            atlasMeta.sheetWidth = meta.sheetWidth;
                        if (meta.sheetHeight > 0)
                            atlasMeta.sheetHeight = meta.sheetHeight;
                        atlasMeta.yIsTopLeft = meta.yIsTopLeft;
                    }

                    if (string.IsNullOrEmpty(atlasMeta.characterName))
                        atlasMeta.characterName = Path.GetFileNameWithoutExtension(pngFsPath);

                    return atlasMeta;
                }
            }
            catch (Exception ex)
            {
                lastError = ex;
            }

            var message = "Spritesheet JSON did not contain any usable frames.";
            if (lastError != null)
                message += $" ({lastError.Message})";
            throw new Exception(message);
        }

        private static SpriteSheetMeta ConvertAtlasToMeta(string atlasJson, string characterName, string animationName)
        {
            if (string.IsNullOrEmpty(atlasJson))
                throw new ArgumentException("Atlas JSON is empty.", nameof(atlasJson));

            AtlasRoot atlas;
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(atlasJson)))
            {
                var serializer = new DataContractJsonSerializer(
                    typeof(AtlasRoot),
                    new DataContractJsonSerializerSettings
                    {
                        UseSimpleDictionaryFormat = true
                    });
                atlas = serializer.ReadObject(stream) as AtlasRoot;
            }

            if (atlas?.frames == null || atlas.frames.Count == 0)
                throw new Exception("Atlas JSON does not define any frames.");

            var ordered = atlas.frames
                .Select(kv => new AtlasFrameEntry
                {
                    SortKey = ParseAtlasKey(kv.Key),
                    Name = kv.Key,
                    Frame = ResolveAtlasFrame(kv.Value)
                })
                .OrderBy(entry => entry.SortKey)
                .ThenBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var resolvedCharacter = string.IsNullOrWhiteSpace(characterName) ? "AutoSpriteCharacter" : characterName;
            var resolvedAnimation = string.IsNullOrWhiteSpace(animationName) ? "AutoSpriteAnim" : animationName;

            var frames = new List<Frame>(ordered.Count);
            for (int i = 0; i < ordered.Count; i++)
            {
                var entry = ordered[i];
                if (entry.Frame.w <= 0 || entry.Frame.h <= 0)
                {
                    throw new Exception(
                        $"Atlas frame '{entry.Name}' has an invalid size {entry.Frame.w}x{entry.Frame.h}. " +
                        "Each frame needs x/y/w/h either at the top level or nested under \"frame\".");
                }

                var frameName = $"{resolvedAnimation}_{i:D3}";
                frames.Add(new Frame
                {
                    name = frameName,
                    rect = new FrameRect
                    {
                        x = entry.Frame.x,
                        y = entry.Frame.y,
                        w = entry.Frame.w,
                        h = entry.Frame.h
                    },
                    pivot = new Vector2(0.5f, 0.5f),
                    duration = Mathf.Max(0.01f, (float)entry.Frame.duration)
                });
            }

            int sheetWidth = atlas.meta?.size?.w ?? 0;
            int sheetHeight = atlas.meta?.size?.h ?? 0;
            if (sheetWidth <= 0 || sheetHeight <= 0)
            {
                foreach (var entry in ordered)
                {
                    sheetWidth = Mathf.Max(sheetWidth, entry.Frame.x + entry.Frame.w);
                    sheetHeight = Mathf.Max(sheetHeight, entry.Frame.y + entry.Frame.h);
                }
            }

            // PPU = frame width so every character is one world unit wide regardless of
            // generation resolution. Newer atlases omit meta.frame_size, so fall back to
            // the frames themselves (grid sheets have uniform frame sizes).
            int frameSizeW = atlas.meta?.frameSize?.w ?? 0;
            if (frameSizeW <= 0)
                frameSizeW = ordered.Max(entry => entry.Frame.w);

            bool usePerFrameDurations = frames.Count > 1 && frames.Any(f => !Mathf.Approximately(f.duration, frames[0].duration));

            var animation = new AnimDef
            {
                name = resolvedAnimation,
                frames = frames.Select(f => f.name).ToArray(),
                loop = true,
                fps = 12f,
                usePerFrameDurations = usePerFrameDurations
            };

            var meta = new SpriteSheetMeta
            {
                characterName = resolvedCharacter,
                sheetWidth = sheetWidth,
                sheetHeight = sheetHeight,
                pixelsPerUnit = Mathf.Max(1, frameSizeW),
                yIsTopLeft = true,
                frames = frames.ToArray(),
                animations = new[] { animation }
            };

            return meta;
        }

        /// <summary>
        /// Normalizes an atlas frame to the flat x/y/w/h shape. Older atlases put the
        /// rect at the top level; newer TexturePacker-style ones nest it under "frame".
        /// DataContractJsonSerializer silently leaves missing members at 0, so without
        /// this the nested format produced zero-sized sprites.
        /// </summary>
        private static AtlasFrame ResolveAtlasFrame(AtlasFrame frame)
        {
            if (frame == null)
                return new AtlasFrame();

            var nested = frame.frame;
            if (nested != null && (frame.w <= 0 || frame.h <= 0))
            {
                frame.x = nested.x;
                frame.y = nested.y;
                frame.w = nested.w;
                frame.h = nested.h;
            }

            return frame;
        }

        private static bool JsonHasKey(string json, string key)
        {
            if (string.IsNullOrEmpty(json) || string.IsNullOrEmpty(key))
                return false;

            return System.Text.RegularExpressions.Regex.IsMatch(
                json,
                "\"" + System.Text.RegularExpressions.Regex.Escape(key) + "\"\\s*:");
        }

        private static int ParseAtlasKey(string key)
        {
            if (int.TryParse(key, NumberStyles.Integer, CultureInfo.InvariantCulture, out var idx))
                return idx;

            var digits = new string(key.Where(char.IsDigit).ToArray());
            if (int.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out idx))
                return idx;

            return int.MaxValue;
        }

        [DataContract]
        private class AtlasRoot
        {
            [DataMember(Name = "frames")] public Dictionary<string, AtlasFrame> frames;
            [DataMember(Name = "meta")] public AtlasMeta meta;
        }

        [DataContract]
        private class AtlasFrame
        {
            [DataMember(Name = "x")] public int x;
            [DataMember(Name = "y")] public int y;
            [DataMember(Name = "w")] public int w;
            [DataMember(Name = "h")] public int h;
            [DataMember(Name = "duration")] public double duration;
            // Newer atlases nest the rect under "frame" (TexturePacker hash format).
            [DataMember(Name = "frame")] public AtlasRect frame;
        }

        [DataContract]
        private class AtlasRect
        {
            [DataMember(Name = "x")] public int x;
            [DataMember(Name = "y")] public int y;
            [DataMember(Name = "w")] public int w;
            [DataMember(Name = "h")] public int h;
        }

        [DataContract]
        private class AtlasMeta
        {
            [DataMember(Name = "size")] public AtlasSize size;
            [DataMember(Name = "frame_size")] public AtlasSize frameSize;
        }

        [DataContract]
        private class AtlasSize
        {
            [DataMember(Name = "w")] public int w;
            [DataMember(Name = "h")] public int h;
        }

        private class AtlasFrameEntry
        {
            public int SortKey;
            public string Name;
            public AtlasFrame Frame;
        }

        private static string FsToAssetPath(string fsPath)
        {
            fsPath = fsPath.Replace("\\", "/");
            var dataPath = Application.dataPath.Replace("\\", "/");

            if (!fsPath.StartsWith(dataPath, StringComparison.OrdinalIgnoreCase))
                throw new Exception($"Path must be inside the project Assets folder. Got {fsPath}");

            return "Assets" + fsPath.Substring(dataPath.Length);
        }

        private static string Sanitize(string name)
        {
            foreach (var c in Path.GetInvalidFileNameChars())
            {
                name = name.Replace(c, '_');
            }

            if (string.IsNullOrWhiteSpace(name))
                name = "AutoSprite";

            return name;
        }
    }
}
#endif
