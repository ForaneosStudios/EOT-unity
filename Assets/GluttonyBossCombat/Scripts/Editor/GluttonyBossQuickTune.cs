#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Echoes.GluttonyArena;

namespace Echoes.GluttonyBossCombat.Editor
{
    public static class GluttonyBossQuickTune
    {
        [MenuItem("Tools/Gluttony Boss/Apply Faster Combat And Solid Body")]
        public static void Apply()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Message("Exit Play Mode before applying."); return; }
            GameObject selected = Selection.activeGameObject;
            GluttonyBoss2D boss = selected != null ? selected.GetComponentInParent<GluttonyBoss2D>() : null;
            if (boss == null && selected != null)
            {
                BossArenaController2D arena = selected.GetComponentInParent<BossArenaController2D>();
                if (arena != null && arena.bossRoot != null) boss = arena.bossRoot.GetComponent<GluttonyBoss2D>();
            }
            if (boss == null || EditorUtility.IsPersistent(boss)) { Message("Select Boss_Gluttony or the existing GluttonyBossArena in Hierarchy."); return; }
            const string spritePath = "Assets/GluttonyBossCombat/Sprites/Acid/FinalBoss_AcidVolley_12.png";
            Sprite planted = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
            if (planted == null) { Message("Missing original sprite: " + spritePath + ". Keep your existing Sprites folder."); return; }
            var runtimeController = boss.animator != null ? boss.animator.runtimeAnimatorController : null;
            if (runtimeController == null) { Message("The installed boss has no Animator Controller."); return; }
            AnimationClip idle = null;
            foreach (AnimationClip clip in runtimeController.animationClips) if (clip.name == "Idle") { idle = clip; break; }
            if (idle == null) { Message("Missing generated Idle clip. Install the original boss first."); return; }
            Undo.RecordObject(boss, "Faster Gluttony combat");
            boss.walkSpeed = 3.5f; boss.runSpeed = 6; boss.runBeyond = 6; boss.recovery = 0.35f;
            boss.acidAimSeconds = 0.45f; boss.acidLockSeconds = 0.18f; boss.acidSpeed = 16; boss.acidCooldown = 4.5f;
            boss.blockWalkingThrough = true;
            Undo.RecordObject(idle, "Planted Gluttony idle pose");
            idle.ClearCurves();
            AnimationUtility.SetObjectReferenceCurve(idle, EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"),
                new[] { new ObjectReferenceKeyframe {time = 0, value = planted}, new ObjectReferenceKeyframe {time = 1, value = planted} });
            float scale = 1.75f * 365f / 342f;
            foreach (string axis in new[] {"x", "y"}) AnimationUtility.SetEditorCurve(idle,
                EditorCurveBinding.FloatCurve("", typeof(Transform), "m_LocalScale." + axis), AnimationCurve.Constant(0, 1, scale));
            var settings = AnimationUtility.GetAnimationClipSettings(idle); settings.loopTime = true; AnimationUtility.SetAnimationClipSettings(idle, settings);
            AnimationUtility.SetAnimationEvents(idle, Array.Empty<AnimationEvent>());
            var capsule = boss.GetComponent<CapsuleCollider2D>();
            if (capsule != null)
            {
                Undo.RecordObject(capsule, "Solid boss body"); capsule.isTrigger = false; capsule.enabled = true;
                int layers = boss.groundLayers.value;
                int priority = 100;
                if (boss.player != null)
                    foreach (Collider2D col in boss.player.GetComponentsInChildren<Collider2D>(true))
                        if (GluttonyDamage.IsPlayerBody(col, boss.player))
                        { layers |= 1 << col.gameObject.layer; priority = Mathf.Max(priority, col.layerOverridePriority < int.MaxValue ? col.layerOverridePriority + 1 : int.MaxValue); }
                capsule.includeLayers = capsule.includeLayers.value | layers;
                capsule.excludeLayers = capsule.excludeLayers.value & ~layers; capsule.layerOverridePriority = priority;
                EditorUtility.SetDirty(capsule);
                if (PrefabUtility.IsPartOfPrefabInstance(capsule)) PrefabUtility.RecordPrefabInstancePropertyModifications(capsule);
            }
            if (boss.visual != null)
            {
                Undo.RecordObject(boss.visual, "Boss default pose"); boss.visual.sprite = planted;
                Undo.RecordObject(boss.visual.transform, "Boss default pose scale"); boss.visual.transform.localScale = new Vector3(scale, scale, 1);
                EditorUtility.SetDirty(boss.visual); EditorUtility.SetDirty(boss.visual.transform);
                if (PrefabUtility.IsPartOfPrefabInstance(boss.visual)) PrefabUtility.RecordPrefabInstancePropertyModifications(boss.visual);
                if (PrefabUtility.IsPartOfPrefabInstance(boss.visual.transform)) PrefabUtility.RecordPrefabInstancePropertyModifications(boss.visual.transform);
            }
            EditorUtility.SetDirty(boss); EditorUtility.SetDirty(idle);
            if (PrefabUtility.IsPartOfPrefabInstance(boss)) PrefabUtility.RecordPrefabInstancePropertyModifications(boss);
            EditorSceneManager.MarkSceneDirty(boss.gameObject.scene); AssetDatabase.SaveAssets(); Selection.activeGameObject = boss.gameObject;
            Message("Applied faster movement, shorter acid aim, planted Idle and grounded solid body. Health, jump height, waves and videos were not modified. Save with Ctrl+S and test walking, dash, acid and landing in Play Mode.");
        }
        static void Message(string message) => EditorUtility.DisplayDialog("Gluttony Boss Tuning", message, "OK");
    }
}
#endif
