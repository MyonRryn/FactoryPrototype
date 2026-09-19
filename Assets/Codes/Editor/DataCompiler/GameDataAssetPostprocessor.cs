#if UNITY_EDITOR
using UnityEditor;

public class GameDataAssetPostprocessor : AssetPostprocessor
{
    private static bool queued;

    private static void OnPostprocessAllAssets(
        string[] importedAssets,
        string[] deletedAssets,
        string[] movedAssets,
        string[] movedFromAssetPaths
    )
    {
        if (queued)
        {
            return;
        }

        if (!ContainsSourceData(importedAssets) &&
            !ContainsSourceData(deletedAssets) &&
            !ContainsSourceData(movedAssets) &&
            !ContainsSourceData(movedFromAssetPaths))
        {
            return;
        }

        queued = true;
        EditorApplication.delayCall += () =>
        {
            queued = false;
            GameDataCompiler.CompileAll();
        };
    }

    private static bool ContainsSourceData(string[] assetPaths)
    {
        if (assetPaths == null)
        {
            return false;
        }

        for (int i = 0; i < assetPaths.Length; i++)
        {
            if (GameDataCompiler.IsSourceDataPath(assetPaths[i]))
            {
                return true;
            }
        }

        return false;
    }
}
#endif
