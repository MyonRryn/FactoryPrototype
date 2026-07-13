using System;
using UnityEngine;

[Serializable]
public class InventorySlotData
{
    public ItemType itemType;
    public int amount;

    public bool IsEmpty => amount <= 0;

    public void Set(ItemType newItemType, int newAmount)
    {
        itemType = newItemType;
        amount = Mathf.Max(0, newAmount);
    }

    public void Clear()
    {
        amount = 0;
    }
}