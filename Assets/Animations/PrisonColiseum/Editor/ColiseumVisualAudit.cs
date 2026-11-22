#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class ColiseumVisualAudit
{
    private static HashSet<Sprite> BodySprites(Animator animator)
    {
        var sprites = new HashSet<Sprite>();
        if (animator == null || animator.runtimeAnimatorController == null) return sprites;
        foreach (var clip in animator.runtimeAnimatorController.animationClips)
        {
            if (clip == null) continue;
            foreach (var binding in AnimationUtility.GetObjectReferenceCurveBindings(clip))
            {
                if (binding.type != typeof(SpriteRenderer) || binding.propertyName != "m_Sprite") continue;
                foreach (var key in AnimationUtility.GetObjectReferenceCurve(clip, binding)) if (key.value is Sprite sprite) sprites.Add(sprite);
            }
        }
        return sprites;
    }
    public static void WriteReport(PrisonColiseum2D arena)
    {
        var player = arena.playerLock != null ? arena.playerLock.animator : null;
        var playerSprites = BodySprites(player);
        var text = new StringBuilder("Coliseum visual asset audit. Names such as PlaceholderBody are allowed.\n");
        bool overlap = false;
        var templates = arena.transform.Find("06_PrivateEnemyTemplates"); if (templates == null) return;
        foreach (var link in templates.GetComponentsInChildren<ColiseumEnemyLink2D>(true))
        {
            var animator = link.mainSprite != null ? link.mainSprite.GetComponent<Animator>() : null;
            if (animator == null) animator = link.GetComponentInChildren<Animator>(true);
            text.AppendLine("\nTemplate: " + link.name);
            text.AppendLine("Controller: " + (animator != null ? AssetDatabase.GetAssetPath(animator.runtimeAnimatorController) : "NONE"));
            if (link.mainSprite != null) text.AppendLine("Initial sprite: " + AssetDatabase.GetAssetPath(link.mainSprite.sprite));
            int shared = 0;
            foreach (var sprite in BodySprites(animator))
                if (playerSprites.Contains(sprite)) { shared++; text.AppendLine("Shared with Player: " + AssetDatabase.GetAssetPath(sprite) + " :: " + sprite.name); }
            if (shared > 0) overlap = true;
        }
        foreach (var wave in templates.GetComponentsInChildren<SonicWave>(true))
        {
            text.AppendLine("\nPrivate wave: " + wave.name);
            var property = new SerializedObject(wave).FindProperty("frames");
            if (property == null || !property.isArray) continue;
            for (int i = 0; i < property.arraySize; i++)
            {
                var sprite = property.GetArrayElementAtIndex(i).objectReferenceValue as Sprite;
                if (sprite == null) continue;
                text.AppendLine("Frame " + i + ": " + AssetDatabase.GetAssetPath(sprite) + " :: " + sprite.name + " rect=" + sprite.rect);
                if (playerSprites.Contains(sprite)) { overlap = true; text.AppendLine("This wave frame is also used in Player animation."); }
            }
        }
        Directory.CreateDirectory("Temp/ColiseumAudit");
        File.WriteAllText("Temp/ColiseumAudit/VisualAssets.txt", text.ToString());
        if (overlap) EditorUtility.DisplayDialog("Coliseum Asset Check", "Some enemy animations or wave frames use exact sprites also used by Player. A report was saved to Temp/ColiseumAudit/VisualAssets.txt. This can explain a Player-looking enemy or projectile; the Tool does not guess replacement animations. The gates and layout repair still applies.", "OK");
    }
}
#endif
