using UnityEngine;

// Generated in the editor from the user's existing source assets, so no
// Aseprite sprite file IDs or duplicate exported textures need to be guessed.
public sealed class MoteSurfaceArt : ScriptableObject
{
    public Sprite grassGround;
    public Sprite tree;
    public Sprite treeStump;
    public Sprite bush;
    public Sprite grass;
    public Sprite ladderDown;
    public Sprite ladderUp;
    public bool HasLadders => ladderDown != null && ladderUp != null;

    public bool IsReady => grassGround != null && tree != null && bush != null && grass != null;

    public static MoteSurfaceArt Load()
    {
        var art = Resources.Load<MoteSurfaceArt>("MOTE/SurfaceArt");
#if UNITY_EDITOR
        // Allows first Play immediately after importing a fresh checkout.
        if (art == null || !art.IsReady || !art.HasLadders)
        {
            art = CreateInstance<MoteSurfaceArt>();
            art.grassGround = FindSprite("Assets/Arts/Sprites/Tiles/background_grass.png", "background_grass_0");
            art.tree = FindSprite("Assets/Aseprite/Decorations/vegetation_Tree.aseprite", "vegetation_Tree");
            art.treeStump = FindSprite("Assets/Aseprite/Decorations/vegetation_TreeStump.aseprite", "vegetation_TreeStump");
            art.bush = FindSprite("Assets/Aseprite/Decorations/vegetation_Bush.aseprite", "vegetation_Bush");
            art.grass = FindSprite("Assets/Aseprite/Decorations/vegetation_Grass.aseprite", "vegetation_Grass");
            art.ladderDown = FindSprite("Assets/Arts/Sprites/Buildings/building_GoDown.png", "building_GoDown_0");
            art.ladderUp = FindSprite("Assets/Arts/Sprites/Buildings/building_GoUp.png", "building_GoUp_0");
        }
#endif
        return art;
    }

#if UNITY_EDITOR
    public static Sprite FindSprite(string path, string preferred)
    {
        Sprite first = null;
        foreach (var asset in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(path))
        {
            if (!(asset is Sprite sprite)) continue;
            if (sprite.name == preferred) return sprite;
            if (first == null) first = sprite;
        }
        return first;
    }
#endif
}

