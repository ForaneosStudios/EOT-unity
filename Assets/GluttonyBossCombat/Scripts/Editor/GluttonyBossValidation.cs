#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Echoes.GluttonyBossCombat.Editor
{
    public static class GluttonyBossValidation
    {
        [MenuItem("Tools/Gluttony Boss/Validate Selected Boss")]
        public static void ValidateSelected()
        {
            GluttonyBoss2D boss = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<GluttonyBoss2D>() : null;
            if (boss == null) { EditorUtility.DisplayDialog("Validate Boss", "Select Boss_Gluttony in Hierarchy.", "OK"); return; }
            var problems = new List<string>();
            if (boss.arena == null || boss.arena.bossRoot != boss.gameObject || boss.arena.bossHealth != boss.health) problems.Add("Arena / Boss Root / Boss Health binding is missing or points to another object.");
            if (boss.player == null) problems.Add("Player is missing.");
            if (boss.health == null || boss.health.GetType().Name != "Health") problems.Add("The original Health component is missing.");
            if (boss.gameObject.layer != LayerMask.NameToLayer("Enemy")) problems.Add("Boss root must use the Enemy layer.");
            if (boss.groundLayers.value == 0) problems.Add("Ground Layers is empty.");
            var body = boss.GetComponent<Rigidbody2D>();
            if (body == null || body.bodyType != RigidbodyType2D.Dynamic || !body.simulated || body.gravityScale <= 0) problems.Add("Rigidbody2D must be dynamic, simulated, and have positive Gravity Scale.");
            if (boss.visual == null || boss.effectsMaterial == null || boss.audioSource == null) problems.Add("Visual, Effects Material or Audio Source is missing.");
            if (boss.acidFrames == null || boss.acidFrames.Length != 8 || boss.acidImpactFrames == null || boss.acidImpactFrames.Length != 12 || boss.slamFrames == null || boss.slamFrames.Length != 8) problems.Add("Acid / impact frame arrays are incomplete.");
            foreach (AudioClip clip in new[] { boss.clawWhoosh, boss.jumpLaunch, boss.slamImpact, boss.acidSpit, boss.acidImpact, boss.hurtSound })
                if (clip == null) problems.Add("One or more attack audio clips are missing.");
            if (boss.footsteps == null || boss.footsteps.Length != 2 || boss.footsteps[0] == null || boss.footsteps[1] == null) problems.Add("Footstep audio is incomplete.");
            var controller = boss.animator != null ? boss.animator.runtimeAnimatorController as AnimatorController : null;
            if (controller == null) problems.Add("Animator Controller is missing.");
            else
            {
                var names = new HashSet<string>();
                foreach (ChildAnimatorState state in controller.layers[0].stateMachine.states)
                {
                    names.Add(state.state.name);
                    if (!(state.state.motion is AnimationClip clip)) { problems.Add("Missing clip: " + state.state.name); continue; }
                    foreach (AnimationEvent animationEvent in AnimationUtility.GetAnimationEvents(clip))
                        if (animationEvent.time > clip.length + 0.001f || typeof(GluttonyAnimationRelay).GetMethod(animationEvent.functionName, Type.EmptyTypes) == null)
                            problems.Add("Invalid event in " + clip.name + ": " + animationEvent.functionName);
                }
                foreach (string required in new[] {"Idle","Walk","Run","Claw","Acid","JumpStart","JumpRise","JumpFall","Land","BellyBash"})
                    if (!names.Contains(required)) problems.Add("Missing Animator state: " + required);
                string[] modes = {"Idle","Walk","Run","Claw","Acid","JumpStart","JumpRise","JumpFall","Land","BellyBash"};
                for (int mode = 0; mode < modes.Length; mode++)
                {
                    bool found = false;
                    foreach (var transition in controller.layers[0].stateMachine.anyStateTransitions)
                        if (transition.destinationState != null && transition.destinationState.name == modes[mode])
                            foreach (var condition in transition.conditions)
                                if (condition.parameter == "Mode" && condition.mode == AnimatorConditionMode.Equals && Mathf.Approximately(condition.threshold, mode)) found = true;
                    if (!found) problems.Add("Missing Mode " + mode + " transition to " + modes[mode]);
                }
            }
            string result = problems.Count == 0 ? "References and generated animation assets passed these editor checks. Still test combat, waves, audio and victory in Play Mode." : string.Join("\n", problems);
            if (problems.Count == 0) Debug.Log("Gluttony Boss validation: " + result, boss); else Debug.LogError("Gluttony Boss validation:\n" + result, boss);
            EditorUtility.DisplayDialog("Validate Boss", result, "OK");
        }
    }
}
#endif
