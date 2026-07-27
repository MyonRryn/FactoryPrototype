using UnityEngine;

[CreateAssetMenu(fileName = "NewItem", menuName = "Factory Game/Item")]
public class ItemData : ScriptableObject
{
    [Header("Identity")]
    [SerializeField] private string itemId;
    [SerializeField] private string legacyType;
    [SerializeField] private string itemName;

    [Header("Visual")]
    [SerializeField] private Sprite icon;
    [SerializeField] private Sprite worldSprite;

    [Header("Data")]
    [SerializeField] private ItemCategory category;
    [SerializeField, Min(0)] private int tier;
    [SerializeField, Min(1)] private int maxStack = 200;

    [SerializeField, TextArea] private string description;

    public string ItemId => itemId;
    public string LegacyType => legacyType;
    public string DisplayName => !string.IsNullOrWhiteSpace(itemName)
        ? itemName
        : (!string.IsNullOrWhiteSpace(itemId) ? itemId : name);
    public Sprite Icon => icon;
    public Sprite WorldSprite => worldSprite != null ? worldSprite : icon;
    public ItemCategory Category => category;
    public int Tier => tier;
    public int MaxStack => Mathf.Max(1, maxStack);
    public string Description => description;

    public override string ToString()
    {
        return DisplayName;
    }

#if UNITY_EDITOR
    public void ApplyCompiledData(
        string newItemId,
        string newLegacyType,
        string newItemName,
        ItemCategory newCategory,
        int newMaxStack,
        Sprite newIcon,
        Sprite newWorldSprite,
        int newTier = 0,
        string newDescription = ""
    )
    {
        itemId = newItemId;
        legacyType = newLegacyType;
        itemName = newItemName;
        category = newCategory;
        maxStack = Mathf.Max(1, newMaxStack);
        icon = newIcon;
        worldSprite = newWorldSprite;
        tier = Mathf.Max(0, newTier);
        description = newDescription ?? string.Empty;
    }
#endif
}

public enum ItemCategory
{
    Ore = 0,
    Ingot = 1,
    Component = 2,
    Material = 3,
    Building = 4,
    Equipment = 5,
    Alien = 6
}
