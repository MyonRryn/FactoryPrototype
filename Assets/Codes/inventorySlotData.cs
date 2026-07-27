using System;
using UnityEngine;

[Serializable]
public class InventorySlotData
{
    [SerializeField] private ItemType itemType;
    [SerializeField, Min(0)] private int amount;

    public ItemType ItemType => itemType;
    public int Amount => amount;
    public bool IsEmpty => amount <= 0;

    public void Set(ItemType newItemType, int newAmount)
    {
        itemType = newItemType;
        amount = Mathf.Max(0, newAmount);
    }

    public void AddAmount(int value)
    {
        amount = Mathf.Max(0, amount + value);
    }

    public void Clear()
    {
        amount = 0;
    }
}