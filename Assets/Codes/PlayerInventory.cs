using System.Collections.Generic;
using UnityEngine;

public class PlayerInventory : MonoBehaviour
{
    [SerializeField] private FloatingItemIconSpawner floatingItemIconSpawner; 

    private Dictionary<ItemType, int> items = new Dictionary<ItemType, int>();

    public void AddItem(ItemType itemType, int amount)
    {

        if (amount <= 0)
        {
            return;
        }

        if (!items.ContainsKey(itemType))
        {
            items[itemType] = 0;
        }

        items[itemType] += amount;

        Debug.Log(itemType + " +" + amount + " / 현재 보유: " + items[itemType]);
        
        if (floatingItemIconSpawner != null && amount > 0)
        {
            floatingItemIconSpawner.Spawn(itemType);
        }
    }

    public bool HasItem(ItemType itemType, int amount)
    {
        return GetItemCount(itemType) >= amount;
    }

    public bool RemoveItem(ItemType itemType, int amount)
    {
        if (amount <= 0)
        {
            return true;
        }

        if (!HasItem(itemType, amount))
        {
            Debug.Log("아이템 부족: " + itemType + " " + amount + "개 필요");
            return false;
        }

        items[itemType] -= amount;

        Debug.Log(itemType + " -" + amount + " / 현재 보유: " + items[itemType]);

        return true;
    }

    public int GetItemCount(ItemType itemType)
    {
        if (!items.ContainsKey(itemType))
        {
            return 0;
        }

        return items[itemType];
    }

    public void PrintInventory()
    {
        Debug.Log("=== 인벤토리 ===");

        if (items.Count == 0)
        {
            Debug.Log("비어 있음");
            return;
        }

        foreach (KeyValuePair<ItemType, int> item in items)
        {
            Debug.Log(item.Key + ": " + item.Value);
        }
    }
}