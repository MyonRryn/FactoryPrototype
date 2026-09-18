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

        for (int i = 0; i < importedAssets.Length; i++)
        {
            if (!GameDataCompiler.IsSourceDataPath(importedAssets[i]))
            {
                continue;
            }

            queued = true;
            EditorApplication.delayCall += () =>
            {
                queued = false;
                GameDataCompiler.CompileAll();
            };

            return;
        }
    }
}
#endif
