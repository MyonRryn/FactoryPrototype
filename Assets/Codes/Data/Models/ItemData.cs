using UnityEngine;

[CreateAssetMenu(fileName = "NewItem", menuName = "Factory Game/Item")]
public class ItemData : ScriptableObject
{
    [Header("Identity")]
    public string itemId;
    public string itemName;

    [Header("Visual")]
    public Sprite icon;
    public Sprite worldSprite;

    [Header("Data")]
    public ItemCategory category;
    public int tier;
    [Min(1)] public int maxStack = 999;

    [TextArea]
    public string description;

    public string ItemId => itemId;
    public string DisplayName => string.IsNullOrWhiteSpace(itemName)
        ? (!string.IsNullOrWhiteSpace(itemId) ? itemId : name)
        : itemName;
    public string ItemName => itemName;
    public Sprite Icon => icon;
    public Sprite WorldSprite => worldSprite != null ? worldSprite : icon;
    public ItemCategory Category => category;
    public int Tier => tier;
    public int MaxStack => Mathf.Max(1, maxStack);
    public string Description => description;

#if UNITY_EDITOR
    public void ApplyCompiledData(
        string compiledItemId,
        string compiledItemName,
        ItemCategory compiledCategory,
        int compiledMaxStack,
        Sprite compiledIcon,
        Sprite compiledWorldSprite,
        int compiledTier,
        string compiledDescription
    )
    {
        itemId = compiledItemId == null ? string.Empty : compiledItemId.Trim();
        itemName = compiledItemName == null ? string.Empty : compiledItemName.Trim();
        category = compiledCategory;
        maxStack = Mathf.Max(1, compiledMaxStack);
        icon = compiledIcon;
        worldSprite = compiledWorldSprite != null ? compiledWorldSprite : compiledIcon;
        tier = Mathf.Max(0, compiledTier);
        description = compiledDescription ?? string.Empty;
    }
#endif
}

public enum ItemCategory
{
    Ore = 0,
    Ingot = 1,
    Part = 2,
    Alien = 3,
    Natural = 4
}

