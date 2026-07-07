using UnityEngine;

[CreateAssetMenu(fileName = "NewItem", menuName = "Factory Game/Item")]
public class ItemData : ScriptableObject
{
    [Header("Identity")]
    public ItemType itemType;
    public string itemId;
    public string itemName;

    [Header("Visual")]
    public Sprite icon;

    [Header("Data")]
    public ItemCategory category;
    public int tier = 0;
    public int maxStack = 999;

    [TextArea]
    public string description;

    public string DisplayName
    {
        get
        {
            if (!string.IsNullOrEmpty(itemName))
            {
                return itemName;
            }

            return itemType.ToString();
        }
    }
}

public enum ItemCategory
{
    Ore,     // 원석
    Ingot,  // 주괴
    Part,   // 부품
    Alien   // 외계
}
