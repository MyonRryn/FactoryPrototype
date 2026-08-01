using System;

[Serializable]
public class ItemJsonFile
{
    public int schemaVersion;
    public ItemJsonData[] items;
}

[Serializable]
public class ItemJsonData
{
    public string id;
    public string legacyType;
    public string name;
    public string category;
    public int maxStack = 200;
    public string iconId;
    public string worldSpriteId;
    public int tier;
    public string description;
}

[Serializable]
public class RecipeJsonFile
{
    public int schemaVersion;
    public RecipeJsonData[] recipes;
}

[Serializable]
public class RecipeJsonData
{
    public string id;
    public string name;
    public string[] machineId;
    public float duration = 1f;
    public RecipeItemJsonData[] inputs;
    public RecipeItemJsonData[] outputs;
    public int unlockTier;
    public bool disabled;
}

[Serializable]
public class RecipeItemJsonData
{
    public string itemId;
    public int amount = 1;
}

[Serializable]
public class BuildingJsonFile
{
    public int schemaVersion;
    public BuildingJsonData[] buildings;
}

[Serializable]
public class BuildingJsonData
{
    public string id;
    public string name;
    public string category;
    public int categoryOrder;
    public int displayOrder;
    public int quickSlot;
    public string prefabId;
    public string iconId;
    public int footprintWidth = 1;
    public int footprintHeight = 1;
    public bool requireResourceOnAnchor;
    public bool allowRotation = true;
    public RecipeItemJsonData[] costs;
    public string unlockResearchId;
    public int unlockTier;
    public string description;
    public bool disabled;
}

[Serializable]
public class ResearchJsonFile
{
    public int schemaVersion;
    public ResearchJsonData[] researches;
}

[Serializable]
public class ResearchJsonData
{
    public string id;
    public string name;
    public int tier = 1;
    public int displayOrder;
    public float rechargeSeconds;
    public RecipeItemJsonData[] requirements;
    public string[] unlockBuildingIds;
    public string[] unlockFeatureIds;
    public int unlockTier;
    public string iconId;
    public string description;
    public bool disabled;
}
