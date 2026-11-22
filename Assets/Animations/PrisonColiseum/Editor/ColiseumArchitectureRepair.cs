#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

public static class ColiseumArchitectureRepair
{
    public static bool Apply(PrisonColiseum2D arena, Material material, int layer)
    {
        Sprite grate = Load("Coliseum_Portcullis.png");
        Sprite frame = Load("Coliseum_Gate_Frame.png");
        Sprite balcony = Load("Coliseum_Balcony.png");
        Sprite white = Load("ColiseumWhite.png");
        if (grate == null || frame == null || balcony == null || white == null)
        { EditorUtility.DisplayDialog("Coliseum Architecture", "Copy the three new Art PNGs and their .meta files, then wait for import. Keep the existing generated ColiseumWhite asset.", "OK"); return false; }
        // Ignore transparent padding when aligning a standing surface.
        grate = Crop(grate, "PortcullisVisible", new Rect(13, 20, 964, 1551), new Vector2(992, 1586));
        frame = Crop(frame, "GateFrameVisible", new Rect(13, 14, 1060, 1434), new Vector2(1086, 1448));
        balcony = Crop(balcony, "BalconyVisible", new Rect(32, 64, 2107, 577), new Vector2(2172, 724));
        if (arena.leftGateVisual != null) arena.leftGateVisual.gameObject.SetActive(false);
        if (arena.rightGateVisual != null) arena.rightGateVisual.gameObject.SetActive(false);
        arena.leftAnimatedGate = Gate(arena, arena.leftGate, grate, frame, white, material, layer);
        arena.rightAnimatedGate = Gate(arena, arena.rightGate, grate, frame, white, material, layer);
        var root = arena.transform.Find("04_JailerBalcony");
        if (root != null)
        {
            foreach (Transform child in root)
                if (child.name == "Balcony" || child.name == "BalconyFascia" || child.name == "BalconyRail" || child.name == "BalconyHandrail" || child.name == "JailerEscapeDoor") child.gameObject.SetActive(false);
            float height = 22f * balcony.bounds.size.y / balcony.bounds.size.x;
            Draw(root, "SupportedBalconyArt", balcony, new Vector3(50f, 9.35f - height * .5f), new Vector2(22f, height), material, layer, -18);
            // Match the actual bottom of the jailer sprite to the top walking edge.
            if (arena.jailer != null)
            {
                Vector3 p = arena.jailer.localPosition; p.x = 50f; p.y = 11.35f; arena.jailer.localPosition = p;
            }
            Draw(root, "EscapeDoorFrameArt", frame, new Vector3(59f, 11.60f), new Vector2(3.4f, 4.5f), material, layer, -17);
            if (arena.jailerEscape != null)
            { Vector3 p = arena.jailerEscape.localPosition; p.x = 59f; p.y = 11.35f; arena.jailerEscape.localPosition = p; }
        }
        var doors = arena.transform.Find("11_Doors");
        if (doors != null)
        {
            var arrival = doors.Find("ArrivalDoor"); if (arrival != null) arrival.gameObject.SetActive(false);
            var exit = doors.Find("ExitDoor"); if (exit != null) exit.gameObject.SetActive(false);
            Draw(doors, "ArrivalFrameArt", frame, new Vector3(3f, 3.4f), new Vector2(4.8f, 6.8f), material, layer, 8);
            Draw(doors, "ExitFrameArt", frame, new Vector3(97f, 3.4f), new Vector2(4.8f, 6.8f), material, layer, 8);
            // Decorative grilles are independent of the interactive door script.
            Draw(doors, "ArrivalGrateArt", grate, new Vector3(3f, 2.9f), new Vector2(2.9f, 5.4f), material, layer, 7);
            Draw(doors, "ExitGrateArt", grate, new Vector3(97f, 2.9f), new Vector2(2.9f, 5.4f), material, layer, 7);
            var hint = doors.Find("ExitInteraction/ExitDoorHint");
            if (hint != null) { Vector3 p = hint.localPosition; p.y = 5.25f; hint.localPosition = p; }
        }
        // The enemies have no jump AI: use a single uninterrupted ground route.
        var structures = arena.transform.Find("03_PlatformsAndGates");
        if (structures != null)
            foreach (string name in new[] { "LeftLowerPlatform", "RightLowerPlatform", "CentreUpperPlatform" })
            { var platform = structures.Find(name); if (platform != null) platform.gameObject.SetActive(false); }
        if (arena.lanes != null)
            foreach (var lane in arena.lanes)
                if (lane.left != null && lane.left.name == "GroundLeftSpawn")
                {
                    arena.lanes = new[] { lane };
                    // The widened gates occupy x=12.5..19.5 and 80.5..87.5.
                    // Keep body artwork and capsule on the interior side.
                    var leftPosition = lane.left.localPosition; leftPosition.x = 24f; lane.left.localPosition = leftPosition;
                    if (lane.right != null) { var rightPosition = lane.right.localPosition; rightPosition.x = 76f; lane.right.localPosition = rightPosition; }
                    break;
                }
        arena.roomView = arena.GetComponent<ColiseumRoomCamera2D>();
        return true;
    }
    private static ColiseumGate2D Gate(PrisonColiseum2D arena, Collider2D collider, Sprite grate, Sprite frame, Sprite white, Material material, int layer)
    {
        if (collider == null) return null;
        var root = Child(collider.transform, "AnimatedGateAssembly"); root.localPosition = new Vector3(0f, -7f);
        var controller = root.GetComponent<ColiseumGate2D>(); if (controller == null) controller = Undo.AddComponent<ColiseumGate2D>(root.gameObject);
        controller.blocker = collider; controller.sounds = arena.sounds;
        controller.closedLocalPosition = new Vector3(0f, 8.65f); controller.liftDistance = 18f; controller.cameraSize = 10.4f;
        controller.closeSeconds = .95f; controller.openSeconds = 1.1f;
        Draw(root, "StoneFrame", frame, new Vector3(0f, 9f), new Vector2(6.4f, 18f), material, layer, 46);
        var shutter = Draw(root, "SlidingPortcullis", grate, controller.closedLocalPosition, new Vector2(4.5f, 16.7f), material, layer, 44);
        // A roof occluder replaces the previous SpriteMask: a masked grate could
        // disappear entirely with a camera/renderer that doesn't draw sprite masks.
        shutter.GetComponent<SpriteRenderer>().maskInteraction = SpriteMaskInteraction.None;
        controller.shutter = shutter;
        var oldMask = root.Find("OpeningMask"); if (oldMask != null) oldMask.gameObject.SetActive(false);
        var roof = Draw(root, "CeilingRecess", white, new Vector3(0f, 30f), new Vector2(6.6f, 25f), material, layer, 45);
        roof.GetComponent<SpriteRenderer>().color = new Color(.04f, .042f, .052f);
        controller.cameraFocus = Child(root, "GateCameraFocus"); controller.cameraFocus.localPosition = new Vector3(0f, 9f);
        var box = collider as BoxCollider2D;
        if (box != null) { // Match the 6.4-unit artwork plus 0.3 per side, instead of a thin invisible line.
        box.size = new Vector2(7f, 18f); box.offset = new Vector2(0f, 2f); }
        controller.SetImmediate(false); EditorUtility.SetDirty(controller); return controller;
    }
    private static Transform Draw(Transform parent, string name, Sprite sprite, Vector3 position, Vector2 size, Material material, int layer, int order)
    {
        var t = Child(parent, name); t.localPosition = position; t.localRotation = Quaternion.identity;
        t.localScale = new Vector3(size.x / sprite.bounds.size.x, size.y / sprite.bounds.size.y, 1f);
        var r = t.GetComponent<SpriteRenderer>(); if (r == null) r = Undo.AddComponent<SpriteRenderer>(t.gameObject);
        r.sprite = sprite; r.drawMode = SpriteDrawMode.Simple; r.sharedMaterial = material;
        r.sortingLayerID = layer; r.sortingOrder = order; r.color = Color.white; r.enabled = true; t.gameObject.SetActive(true); return t;
    }
    private static Transform Child(Transform parent, string name)
    {
        var t = parent.Find(name); if (t != null) return t;
        var g = new GameObject(name); Undo.RegisterCreatedObjectUndo(g, "Create coliseum architecture"); g.transform.SetParent(parent, false); return g.transform;
    }
    private static Sprite Load(string file)
    {
        foreach (string guid in AssetDatabase.FindAssets(Path.GetFileNameWithoutExtension(file), new[] { "Assets" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid); if (Path.GetFileName(path) != file) continue;
            var ti = AssetImporter.GetAtPath(path) as TextureImporter; if (ti == null) continue;
            ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single; ti.mipmapEnabled = false;
            var settings = new TextureImporterSettings(); ti.ReadTextureSettings(settings); settings.spriteMeshType = SpriteMeshType.FullRect; ti.SetTextureSettings(settings); ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        return null;
    }
    private static Sprite Crop(Sprite source, string name, Rect rect, Vector2 original)
    {
        string folder = "Assets/PrisonColiseumGenerated";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets", "PrisonColiseumGenerated");
        string path = folder + "/" + name + ".asset";
        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path); if (sprite != null) return sprite;
        var texture = source.texture; float x = texture.width / original.x, y = texture.height / original.y;
        sprite = Sprite.Create(texture, new Rect(rect.x * x, rect.y * y, rect.width * x, rect.height * y), new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect);
        sprite.name = name; AssetDatabase.CreateAsset(sprite, path); return sprite;
    }
}
#endif
