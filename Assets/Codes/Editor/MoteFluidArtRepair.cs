#if UNITY_EDITOR
using System;
using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

// Rebind only broken fluid artwork references after a PNG has been replaced.
// No texture pixels are modified; valid, intentionally assigned sprites are preserved.
public sealed class MoteFluidArtRepair : AssetPostprocessor
{
    private const string ArtFolder = "Assets/Arts/Sprites/Buildings/";
    private const string AsepriteFolder = "Assets/Aseprite/Buildings/";
    private const string PrefabFolder = "Assets/Prefabs/Buildings/";
    private const string DataFolder = "Assets/Codes/Data/Generated/Buildings/";
    private static bool queued, repairing;

    [InitializeOnLoadMethod]
    private static void Initialize()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredEditMode) QueueRepair();
        };
        QueueRepair();
    }

    private static void OnPostprocessAllAssets(string[] imported, string[] deleted,
        string[] moved, string[] movedFrom)
    {
        if (repairing) return;
        if (imported.Concat(deleted).Concat(moved).Concat(movedFrom).Any(IsFluidArt))
            QueueRepair();
    }

    private static bool IsFluidArt(string path)
    {
        bool inArtFolder = path.StartsWith(ArtFolder, StringComparison.OrdinalIgnoreCase);
        bool inAsepriteFolder = path.StartsWith(AsepriteFolder, StringComparison.OrdinalIgnoreCase);
        if ((!inArtFolder && !inAsepriteFolder) ||
            !path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) return false;
        string name = System.IO.Path.GetFileNameWithoutExtension(path);
        if (name.StartsWith("building_", StringComparison.OrdinalIgnoreCase))
            name = name.Substring("building_".Length);
        if (IsPipeInteriorName(name)) return true;
        if (!inArtFolder) return false;
        return name.Equals("PipeLinear", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("PipeBend", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("PipeTline", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("PipeCross", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("PipeValve", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("Pumpmk1", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("FluidTank", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("CoalGenerator", StringComparison.OrdinalIgnoreCase) ||
               name.Equals("CoalGeneratorTurnedOn", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsPipeInteriorName(string name)
        => name.Equals("PipeLinearInside", StringComparison.OrdinalIgnoreCase) ||
           name.Equals("PipeBendInside", StringComparison.OrdinalIgnoreCase) ||
           name.Equals("PipeTlineInside", StringComparison.OrdinalIgnoreCase) ||
           name.Equals("PipeCrossInside", StringComparison.OrdinalIgnoreCase);

    private static void QueueRepair()
    {
        if (queued || repairing) return;
        queued = true;
        EditorApplication.delayCall += () =>
        {
            queued = false;
            if (!EditorApplication.isPlayingOrWillChangePlaymode) RepairAll();
        };
    }

    [MenuItem("MOTE/Repair Fluid Artwork")]
    public static void RepairAll()
    {
        if (repairing || EditorApplication.isPlayingOrWillChangePlaymode) return;
        repairing = true;
        try
        {
            var straight = LoadFrames("PipeLinear", 16, 16, 1);
            var corner = LoadFrames("PipeBend", 16, 16, 1);
            var tee = LoadFrames("PipeTline", 16, 16, 1);
            var cross = LoadFrames("PipeCross", 16, 16, 1);
            RepairPipe(straight.FirstOrDefault(), corner.FirstOrDefault(),
                tee.FirstOrDefault(), cross.FirstOrDefault(),
                LoadFrames("PipeLinearInside", 16, 16, 1).FirstOrDefault(),
                LoadFrames("PipeBendinside", 16, 16, 1).FirstOrDefault(),
                LoadFrames("PipeTlineInside", 16, 16, 1).FirstOrDefault(),
                LoadFrames("PipeCrossInside", 16, 16, 1).FirstOrDefault());

            var pump = LoadFrames("Pumpmk1", 32, 32, 4);
            var valve = LoadFrames("PipeValve", 16, 16, 1);
            var tank = LoadFrames("FluidTank", 32, 32, 1);
            var coal = LoadFrames("CoalGenerator", 64, 32, 1);
            var coalRunning = LoadFrames("CoalGeneratorTurnedOn", 64, 32, 4);
            RepairMachine("Pumpmk1", "pumpmk1", pump.FirstOrDefault(), pump);
            RepairMachine("PipeValve", "pipevalve", valve.FirstOrDefault(), valve);
            RepairMachine("FluidTank", "fluid_tank", tank.FirstOrDefault(), tank);
            RepairMachine("CoalGenerator", "coalgenerator", coal.FirstOrDefault(), coalRunning);
        }
        finally { repairing = false; }
    }

    private static Sprite[] ReadFrames(string path, int width, int height)
    {
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
            .Where(sprite => Mathf.Approximately(sprite.rect.width, width) &&
                             Mathf.Approximately(sprite.rect.height, height))
            .OrderByDescending(sprite => sprite.rect.y)
            .ThenBy(sprite => sprite.rect.x).ToArray();
    }

    private static Sprite[] LoadFrames(string name, int width, int height, int count)
    {
        string path = ArtFolder + "building_" + name + ".png";
        if (AssetImporter.GetAtPath(path) == null) path = ArtFolder + name + ".png";
        if (AssetImporter.GetAtPath(path) == null && IsPipeInteriorName(name))
            path = AsepriteFolder + name + ".png";
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return Array.Empty<Sprite>();

        var frames = ReadFrames(path, width, height);
        if (frames.Length == count && Mathf.Approximately(importer.spritePixelsToUnits, 16f))
            return frames;

        // Recover importer settings only for the known tile or 2x2 animation sheet dimensions.
        // A new layout is left untouched rather than guessing its sprite slicing.
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        int columns = count == 4 ? 2 : 1;
        int rows = count == 4 ? 2 : 1;
        if (texture == null || texture.width != width * columns || texture.height != height * rows)
        {
            Debug.LogWarning("[MOTE] Check the sprite size/slices for " + path);
            return frames;
        }

        importer.textureType = TextureImporterType.Sprite;
        importer.spritePixelsToUnits = 16;
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.textureCompression = TextureImporterCompression.Uncompressed;

        // A correctly sliced asset only needs its import settings restored.
        if (frames.Length == count)
        {
            importer.SaveAndReimport();
            return ReadFrames(path, width, height);
        }

        importer.spriteImportMode = count == 1 ? SpriteImportMode.Single : SpriteImportMode.Multiple;
        importer.SaveAndReimport();
        if (count == 4)
        {
            // Restore the original top-left, top-right, bottom-left, bottom-right layout.
            // Reuse the IDs of surviving slices whenever their rectangles match.
            importer = AssetImporter.GetAtPath(path) as TextureImporter;
            var factory = new SpriteDataProviderFactories();
            factory.Init();
            var provider = factory.GetSpriteEditorDataProviderFromObject(importer);
            if (provider == null) return Array.Empty<Sprite>();
            provider.InitSpriteEditorDataProvider();
            var previous = provider.GetSpriteRects() ?? Array.Empty<SpriteRect>();
            var rects = new SpriteRect[count];
            for (int i = 0; i < count; i++)
            {
                var rect = new Rect(i % columns * width, (rows - 1 - i / columns) * height, width, height);
                var existing = previous.FirstOrDefault(item => item.rect == rect);
                rects[i] = existing ?? new SpriteRect
                {
                    name = name + "_" + i,
                    spriteID = GUID.Generate(),
                    rect = rect,
                    alignment = SpriteAlignment.Center,
                    pivot = new Vector2(0.5f, 0.5f)
                };
            }
            provider.SetSpriteRects(rects);
            var ids = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
            if (ids != null)
                ids.SetNameFileIdPairs(rects.Select(item => new SpriteNameFileIdPair(item.name, item.spriteID)));
            provider.Apply();
            importer.SaveAndReimport();
        }
        return ReadFrames(path, width, height);
    }

    private static bool FillMissing(SerializedObject serialized, string field, Sprite sprite)
    {
        var property = serialized.FindProperty(field);
        if (property == null || property.objectReferenceValue != null || sprite == null) return false;
        property.objectReferenceValue = sprite;
        return true;
    }

    private static void RepairPipe(Sprite straight, Sprite corner, Sprite tee, Sprite cross,
        Sprite straightInside, Sprite cornerInside, Sprite teeInside, Sprite crossInside)
    {
        string path = PrefabFolder + "PipeMk1.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) return;
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var pipe = root.GetComponent<PipeBuilding>();
            if (pipe == null) return;
            var serialized = new SerializedObject(pipe);
            bool changed = FillMissing(serialized, "linear", straight);
            changed |= FillMissing(serialized, "bend", corner);
            changed |= FillMissing(serialized, "tee", tee);
            changed |= FillMissing(serialized, "cross", cross);
            changed |= FillMissing(serialized, "linearInside", straightInside);
            changed |= FillMissing(serialized, "bendInside", cornerInside);
            changed |= FillMissing(serialized, "teeInside", teeInside);
            changed |= FillMissing(serialized, "crossInside", crossInside);
            if (changed) serialized.ApplyModifiedPropertiesWithoutUndo();
            var renderer = root.GetComponent<SpriteRenderer>();
            if (renderer != null && renderer.sprite == null && straight != null)
            {
                renderer.sprite = straight;
                changed = true;
            }
            if (changed)
            {
                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log("[MOTE] Restored fluid artwork: " + path);
            }
            RepairIcon("pipemk1", renderer != null ? renderer.sprite : straight);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    private static void RepairMachine(string prefabName, string recipeId, Sprite idle, Sprite[] frames)
    {
        string path = PrefabFolder + prefabName + ".prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) return;
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var machine = root.GetComponent<FluidMachine>();
            if (machine == null) return;
            bool changed = false;
            var renderer = root.GetComponent<SpriteRenderer>();
            if (renderer != null && renderer.sprite == null && idle != null)
            {
                renderer.sprite = idle;
                changed = true;
            }
            var serialized = new SerializedObject(machine);
            var property = serialized.FindProperty("frames");
            if (property != null && frames.Length > 0)
            {
                bool framesChanged = false;
                if (property.arraySize == 0)
                {
                    property.arraySize = frames.Length;
                    framesChanged = true;
                }
                for (int i = 0; i < Mathf.Min(property.arraySize, frames.Length); i++)
                {
                    var element = property.GetArrayElementAtIndex(i);
                    if (element.objectReferenceValue != null) continue;
                    element.objectReferenceValue = frames[i];
                    framesChanged = true;
                }
                if (framesChanged)
                {
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                    changed = true;
                }
            }
            if (changed)
            {
                PrefabUtility.SaveAsPrefabAsset(root, path);
                Debug.Log("[MOTE] Restored fluid artwork: " + path);
            }
            RepairIcon(recipeId, renderer != null ? renderer.sprite : idle);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    private static void RepairIcon(string id, Sprite sprite)
    {
        if (sprite == null) return;
        var data = AssetDatabase.LoadAssetAtPath<BuildingData>(DataFolder + id + ".asset");
        if (data == null) return;
        var serialized = new SerializedObject(data);
        if (!FillMissing(serialized, "icon", sprite)) return;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(data);
        AssetDatabase.SaveAssetIfDirty(data);
    }
}
#endif

