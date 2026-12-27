#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public static class GameDataCompiler
{
    private const int SupportedItemSchemaVersion = 1;
    private const int SupportedBuildingSchemaVersion = 1;
    private const int SupportedResearchSchemaVersion = 1;
    private const string ItemCatalogPath = "Assets/Resources/MOTE/ItemCatalog.asset";
    private const string RecipeCatalogPath = "Assets/Resources/MOTE/RecipeCatalog.asset";
    private const string BuildingCatalogPath = "Assets/Resources/MOTE/BuildingCatalog.asset";
    private const string ResearchCatalogPath = "Assets/Resources/MOTE/ResearchCatalog.asset";

    private static bool isCompiling;

    [MenuItem("MOTE/Data/Compile All")]
    public static void CompileAll()
    {
        if (isCompiling)
        {
            return;
        }

        try
        {
            isCompiling = true;

            string itemsPath = FindSourceJson("items.json");
            string recipesFolder = FindSourceFolder("recipes", false);
            string buildingsPath = FindSourceJson("buildings.json", false);
            string researchPath = FindSourceJson("research.json", false);

            List<ItemData> items = CompileItemsInternal(itemsPath);

            if (items == null)
            {
                return;
            }

            MigrateExistingRecipeItemReferences(items);

            if (!string.IsNullOrEmpty(recipesFolder))
            {
                CompileRecipesInternal(recipesFolder, items);
            }

            if (!string.IsNullOrEmpty(buildingsPath))
            {
                CompileBuildingsInternal(buildingsPath, items);
            }

            if (!string.IsNullOrEmpty(researchPath))
            {
                CompileResearchInternal(researchPath, items);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[MOTE Data Compiler] 완료: 아이템 {items.Count}개" +
                (string.IsNullOrEmpty(recipesFolder) ? string.Empty : ", 레시피 포함") +
                (string.IsNullOrEmpty(buildingsPath) ? string.Empty : ", 건물 포함") +
                (string.IsNullOrEmpty(researchPath) ? string.Empty : ", 연구 포함"));
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
        finally
        {
            isCompiling = false;
        }
    }

    [MenuItem("MOTE/Data/Compile Items")]
    public static void CompileItems()
    {
        if (isCompiling)
        {
            return;
        }

        try
        {
            isCompiling = true;
            string itemsPath = FindSourceJson("items.json");
            List<ItemData> items = CompileItemsInternal(itemsPath);

            if (items != null)
            {
                MigrateExistingRecipeItemReferences(items);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }
        finally
        {
            isCompiling = false;
        }
    }

    [MenuItem("MOTE/Data/Compile Recipes")]
    public static void CompileRecipes()
    {
        if (isCompiling)
        {
            return;
        }

        try
        {
            isCompiling = true;
            string recipesFolder = FindSourceFolder("recipes");
            List<ItemData> items = LoadCompiledItems();

            if (items.Count == 0)
            {
                Debug.LogError("[MOTE Data Compiler] 컴파일된 아이템이 없어. 먼저 Compile Items를 실행해.");
                return;
            }

            CompileRecipesInternal(recipesFolder, items);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }
        finally
        {
            isCompiling = false;
        }
    }


    [MenuItem("MOTE/Data/Compile Buildings")]
    public static void CompileBuildings()
    {
        if (isCompiling)
        {
            return;
        }

        try
        {
            isCompiling = true;
            string buildingsPath = FindSourceJson("buildings.json");
            List<ItemData> items = LoadCompiledItems();

            if (items.Count == 0)
            {
                Debug.LogError("[MOTE Data Compiler] 컴파일된 아이템이 없어. 먼저 Compile Items를 실행해.");
                return;
            }

            CompileBuildingsInternal(buildingsPath, items);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }
        finally
        {
            isCompiling = false;
        }
    }

    [MenuItem("MOTE/Data/Compile Research")]
    public static void CompileResearch()
    {
        if (isCompiling)
        {
            return;
        }

        try
        {
            isCompiling = true;
            string researchPath = FindSourceJson("research.json");
            List<ItemData> items = LoadCompiledItems();

            if (items.Count == 0)
            {
                Debug.LogError("[MOTE Data Compiler] 컴파일된 아이템이 없어. 먼저 Compile Items를 실행해.");
                return;
            }

            CompileResearchInternal(researchPath, items);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }
        finally
        {
            isCompiling = false;
        }
    }

    public static bool IsSourceDataPath(string assetPath)
    {
        if (string.IsNullOrEmpty(assetPath))
        {
            return false;
        }

        string normalizedPath = assetPath.Replace('\\', '/');
        string fileName = Path.GetFileName(normalizedPath);

        if (string.Equals(Path.GetExtension(normalizedPath), ".json", StringComparison.OrdinalIgnoreCase) &&
            IsInsideSourceFolder(normalizedPath, "recipes"))
        {
            return true;
        }

        return string.Equals(fileName, "items.json", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(fileName, "buildings.json", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(fileName, "research.json", StringComparison.OrdinalIgnoreCase);
    }

    private static List<ItemData> CompileItemsInternal(string sourcePath)
    {
        string json = File.ReadAllText(ToAbsolutePath(sourcePath));
        ItemJsonFile file = JsonUtility.FromJson<ItemJsonFile>(json);

        if (file == null || file.items == null)
        {
            Debug.LogError($"[Item Compiler] JSON을 읽지 못했어: {sourcePath}");
            return null;
        }

        if (file.schemaVersion != SupportedItemSchemaVersion)
        {
            Debug.LogError($"[Item Compiler] 지원하지 않는 schemaVersion이야: {file.schemaVersion}");
            return null;
        }

        string generatedFolder = GetGeneratedFolder(sourcePath, "Items");
        EnsureAssetFolder(generatedFolder);
        EnsureAssetFolder("Assets/Resources/MOTE");

        HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
        HashSet<string> expectedAssetPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        List<ItemData> compiledItems = new List<ItemData>();

        for (int i = 0; i < file.items.Length; i++)
        {
            ItemJsonData source = file.items[i];

            if (!ValidateItem(source, ids, i))
            {
                return null;
            }

            if (!TryParseCategory(source.category, out ItemCategory category))
            {
                Debug.LogError($"[Item Compiler] '{source.id}'의 category가 잘못됐어: {source.category}");
                return null;
            }

            Sprite icon = FindSprite(source.iconId);
            Sprite worldSprite = FindSprite(source.worldSpriteId);

            if (!string.IsNullOrWhiteSpace(source.iconId) && icon == null)
            {
                Debug.LogWarning($"[Item Compiler] '{source.id}'의 iconId Sprite를 찾지 못했어: {source.iconId}");
            }

            if (!string.IsNullOrWhiteSpace(source.worldSpriteId) && worldSprite == null)
            {
                Debug.LogWarning($"[Item Compiler] '{source.id}'의 worldSpriteId Sprite를 찾지 못했어: {source.worldSpriteId}");
            }

            string assetPath = $"{generatedFolder}/{SanitizeFileName(source.id)}.asset";
            expectedAssetPaths.Add(assetPath);

            ItemData item = AssetDatabase.LoadAssetAtPath<ItemData>(assetPath);

            if (item == null)
            {
                item = ScriptableObject.CreateInstance<ItemData>();
                AssetDatabase.CreateAsset(item, assetPath);
            }

            item.name = source.id;
            item.ApplyCompiledData(
                source.id.Trim(),
                string.IsNullOrWhiteSpace(source.name) ? source.id.Trim() : source.name.Trim(),
                category,
                Mathf.Max(1, source.maxStack),
                icon,
                worldSprite,
                Mathf.Max(0, source.tier),
                source.description ?? string.Empty
            );

            EditorUtility.SetDirty(item);
            compiledItems.Add(item);
        }

        DeleteStaleAssets<ItemData>(generatedFolder, expectedAssetPaths);
        compiledItems.Sort((a, b) => string.Compare(a.ItemId, b.ItemId, StringComparison.Ordinal));

        ItemCatalog catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(ItemCatalogPath);

        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<ItemCatalog>();
            AssetDatabase.CreateAsset(catalog, ItemCatalogPath);
        }

        catalog.SetItems(compiledItems);
        EditorUtility.SetDirty(catalog);

        Debug.Log($"[Item Compiler] {compiledItems.Count}개 아이템을 컴파일했어.");
        return compiledItems;
    }

    private static void CompileRecipesInternal(string sourceFolder, List<ItemData> items)
    {
        string absoluteFolder = ToAbsolutePath(sourceFolder);
        string[] recipeFiles = Directory.GetFiles(absoluteFolder, "*.json", SearchOption.AllDirectories);
        Array.Sort(recipeFiles, StringComparer.OrdinalIgnoreCase);

        if (recipeFiles.Length == 0)
        {
            Debug.LogError($"[Recipe Compiler] recipes 폴더에 JSON 파일이 없어: {sourceFolder}");
            return;
        }

        Dictionary<string, ItemData> itemsById = new Dictionary<string, ItemData>(StringComparer.Ordinal);

        for (int i = 0; i < items.Count; i++)
        {
            ItemData item = items[i];

            if (item != null && !string.IsNullOrWhiteSpace(item.ItemId))
            {
                itemsById[item.ItemId] = item;
            }
        }

        string generatedFolder = GetGeneratedFolder(sourceFolder, "Recipes");
        EnsureAssetFolder(generatedFolder);
        EnsureAssetFolder("Assets/Resources/MOTE");

        HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
        HashSet<string> expectedAssetPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        List<RecipeData> compiledRecipes = new List<RecipeData>();

        for (int i = 0; i < recipeFiles.Length; i++)
        {
            string absolutePath = recipeFiles[i];
            string sourcePath = ToAssetPath(absolutePath);
            string json = File.ReadAllText(absolutePath);
            RecipeJsonData source;

            try
            {
                source = JsonUtility.FromJson<RecipeJsonData>(json);
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Recipe Compiler] JSON 형식이 잘못됐어: {sourcePath}\n{exception.Message}");
                return;
            }

            if (source == null)
            {
                Debug.LogError($"[Recipe Compiler] JSON을 읽지 못했어: {sourcePath}");
                return;
            }

            if (source.disabled)
            {
                continue;
            }

            if (!ValidateRecipe(source, ids, sourcePath))
            {
                return;
            }

            if (!TryParseMachineTypes(source.machineId, out List<MachineType> machineTypes))
            {
                // Keep source recipes for planned machines without blocking the current catalog.
                // Do not silently reinterpret them as the existing Constructor or Refiner.
                if (IsDeferredMachineOnly(source.machineId))
                {
                    Debug.LogWarning($"[Recipe Compiler] 미구현 기계 전용 레시피 보류: {source.id}");
                    continue;
                }

                string machineIdText = source.machineId == null
                    ? "null"
                    : string.Join(", ", source.machineId);

                Debug.LogError(
                    $"[Recipe Compiler] '{source.id}'의 machineId 배열이 잘못됐어: [{machineIdText}] ({sourcePath})"
                );
                return;
            }

            if (!TryBuildItemAmounts(source.id, "inputs", source.inputs, itemsById, out List<ItemAmount> inputs) ||
                !TryBuildItemAmounts(source.id, "outputs", source.outputs, itemsById, out List<ItemAmount> outputs))
            {
                return;
            }

            string assetPath = $"{generatedFolder}/{SanitizeFileName(source.id)}.asset";
            expectedAssetPaths.Add(assetPath);

            RecipeData recipe = AssetDatabase.LoadAssetAtPath<RecipeData>(assetPath);

            if (recipe == null)
            {
                recipe = ScriptableObject.CreateInstance<RecipeData>();
                AssetDatabase.CreateAsset(recipe, assetPath);
            }

            recipe.name = source.id;
            recipe.ApplyCompiledData(
                source.id.Trim(),
                string.IsNullOrWhiteSpace(source.name) ? source.id.Trim() : source.name.Trim(),
                machineTypes,
                Mathf.Max(0.01f, source.duration),
                inputs,
                outputs,
                Mathf.Max(0, source.unlockTier),
                source.category,
                source.categoryOrder,
                source.displayOrder
            );

            EditorUtility.SetDirty(recipe);
            compiledRecipes.Add(recipe);
        }

        DeleteStaleAssets<RecipeData>(generatedFolder, expectedAssetPaths);
        compiledRecipes.Sort((a, b) => string.Compare(a.recipeId, b.recipeId, StringComparison.Ordinal));

        RecipeCatalog catalog = AssetDatabase.LoadAssetAtPath<RecipeCatalog>(RecipeCatalogPath);

        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<RecipeCatalog>();
            AssetDatabase.CreateAsset(catalog, RecipeCatalogPath);
        }

        catalog.SetRecipes(compiledRecipes);
        EditorUtility.SetDirty(catalog);

        Debug.Log($"[Recipe Compiler] {recipeFiles.Length}개 파일에서 {compiledRecipes.Count}개 레시피를 컴파일했어.");
    }

    private static void CompileBuildingsInternal(string sourcePath, List<ItemData> items)
    {
        string json = File.ReadAllText(ToAbsolutePath(sourcePath));
        BuildingJsonFile file = JsonUtility.FromJson<BuildingJsonFile>(json);

        if (file == null || file.buildings == null)
        {
            Debug.LogError($"[Building Compiler] JSON을 읽지 못했어: {sourcePath}");
            return;
        }

        if (file.schemaVersion != SupportedBuildingSchemaVersion)
        {
            Debug.LogError($"[Building Compiler] 지원하지 않는 schemaVersion이야: {file.schemaVersion}");
            return;
        }

        Dictionary<string, ItemData> itemsById = new Dictionary<string, ItemData>(StringComparer.Ordinal);

        for (int i = 0; i < items.Count; i++)
        {
            ItemData item = items[i];

            if (item != null && !string.IsNullOrWhiteSpace(item.ItemId))
            {
                itemsById[item.ItemId] = item;
            }
        }

        string generatedFolder = GetGeneratedFolder(sourcePath, "Buildings");
        EnsureAssetFolder(generatedFolder);
        EnsureAssetFolder("Assets/Resources/MOTE");

        HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
        HashSet<int> quickSlots = new HashSet<int>();
        HashSet<string> expectedAssetPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        List<BuildingData> compiledBuildings = new List<BuildingData>();

        for (int i = 0; i < file.buildings.Length; i++)
        {
            BuildingJsonData source = file.buildings[i];

            if (source == null || source.disabled)
            {
                continue;
            }

            if (!ValidateBuilding(source, ids, quickSlots, i))
            {
                return;
            }

            if (!TryBuildItemAmounts(source.id, "costs", source.costs, itemsById, out List<ItemAmount> costs))
            {
                return;
            }

            bool isPowerLine = string.Equals(
                source.id,
                "power_line",
                StringComparison.OrdinalIgnoreCase
            );

            GameObject prefab = FindPrefab(source.prefabId);

            if (prefab == null && !isPowerLine && source.id != BuildingPlacer.LadderBuildingId)
            {
                Debug.LogWarning($"[Building Compiler] '{source.id}'의 prefabId 프리팹을 찾지 못했어: {source.prefabId}");
            }

            Sprite icon = FindSprite(source.iconId);

            if (icon == null && prefab != null)
            {
                SpriteRenderer renderer = prefab.GetComponentInChildren<SpriteRenderer>(true);
                icon = renderer != null ? renderer.sprite : null;
            }

            if (!string.IsNullOrWhiteSpace(source.iconId) && icon == null)
            {
                Debug.LogWarning($"[Building Compiler] '{source.id}'의 iconId Sprite를 찾지 못했어: {source.iconId}");
            }

            string assetPath = $"{generatedFolder}/{SanitizeFileName(source.id)}.asset";
            expectedAssetPaths.Add(assetPath);

            BuildingData building = AssetDatabase.LoadAssetAtPath<BuildingData>(assetPath);

            if (building == null)
            {
                building = ScriptableObject.CreateInstance<BuildingData>();
                AssetDatabase.CreateAsset(building, assetPath);
            }

            building.name = source.id;
            building.ApplyCompiledData(
                source.id.Trim(),
                string.IsNullOrWhiteSpace(source.name) ? source.id.Trim() : source.name.Trim(),
                string.IsNullOrWhiteSpace(source.category) ? "기타" : source.category.Trim(),
                source.categoryOrder,
                source.displayOrder,
                source.quickSlot,
                prefab,
                icon,
                new Vector2Int(Mathf.Max(1, source.footprintWidth), Mathf.Max(1, source.footprintHeight)),
                source.requireResourceOnAnchor,
                source.allowRotation,
                costs,
                NullIfWhiteSpace(source.unlockResearchId),
                Mathf.Max(0, source.unlockTier),
                source.description ?? string.Empty
            );

            EditorUtility.SetDirty(building);
            compiledBuildings.Add(building);
        }

        DeleteStaleAssets<BuildingData>(generatedFolder, expectedAssetPaths);
        compiledBuildings.Sort((a, b) =>
        {
            int categoryOrderCompare = a.CategoryOrder.CompareTo(b.CategoryOrder);

            if (categoryOrderCompare != 0)
            {
                return categoryOrderCompare;
            }

            int categoryCompare = string.Compare(a.Category, b.Category, StringComparison.CurrentCulture);

            if (categoryCompare != 0)
            {
                return categoryCompare;
            }

            int orderCompare = a.DisplayOrder.CompareTo(b.DisplayOrder);
            return orderCompare != 0
                ? orderCompare
                : string.Compare(a.BuildingId, b.BuildingId, StringComparison.Ordinal);
        });

        BuildingCatalog catalog = AssetDatabase.LoadAssetAtPath<BuildingCatalog>(BuildingCatalogPath);

        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<BuildingCatalog>();
            AssetDatabase.CreateAsset(catalog, BuildingCatalogPath);
        }

        catalog.SetBuildings(compiledBuildings);
        EditorUtility.SetDirty(catalog);

        Debug.Log($"[Building Compiler] {compiledBuildings.Count}개 건물을 컴파일했어.");
    }

    private static void CompileResearchInternal(
        string sourcePath,
        List<ItemData> items
    )
    {
        string json = File.ReadAllText(ToAbsolutePath(sourcePath));
        ResearchJsonFile file = JsonUtility.FromJson<ResearchJsonFile>(json);

        if (file == null || file.researches == null)
        {
            Debug.LogError($"[Research Compiler] JSON을 읽지 못했어: {sourcePath}");
            return;
        }

        if (file.schemaVersion != SupportedResearchSchemaVersion)
        {
            Debug.LogError($"[Research Compiler] 지원하지 않는 schemaVersion이야: {file.schemaVersion}");
            return;
        }

        Dictionary<string, ItemData> itemsById =
            new Dictionary<string, ItemData>(StringComparer.Ordinal);

        for (int i = 0; i < items.Count; i++)
        {
            ItemData item = items[i];

            if (item != null && !string.IsNullOrWhiteSpace(item.ItemId))
            {
                itemsById[item.ItemId] = item;
            }
        }

        string generatedFolder = GetGeneratedFolder(sourcePath, "Research");
        EnsureAssetFolder(generatedFolder);
        EnsureAssetFolder("Assets/Resources/MOTE");

        HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
        HashSet<string> expectedAssetPaths =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        List<ResearchData> compiledResearches =
            new List<ResearchData>();

        for (int i = 0; i < file.researches.Length; i++)
        {
            ResearchJsonData source = file.researches[i];

            if (source == null || source.disabled)
            {
                continue;
            }

            if (!ValidateResearch(source, ids, i))
            {
                return;
            }

            if (!TryBuildItemAmounts(
                    source.id,
                    "requirements",
                    source.requirements,
                    itemsById,
                    out List<ItemAmount> requirements
                ))
            {
                return;
            }

            if (!TryBuildIdList(
                    source.id,
                    "unlockBuildingIds",
                    source.unlockBuildingIds,
                    out List<string> unlockBuildingIds
                ) ||
                !TryBuildIdList(
                    source.id,
                    "unlockFeatureIds",
                    source.unlockFeatureIds,
                    out List<string> unlockFeatureIds
                ))
            {
                return;
            }

            Sprite icon = FindSprite(source.iconId);

            if (!string.IsNullOrWhiteSpace(source.iconId) && icon == null)
            {
                Debug.LogWarning($"[Research Compiler] '{source.id}'의 iconId Sprite를 찾지 못했어: {source.iconId}");
            }

            string assetPath = $"{generatedFolder}/{SanitizeFileName(source.id)}.asset";
            expectedAssetPaths.Add(assetPath);

            ResearchData research =
                AssetDatabase.LoadAssetAtPath<ResearchData>(assetPath);

            if (research == null)
            {
                research = ScriptableObject.CreateInstance<ResearchData>();
                AssetDatabase.CreateAsset(research, assetPath);
            }

            research.name = source.id;
            research.ApplyCompiledData(
                source.id.Trim(),
                string.IsNullOrWhiteSpace(source.name)
                    ? source.id.Trim()
                    : source.name.Trim(),
                Mathf.Max(1, source.tier),
                source.displayOrder,
                Mathf.Max(0f, source.rechargeSeconds),
                requirements,
                unlockBuildingIds,
                unlockFeatureIds,
                Mathf.Max(0, source.unlockTier),
                icon,
                source.description ?? string.Empty
            );

            EditorUtility.SetDirty(research);
            compiledResearches.Add(research);
        }

        DeleteStaleAssets<ResearchData>(
            generatedFolder,
            expectedAssetPaths
        );

        compiledResearches.Sort((a, b) =>
        {
            int tierCompare = a.Tier.CompareTo(b.Tier);

            if (tierCompare != 0)
            {
                return tierCompare;
            }

            int orderCompare = a.DisplayOrder.CompareTo(b.DisplayOrder);
            return orderCompare != 0
                ? orderCompare
                : string.Compare(
                    a.ResearchId,
                    b.ResearchId,
                    StringComparison.Ordinal
                );
        });

        ResearchCatalog catalog =
            AssetDatabase.LoadAssetAtPath<ResearchCatalog>(
                ResearchCatalogPath
            );

        if (catalog == null)
        {
            catalog = ScriptableObject.CreateInstance<ResearchCatalog>();
            AssetDatabase.CreateAsset(catalog, ResearchCatalogPath);
        }

        catalog.SetResearches(compiledResearches);
        EditorUtility.SetDirty(catalog);

        Debug.Log($"[Research Compiler] {compiledResearches.Count}개 연구를 컴파일했어.");
    }

    private static bool ValidateResearch(
        ResearchJsonData source,
        HashSet<string> ids,
        int index
    )
    {
        if (source == null)
        {
            Debug.LogError($"[Research Compiler] researches[{index}]가 null이야.");
            return false;
        }

        if (string.IsNullOrWhiteSpace(source.id))
        {
            Debug.LogError($"[Research Compiler] researches[{index}]의 id가 비어 있어.");
            return false;
        }

        source.id = source.id.Trim();

        if (!IsValidId(source.id))
        {
            Debug.LogError($"[Research Compiler] 잘못된 research id야: {source.id}");
            return false;
        }

        if (!ids.Add(source.id))
        {
            Debug.LogError($"[Research Compiler] 중복된 research id야: {source.id}");
            return false;
        }

        if (source.tier <= 0)
        {
            Debug.LogError($"[Research Compiler] '{source.id}'의 tier는 1 이상이어야 해.");
            return false;
        }

        if (source.rechargeSeconds < 0f)
        {
            Debug.LogError($"[Research Compiler] '{source.id}'의 rechargeSeconds는 0 이상이어야 해.");
            return false;
        }

        if (source.requirements == null || source.requirements.Length == 0)
        {
            Debug.LogError($"[Research Compiler] '{source.id}'에는 필요 아이템이 하나 이상 있어야 해.");
            return false;
        }

        return true;
    }

    private static bool TryBuildIdList(
        string ownerId,
        string fieldName,
        string[] source,
        out List<string> result
    )
    {
        result = new List<string>();

        if (source == null)
        {
            return true;
        }

        HashSet<string> unique = new HashSet<string>(StringComparer.Ordinal);

        for (int i = 0; i < source.Length; i++)
        {
            string id = source[i] == null ? string.Empty : source[i].Trim();

            if (string.IsNullOrWhiteSpace(id) || !IsValidId(id))
            {
                Debug.LogError($"[Research Compiler] '{ownerId}'의 {fieldName}[{i}] id가 잘못됐어: {source[i]}");
                return false;
            }

            if (unique.Add(id))
            {
                result.Add(id);
            }
        }

        return true;
    }

    private static bool ValidateBuilding(
        BuildingJsonData source,
        HashSet<string> ids,
        HashSet<int> quickSlots,
        int index
    )
    {
        if (source == null)
        {
            Debug.LogError($"[Building Compiler] buildings[{index}]가 null이야.");
            return false;
        }

        if (string.IsNullOrWhiteSpace(source.id))
        {
            Debug.LogError($"[Building Compiler] buildings[{index}]의 id가 비어 있어.");
            return false;
        }

        source.id = source.id.Trim();

        if (!IsValidId(source.id))
        {
            Debug.LogError($"[Building Compiler] 잘못된 building id야: {source.id}");
            return false;
        }

        if (!ids.Add(source.id))
        {
            Debug.LogError($"[Building Compiler] 중복된 building id야: {source.id}");
            return false;
        }

        bool isPowerLine = string.Equals(
            source.id,
            "power_line",
            StringComparison.OrdinalIgnoreCase
        );

        if (string.IsNullOrWhiteSpace(source.prefabId) && !isPowerLine && source.id != BuildingPlacer.LadderBuildingId)
        {
            Debug.LogError($"[Building Compiler] '{source.id}'의 prefabId가 비어 있어.");
            return false;
        }

        if ((source.footprintWidth <= 0 || source.footprintHeight <= 0) &&
            !isPowerLine)
        {
            Debug.LogError($"[Building Compiler] '{source.id}'의 footprint 크기는 1 이상이어야 해.");
            return false;
        }

        if (source.quickSlot < 0 || source.quickSlot > 8)
        {
            Debug.LogError($"[Building Compiler] '{source.id}'의 quickSlot은 0~8이어야 해.");
            return false;
        }

        if (source.quickSlot > 0 && !quickSlots.Add(source.quickSlot))
        {
            Debug.LogError($"[Building Compiler] quickSlot {source.quickSlot}이 중복됐어: {source.id}");
            return false;
        }

        return true;
    }

    private static bool ValidateItem(ItemJsonData source, HashSet<string> ids, int index)
    {
        if (source == null)
        {
            Debug.LogError($"[Item Compiler] items[{index}]가 null이야.");
            return false;
        }

        if (string.IsNullOrWhiteSpace(source.id))
        {
            Debug.LogError($"[Item Compiler] items[{index}]의 id가 비어 있어.");
            return false;
        }

        source.id = source.id.Trim();

        if (!IsValidId(source.id))
        {
            Debug.LogError($"[Item Compiler] 잘못된 item id야: {source.id}. 영문 소문자, 숫자, 언더스코어만 사용해.");
            return false;
        }

        if (!ids.Add(source.id))
        {
            Debug.LogError($"[Item Compiler] 중복된 item id야: {source.id}");
            return false;
        }

        if (source.maxStack <= 0)
        {
            Debug.LogError($"[Item Compiler] '{source.id}'의 maxStack은 1 이상이어야 해.");
            return false;
        }

        return true;
    }

    private static bool ValidateRecipe(RecipeJsonData source, HashSet<string> ids, string sourcePath)
    {
        if (string.IsNullOrWhiteSpace(source.id))
        {
            Debug.LogError($"[Recipe Compiler] id가 비어 있어: {sourcePath}");
            return false;
        }

        source.id = source.id.Trim();

        if (!IsValidId(source.id))
        {
            Debug.LogError($"[Recipe Compiler] 잘못된 recipe id야: {source.id}");
            return false;
        }

        if (!ids.Add(source.id))
        {
            Debug.LogError($"[Recipe Compiler] 중복된 recipe id야: {source.id}");
            return false;
        }

        if (source.machineId == null || source.machineId.Length == 0)
        {
            Debug.LogError($"[Recipe Compiler] '{source.id}'의 machineId에는 기계를 하나 이상 넣어야 해.");
            return false;
        }

        if (source.duration <= 0f)
        {
            Debug.LogError($"[Recipe Compiler] '{source.id}'의 duration은 0보다 커야 해.");
            return false;
        }

        if (source.outputs == null || source.outputs.Length == 0)
        {
            Debug.LogError($"[Recipe Compiler] '{source.id}'에는 출력이 하나 이상 필요해.");
            return false;
        }

        return true;
    }

    private static bool TryBuildItemAmounts(
        string recipeId,
        string fieldName,
        RecipeItemJsonData[] source,
        Dictionary<string, ItemData> itemsById,
        out List<ItemAmount> result
    )
    {
        result = new List<ItemAmount>();

        if (source == null)
        {
            return true;
        }

        for (int i = 0; i < source.Length; i++)
        {
            RecipeItemJsonData entry = source[i];

            if (entry == null || string.IsNullOrWhiteSpace(entry.itemId))
            {
                Debug.LogError($"[Recipe Compiler] '{recipeId}'의 {fieldName}[{i}] itemId가 비어 있어.");
                return false;
            }

            if (entry.amount <= 0)
            {
                Debug.LogError($"[Recipe Compiler] '{recipeId}'의 {fieldName}[{i}] amount는 1 이상이어야 해.");
                return false;
            }

            string itemId = entry.itemId.Trim();

            if (!itemsById.TryGetValue(itemId, out ItemData item))
            {
                Debug.LogError($"[Recipe Compiler] '{recipeId}'가 존재하지 않는 아이템을 참조해: {itemId}");
                return false;
            }

            result.Add(new ItemAmount
            {
                item = item,
                amount = entry.amount
            });
        }

        return true;
    }

    private static bool TryParseCategory(string value, out ItemCategory category)
    {
        string normalized = NormalizeEnumToken(value);

        switch (normalized)
        {
            case "ore":
                category = ItemCategory.Ore;
                return true;

            case "ingot":
                category = ItemCategory.Ingot;
                return true;

            case "part":
            case "component":
                category = ItemCategory.Part;
                return true;

            case "alien":
                category = ItemCategory.Alien;
                return true;

            case "natural":
                category = ItemCategory.Natural;
                return true;

            default:
                category = default;
                return false;
        }
    }

    private static bool IsDeferredMachineOnly(string[] values)
    {
        if (values == null || values.Length == 0) return false;

        foreach (string value in values)
        {
            if (TryParseMachineType(value, out _)) return false;
            string normalized = NormalizeEnumToken(value).ToLowerInvariant();
            if (normalized != "beginningconstructor" &&
                normalized != "electricconstructor" &&
                normalized != "beginningsmelter")
                return false;
        }
        return true;
    }

    private static bool TryParseMachineTypes(
        string[] values,
        out List<MachineType> machineTypes
    )
    {
        machineTypes = new List<MachineType>();

        if (values == null || values.Length == 0)
        {
            return false;
        }

        for (int i = 0; i < values.Length; i++)
        {
            if (!TryParseMachineType(values[i], out MachineType machineType))
            {
                machineTypes.Clear();
                return false;
            }

            if (!machineTypes.Contains(machineType))
            {
                machineTypes.Add(machineType);
            }
        }

        return machineTypes.Count > 0;
    }

    private static bool TryParseMachineType(string value, out MachineType machineType)
    {
        string normalized = NormalizeEnumToken(value);

        if (normalized == "smelter")
        {
            normalized = "refiner";
        }

        return Enum.TryParse(normalized, true, out machineType);
    }

    private static string NormalizeEnumToken(string value)
    {
        return string.IsNullOrWhiteSpace(value)
            ? string.Empty
            : value.Trim().Replace("_", string.Empty).Replace("-", string.Empty);
    }

    private static GameObject FindPrefab(string prefabId)
    {
        if (string.IsNullOrWhiteSpace(prefabId))
        {
            return null;
        }

        string target = prefabId.Trim();
        string[] guids = AssetDatabase.FindAssets($"{target} t:Prefab");

        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);

            if (prefab != null &&
                (string.Equals(prefab.name, target, StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(Path.GetFileNameWithoutExtension(path), target, StringComparison.OrdinalIgnoreCase)))
            {
                return prefab;
            }
        }

        return null;
    }

    private static Sprite FindSprite(string spriteId)
    {
        if (string.IsNullOrWhiteSpace(spriteId))
        {
            return null;
        }

        string target = spriteId.Trim();
        if (target.StartsWith("Assets/", StringComparison.Ordinal))
        {
            string preferred = Path.GetFileNameWithoutExtension(target);
            Sprite first = null;
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(target))
            {
                if (!(asset is Sprite sprite)) continue;
                if (string.Equals(sprite.name, preferred, StringComparison.OrdinalIgnoreCase)) return sprite;
                if (first == null) first = sprite;
            }
            return first;
        }
        string[] guids = AssetDatabase.FindAssets($"{target} t:Sprite");

        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);

            for (int j = 0; j < assets.Length; j++)
            {
                Sprite sprite = assets[j] as Sprite;

                if (sprite != null && string.Equals(sprite.name, target, StringComparison.OrdinalIgnoreCase))
                {
                    return sprite;
                }
            }

            Sprite mainSprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            string fileName = Path.GetFileNameWithoutExtension(path);

            if (mainSprite != null &&
                (string.Equals(mainSprite.name, target, StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(fileName, target, StringComparison.OrdinalIgnoreCase)))
            {
                return mainSprite;
            }
        }

        return null;
    }

    private static void MigrateExistingRecipeItemReferences(List<ItemData> compiledItems)
    {
        if (compiledItems == null || compiledItems.Count == 0)
        {
            return;
        }

        Dictionary<string, ItemData> byId = new Dictionary<string, ItemData>(StringComparer.Ordinal);

        for (int i = 0; i < compiledItems.Count; i++)
        {
            ItemData item = compiledItems[i];

            if (item == null)
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(item.ItemId))
            {
                byId[item.ItemId] = item;
            }
        }

        string[] recipeGuids = AssetDatabase.FindAssets("t:RecipeData");
        int changedRecipeCount = 0;

        for (int i = 0; i < recipeGuids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(recipeGuids[i]);
            RecipeData recipe = AssetDatabase.LoadAssetAtPath<RecipeData>(path);

            if (recipe == null)
            {
                continue;
            }

            bool changed = MigrateItemAmountList(recipe.inputs, byId);
            changed |= MigrateItemAmountList(recipe.outputs, byId);

            if (changed)
            {
                EditorUtility.SetDirty(recipe);
                changedRecipeCount++;
            }
        }

        if (changedRecipeCount > 0)
        {
            Debug.Log($"[Item Compiler] 기존 RecipeData {changedRecipeCount}개의 아이템 참조를 새 ItemData로 연결했어.");
        }
    }

    private static bool MigrateItemAmountList(
        List<ItemAmount> itemAmounts,
        Dictionary<string, ItemData> byId
    )
    {
        if (itemAmounts == null)
        {
            return false;
        }

        bool changed = false;

        for (int i = 0; i < itemAmounts.Count; i++)
        {
            ItemAmount amount = itemAmounts[i];

            if (amount == null || amount.item == null)
            {
                continue;
            }

            ItemData current = amount.item;
            ItemData replacement = null;

            if (!string.IsNullOrWhiteSpace(current.ItemId))
            {
                byId.TryGetValue(current.ItemId, out replacement);
            }

            if (replacement != null && replacement != current)
            {
                amount.item = replacement;
                changed = true;
            }
        }

        return changed;
    }

    private static List<ItemData> LoadCompiledItems()
    {
        ItemCatalog catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(ItemCatalogPath);

        if (catalog == null || catalog.Items == null)
        {
            return new List<ItemData>();
        }

        return new List<ItemData>(catalog.Items);
    }

    private static string FindSourceFolder(string folderName, bool required = true)
    {
        string[] guids = AssetDatabase.FindAssets(folderName);
        List<string> matches = new List<string>();

        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]).Replace('\\', '/');

            if (!AssetDatabase.IsValidFolder(path) ||
                !string.Equals(Path.GetFileName(path), folderName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');

            if (parent != null &&
                string.Equals(Path.GetFileName(parent), "Source", StringComparison.OrdinalIgnoreCase))
            {
                matches.Add(path);
            }
        }

        matches.Sort(StringComparer.Ordinal);

        if (matches.Count == 0)
        {
            if (required)
            {
                throw new DirectoryNotFoundException($"Assets 안의 Source 폴더에서 {folderName} 폴더를 찾지 못했어.");
            }

            return null;
        }

        if (matches.Count > 1)
        {
            Debug.LogWarning($"[MOTE Data Compiler] {folderName} 폴더가 여러 개라 첫 번째 폴더를 사용해: {matches[0]}");
        }

        return matches[0];
    }

    private static bool IsInsideSourceFolder(string assetPath, string folderName)
    {
        string normalized = assetPath.Replace('\\', '/');
        string directory = Path.GetDirectoryName(normalized)?.Replace('\\', '/');

        while (!string.IsNullOrEmpty(directory))
        {
            if (string.Equals(Path.GetFileName(directory), folderName, StringComparison.OrdinalIgnoreCase))
            {
                string parent = Path.GetDirectoryName(directory)?.Replace('\\', '/');
                return parent != null &&
                       string.Equals(Path.GetFileName(parent), "Source", StringComparison.OrdinalIgnoreCase);
            }

            directory = Path.GetDirectoryName(directory)?.Replace('\\', '/');
        }

        return false;
    }

    private static string FindSourceJson(string fileName, bool required = true)
    {
        string[] guids = AssetDatabase.FindAssets(Path.GetFileNameWithoutExtension(fileName));
        List<string> matches = new List<string>();

        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);

            if (string.Equals(Path.GetFileName(path), fileName, StringComparison.OrdinalIgnoreCase))
            {
                matches.Add(path);
            }
        }

        matches.Sort(StringComparer.Ordinal);

        if (matches.Count == 0)
        {
            if (required)
            {
                throw new FileNotFoundException($"Assets 안에서 {fileName}을 찾지 못했어.");
            }

            return null;
        }

        if (matches.Count > 1)
        {
            Debug.LogWarning($"[MOTE Data Compiler] {fileName}이 여러 개라 첫 번째 파일을 사용해: {matches[0]}");
        }

        return matches[0];
    }

    private static string GetGeneratedFolder(string sourcePath, string subFolder)
    {
        string sourceFolder = Path.GetDirectoryName(sourcePath)?.Replace('\\', '/');
        string dataFolder = Path.GetDirectoryName(sourceFolder)?.Replace('\\', '/');
        return $"{dataFolder}/Generated/{subFolder}";
    }

    private static void EnsureAssetFolder(string folderPath)
    {
        string normalized = folderPath.Replace('\\', '/').TrimEnd('/');
        string[] parts = normalized.Split('/');
        string current = parts[0];

        for (int i = 1; i < parts.Length; i++)
        {
            string next = $"{current}/{parts[i]}";

            if (!AssetDatabase.IsValidFolder(next))
            {
                AssetDatabase.CreateFolder(current, parts[i]);
            }

            current = next;
        }
    }

    private static void DeleteStaleAssets<T>(string folder, HashSet<string> expectedPaths)
        where T : UnityEngine.Object
    {
        string[] guids = AssetDatabase.FindAssets($"t:{typeof(T).Name}", new[] { folder });

        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);

            if (!expectedPaths.Contains(path))
            {
                AssetDatabase.DeleteAsset(path);
            }
        }
    }

    private static bool IsValidId(string id)
    {
        for (int i = 0; i < id.Length; i++)
        {
            char c = id[i];

            if ((c >= 'a' && c <= 'z') ||
                (c >= '0' && c <= '9') ||
                c == '_')
            {
                continue;
            }

            return false;
        }

        return id.Length > 0;
    }

    private static string SanitizeFileName(string value)
    {
        foreach (char invalid in Path.GetInvalidFileNameChars())
        {
            value = value.Replace(invalid, '_');
        }

        return value;
    }

    private static string NullIfWhiteSpace(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim();
    }

    private static string ToAssetPath(string absolutePath)
    {
        string normalizedAbsolute = Path.GetFullPath(absolutePath).Replace('\\', '/');
        string normalizedAssets = Path.GetFullPath(Application.dataPath).Replace('\\', '/').TrimEnd('/');

        if (normalizedAbsolute.StartsWith(normalizedAssets + "/", StringComparison.OrdinalIgnoreCase))
        {
            return "Assets/" + normalizedAbsolute.Substring(normalizedAssets.Length + 1);
        }

        return normalizedAbsolute;
    }

    private static string ToAbsolutePath(string assetPath)
    {
        string projectRoot = Directory.GetParent(Application.dataPath)?.FullName;
        return Path.Combine(projectRoot ?? string.Empty, assetPath);
    }
}
#endif


