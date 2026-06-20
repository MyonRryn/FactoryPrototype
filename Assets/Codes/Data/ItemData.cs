using UnityEngine;

[CreateAssetMenu(fileName = "NewItem", menuName = "Factory Game/Item")]
public class ItemData : ScriptableObject
{
    public string itemId;
    public string itemName;
    public Sprite icon;

    public ItemCategory category;
    public int tier = 0;
    public int maxStack = 999;

    [TextArea]
    public string description;
}

public enum ItemCategory
{
    Ore,     // 원석
    Ingot,  // 주괴
    Part,   // 부품
    Alien   // 외계
}