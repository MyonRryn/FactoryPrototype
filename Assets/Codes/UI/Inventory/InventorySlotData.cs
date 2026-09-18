using System;
using UnityEngine;

[Serializable]
public class InventorySlotData
{
    [SerializeField] private ItemData item;
    [SerializeField, Min(0)] private int amount;

    public ItemData Item => item;
    public int Amount => amount;
    public bool IsEmpty => item == null || amount <= 0;

    public void Set(ItemData newItem, int newAmount)
    {
        item = newItem;
        amount = Mathf.Max(0, newAmount);

        if (amount <= 0)
        {
            item = null;
        }
    }

    public void AddAmount(int value)
    {
        amount = Mathf.Max(0, amount + value);

        if (amount <= 0)
        {
            item = null;
        }
    }

    public void Clear()
    {
        item = null;
        amount = 0;
    }
}
