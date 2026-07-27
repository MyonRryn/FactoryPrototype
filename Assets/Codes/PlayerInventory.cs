using System;
using System.Collections.Generic;
using UnityEngine;

public class PlayerInventory : MonoBehaviour
{
    [SerializeField]
    private FloatingItemIconSpawner floatingItemIconSpawner;

    private readonly Dictionary<ItemType, int> items =
        new Dictionary<ItemType, int>();

    public IReadOnlyDictionary<ItemType, int> Items => items;

    public event Action OnInventoryChanged;

    public void AddItem(ItemType itemType, int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        AddItemWithoutNotify(itemType, amount, true);
        OnInventoryChanged?.Invoke();
    }

    public void AddItems(IReadOnlyList<ItemAmount> itemAmounts)
    {
        Dictionary<ItemType, int> totals =
            AggregateItemAmounts(itemAmounts);

        if (totals.Count == 0)
        {
            return;
        }

        foreach (KeyValuePair<ItemType, int> item in totals)
        {
            AddItemWithoutNotify(item.Key, item.Value, true);
        }

        OnInventoryChanged?.Invoke();
    }

    public bool HasItem(ItemType itemType, int amount)
    {
        return GetItemCount(itemType) >= amount;
    }

    public bool HasItems(IReadOnlyList<ItemAmount> requirements)
    {
        Dictionary<ItemType, int> totals =
            AggregateItemAmounts(requirements);

        foreach (KeyValuePair<ItemType, int> item in totals)
        {
            if (!HasItem(item.Key, item.Value))
            {
                return false;
            }
        }

        return true;
    }

    public bool RemoveItem(ItemType itemType, int amount)
    {
        if (amount <= 0)
        {
            return true;
        }

        if (!HasItem(itemType, amount))
        {
            Debug.Log(
                "아이템 부족: " +
                itemType + " " + amount + "개 필요"
            );

            return false;
        }

        RemoveItemWithoutNotify(itemType, amount);
        OnInventoryChanged?.Invoke();
        return true;
    }

    public bool TryRemoveItems(
        IReadOnlyList<ItemAmount> requirements
    )
    {
        Dictionary<ItemType, int> totals =
            AggregateItemAmounts(requirements);

        if (!HasItemTotals(totals))
        {
            return false;
        }

        foreach (KeyValuePair<ItemType, int> item in totals)
        {
            RemoveItemWithoutNotify(item.Key, item.Value);
        }

        if (totals.Count > 0)
        {
            OnInventoryChanged?.Invoke();
        }

        return true;
    }

    /// <summary>
    /// 비용 제거와 결과 추가를 한 번의 변경으로 처리해.
    /// 작업대 수동 제작처럼 중간 상태가 보이면 안 되는 기능에 사용해.
    /// </summary>
    public bool TryExchangeItems(
        IReadOnlyList<ItemAmount> costs,
        IReadOnlyList<ItemAmount> gains
    )
    {
        Dictionary<ItemType, int> costTotals =
            AggregateItemAmounts(costs);

        if (!HasItemTotals(costTotals))
        {
            return false;
        }

        Dictionary<ItemType, int> gainTotals =
            AggregateItemAmounts(gains);

        foreach (KeyValuePair<ItemType, int> cost in costTotals)
        {
            RemoveItemWithoutNotify(cost.Key, cost.Value);
        }

        foreach (KeyValuePair<ItemType, int> gain in gainTotals)
        {
            AddItemWithoutNotify(gain.Key, gain.Value, true);
        }

        if (costTotals.Count > 0 || gainTotals.Count > 0)
        {
            OnInventoryChanged?.Invoke();
        }

        return true;
    }

    public int GetItemCount(ItemType itemType)
    {
        if (!items.TryGetValue(itemType, out int amount))
        {
            return 0;
        }

        return amount;
    }

    public List<KeyValuePair<ItemType, int>> GetSortedItems()
    {
        List<KeyValuePair<ItemType, int>> sortedItems =
            new List<KeyValuePair<ItemType, int>>(items);

        sortedItems.Sort((a, b) => a.Key.CompareTo(b.Key));

        return sortedItems;
    }

    public void PrintInventory()
    {
        Debug.Log("=== 인벤토리 ===");

        if (items.Count == 0)
        {
            Debug.Log("비어 있음");
            return;
        }

        List<KeyValuePair<ItemType, int>> sortedItems =
            GetSortedItems();

        for (int i = 0; i < sortedItems.Count; i++)
        {
            Debug.Log(
                sortedItems[i].Key + ": " +
                sortedItems[i].Value
            );
        }
    }

    private void AddItemWithoutNotify(
        ItemType itemType,
        int amount,
        bool showFloatingIcon
    )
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

        Debug.Log(
            itemType + " +" + amount +
            " / 현재 보유: " + items[itemType]
        );

        if (showFloatingIcon &&
            floatingItemIconSpawner != null)
        {
            floatingItemIconSpawner.Spawn(itemType);
        }
    }

    private void RemoveItemWithoutNotify(
        ItemType itemType,
        int amount
    )
    {
        if (amount <= 0)
        {
            return;
        }

        items[itemType] -= amount;

        if (items[itemType] <= 0)
        {
            items.Remove(itemType);
        }

        Debug.Log(
            itemType + " -" + amount +
            " / 현재 보유: " + GetItemCount(itemType)
        );
    }

    private bool HasItemTotals(
        IReadOnlyDictionary<ItemType, int> totals
    )
    {
        if (totals == null)
        {
            return true;
        }

        foreach (KeyValuePair<ItemType, int> item in totals)
        {
            if (!HasItem(item.Key, item.Value))
            {
                return false;
            }
        }

        return true;
    }

    private static Dictionary<ItemType, int> AggregateItemAmounts(
        IReadOnlyList<ItemAmount> itemAmounts
    )
    {
        Dictionary<ItemType, int> totals =
            new Dictionary<ItemType, int>();

        if (itemAmounts == null)
        {
            return totals;
        }

        for (int i = 0; i < itemAmounts.Count; i++)
        {
            ItemAmount itemAmount = itemAmounts[i];

            if (itemAmount == null ||
                itemAmount.item == null ||
                itemAmount.amount <= 0)
            {
                continue;
            }

            ItemType itemType = itemAmount.item.itemType;

            if (!totals.ContainsKey(itemType))
            {
                totals[itemType] = 0;
            }

            totals[itemType] += itemAmount.amount;
        }

        return totals;
    }
}
