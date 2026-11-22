#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class PlayerDownStrikeInstaller
{
    [MenuItem("Tools/Player/Install Down Strike On Selected Player")]
    private static void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var player = Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<PlayerMovement>() : null;
        if (player == null || EditorUtility.IsPersistent(player)) { Message("Select the scene Player root in Hierarchy, outside Play Mode."); return; }
        var attack = player.GetComponent<PlayerAttack>();
        if (attack == null) { Message("PlayerAttack is missing."); return; }
        var so = new SerializedObject(attack); var reference = so.FindProperty("animator");
        var animator = reference != null ? reference.objectReferenceValue as Animator : null;
        var body = animator != null ? animator.GetComponent<SpriteRenderer>() : null;
        if (body == null) { Message("Assign the actual body Animator in PlayerAttack first."); return; }
        var files = Directory.GetFiles(Application.dataPath,"PlayerDownStrike_Atlas.png",SearchOption.AllDirectories);
        if (files.Length != 1) { Message("Copy the single Art/PlayerDownStrike_Atlas.png from the ZIP."); return; }
        const string folder = "Assets/PrisonColiseumGenerated";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets","PrisonColiseumGenerated");
        string texturePath = folder + "/PlayerDownStrikeTexture.asset";
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
        if (texture == null)
        {
            texture = new Texture2D(2,2,TextureFormat.RGBA32,false);
            if (!ImageConversion.LoadImage(texture,File.ReadAllBytes(files[0]),false)) { Object.DestroyImmediate(texture); Message("Cannot decode the atlas PNG."); return; }
            texture.filterMode = FilterMode.Bilinear; AssetDatabase.CreateAsset(texture,texturePath);
        }
        var frames = new Sprite[9];
        for (int i=0;i<9;i++)
        {
            string path=folder+"/PlayerDownStrike_"+i+".asset";
            frames[i]=AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (frames[i]!=null) continue;
            int x0=Mathf.RoundToInt(i%3*texture.width/3f), x1=Mathf.RoundToInt((i%3+1)*texture.width/3f);
            int y0=Mathf.RoundToInt((2-i/3)*texture.height/3f), y1=Mathf.RoundToInt((3-i/3)*texture.height/3f);
            frames[i]=Sprite.Create(texture,new Rect(x0,y0,x1-x0,y1-y0),new Vector2(.5f,.5f),100f,0,SpriteMeshType.FullRect);
            if (frames[i]==null) { Message("Cannot create frame "+i); return; }
            AssetDatabase.CreateAsset(frames[i],path);
        }
        Undo.RegisterFullObjectHierarchyUndo(player.gameObject,"Install downward strike");
        var pogo=player.GetComponent<PlayerDownStrike2D>(); if(pogo==null)pogo=Undo.AddComponent<PlayerDownStrike2D>(player.gameObject);
        pogo.body=body; pogo.frames=frames;
        pogo.enemyLayers=so.FindProperty("enemyLayers").intValue;
        pogo.damage=so.FindProperty("damage").intValue;
        pogo.frameWorldHeight=body.bounds.size.y/ .8f;
        var jump=new SerializedObject(player).FindProperty("jumpForce"); if(jump!=null)pogo.bounceSpeed=jump.floatValue;
        foreach(var clip in animator.runtimeAnimatorController.animationClips)
        {
            if(!clip.name.ToLowerInvariant().Contains("attack"))continue;
            foreach(var ev in AnimationUtility.GetAnimationEvents(clip))
                if(ev.objectReferenceParameter is AudioClip sound){pogo.strikeSound=sound;pogo.bounceSound=sound;break;}
            if(pogo.strikeSound!=null)break;
        }
        EditorUtility.SetDirty(pogo); EditorSceneManager.MarkSceneDirty(player.gameObject.scene);
        Message("Installed on selected scene Player. Jump then press S. Enemy contact causes one hit and upward bounce; floor landing does not bounce. Save Ctrl+S. Tune Frame World Height if needed; test in Play Mode. Ctrl+Z reverts installation.");
    }
    private static void Message(string text){EditorUtility.DisplayDialog("Player Down Strike",text,"OK");}
}
#endif
