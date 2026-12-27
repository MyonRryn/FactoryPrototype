using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Resolve the actual imported sprite sub-assets (including Aseprite) during
// import and before a player build. Original artwork stays in its folders.
[InitializeOnLoad]
public sealed class MoteSurfaceArtCompiler : AssetPostprocessor, IPreprocessBuildWithReport
{
    private const string CatalogPath = "Assets/Resources/MOTE/SurfaceArt.asset";
    private const string Decorations = "Assets/Aseprite/Decorations/";
    private const string Ground = "Assets/Arts/Sprites/Tiles/background_grass.png";
    static MoteSurfaceArtCompiler() => EditorApplication.delayCall += CompileIfIdle;
    public int callbackOrder => 0;

    private static void CompileIfIdle()
    {
        if (!EditorApplication.isPlayingOrWillChangePlaymode && !EditorApplication.isCompiling)
            Compile();
    }

    private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        foreach (string path in imported)
        {
            if (path == Ground || path.StartsWith(Decorations))
            {
                EditorApplication.delayCall += CompileIfIdle;
                break;
            }
        }
    }

    [MenuItem("MOTE/관리자/지상 에셋 연결")]
    private static void CompileMenu() => Compile();

    private static bool Compile()
    {
        var ground = MoteSurfaceArt.FindSprite(Ground, "background_grass_0");
        var tree = MoteSurfaceArt.FindSprite(Decorations + "vegetation_Tree.aseprite", "vegetation_Tree");
        var stump = MoteSurfaceArt.FindSprite(Decorations + "vegetation_TreeStump.aseprite", "vegetation_TreeStump");
        var bush = MoteSurfaceArt.FindSprite(Decorations + "vegetation_Bush.aseprite", "vegetation_Bush");
        var grass = MoteSurfaceArt.FindSprite(Decorations + "vegetation_Grass.aseprite", "vegetation_Grass");
        if (ground == null || tree == null || bush == null || grass == null) return false;
        var catalog = AssetDatabase.LoadAssetAtPath<MoteSurfaceArt>(CatalogPath);
        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<MoteSurfaceArt>();
            AssetDatabase.CreateAsset(catalog, CatalogPath);
        }
        if (catalog.grassGround != ground || catalog.tree != tree || catalog.treeStump != stump ||
            catalog.bush != bush || catalog.grass != grass)
        {
            catalog.grassGround = ground;
            catalog.tree = tree;
            catalog.treeStump = stump;
            catalog.bush = bush;
            catalog.grass = grass;
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
        }
        return catalog.IsReady;
    }

    public void OnPreprocessBuild(BuildReport report)
    {
        if (!Compile()) throw new BuildFailedException("MOTE 지상 에셋을 연결할 수 없어. Aseprite 임포트를 확인해.");
    }
}
