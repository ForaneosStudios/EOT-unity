#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace AutoSprite.Editor
{
    public static class AnimationBuilder
    {
        public static AnimationClip BuildSpriteClip(
            SpriteSheetImporter.AnimDef anim,
            SpriteSheetImporter.SpriteSheetMeta meta,
            Dictionary<string, Sprite> spriteByName)
        {
            var clip = new AnimationClip
            {
                frameRate = Mathf.Max(1f, anim.fps)
            };

            var binding = new EditorCurveBinding
            {
                type = typeof(SpriteRenderer),
                path = string.Empty,
                propertyName = "m_Sprite"
            };

            var keyframes = new List<ObjectReferenceKeyframe>();
            float t = 0f;

            foreach (var frameName in anim.frames)
            {
                if (!spriteByName.TryGetValue(frameName, out var sprite))
                {
                    Debug.LogWarning($"[AutoSprite] Sprite frame not found: {frameName}");
                    continue;
                }

                keyframes.Add(new ObjectReferenceKeyframe
                {
                    time = t,
                    value = sprite
                });

                if (anim.usePerFrameDurations)
                {
                    var metaFrame = meta.frames?.FirstOrDefault(fr => fr.name == frameName);
                    var duration = (metaFrame != null && metaFrame.duration > 0f)
                        ? metaFrame.duration
                        : 1f / anim.fps;
                    t += duration;
                }
                else
                {
                    t += 1f / anim.fps;
                }
            }

            AnimationUtility.SetObjectReferenceCurve(clip, binding, keyframes.ToArray());

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = anim.loop;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            return clip;
        }

        public static AnimatorController CreateOrUpdateAnimator(
            string assetFolder,
            SpriteSheetImporter.SpriteSheetMeta meta)
        {
            var controllerPath = System.IO.Path.Combine(assetFolder, $"{meta.characterName}_Controller.controller").Replace("\\", "/");
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);

            if (controller == null)
            {
                controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
            }

            var clipGuids = AssetDatabase.FindAssets($"t:AnimationClip {meta.characterName}_", new[] { assetFolder });
            var clips = new List<AnimationClip>();
            foreach (var guid in clipGuids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (clip != null)
                {
                    clips.Add(clip);
                }
            }

            var stateMachine = controller.layers[0].stateMachine;

            foreach (var state in stateMachine.states.ToArray())
            {
                stateMachine.RemoveState(state.state);
            }

            AnimatorState defaultState = null;
            foreach (var clip in clips)
            {
                var state = stateMachine.AddState(clip.name);
                state.motion = clip;

                if (defaultState == null || clip.name.ToLowerInvariant().Contains("idle"))
                {
                    defaultState = state;
                }
            }

            if (defaultState != null)
            {
                stateMachine.defaultState = defaultState;
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        public static void CreateOrUpdatePrefab(
            string assetFolder,
            SpriteSheetImporter.SpriteSheetMeta meta,
            AnimatorController controller,
            Sprite defaultSprite)
        {
            if (controller == null)
                return;

            var prefabPath = System.IO.Path.Combine(assetFolder, $"{meta.characterName}.prefab").Replace("\\", "/");
            GameObject prefabRoot = null;
            bool loadedPrefab = false;
            var existingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);

            if (existingPrefab != null)
            {
                prefabRoot = PrefabUtility.LoadPrefabContents(prefabPath);
                loadedPrefab = true;
            }
            else
            {
                prefabRoot = new GameObject(meta.characterName ?? "AutoSpriteCharacter");
            }

            try
            {
                var spriteRenderer = prefabRoot.GetComponent<SpriteRenderer>();
                if (spriteRenderer == null)
                    spriteRenderer = prefabRoot.AddComponent<SpriteRenderer>();
                if (defaultSprite != null)
                    spriteRenderer.sprite = defaultSprite;

                var animator = prefabRoot.GetComponent<Animator>();
                if (animator == null)
                    animator = prefabRoot.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;

                PrefabUtility.SaveAsPrefabAsset(prefabRoot, prefabPath);
            }
            finally
            {
                if (loadedPrefab)
                {
                    PrefabUtility.UnloadPrefabContents(prefabRoot);
                }
                else if (prefabRoot != null)
                {
                    GameObject.DestroyImmediate(prefabRoot);
                }
            }
        }
    }
}
#endif
