using System;
using System.Collections.Generic;
using UnityEngine;

public class PlayerInventory : MonoBehaviour
{
    [SerializeField]
    private FloatingItemIconSpawner floatingItemIconSpawner;

    private readonly Dictionary<ItemData, int> items =
        new Dictionary<ItemData, int>(ItemDataComparer.Instance);

    public IReadOnlyDictionary<ItemData, int> Items => items;

    public event Action OnInventoryChanged;

#if UNITY_EDITOR
    // Seed an inactive, disposable inventory without logging or spawning pickup effects.
    public void SeedPreview(ItemData item, int amount)
    {
        if (!gameObject.activeInHierarchy && item != null && amount > 0)
            items[item] = amount;
    }
#endif

    public void AddItem(ItemData itemType, int amount)
    {
        if (itemType == null || amount <= 0)
        {
            return;
        }

        AddItemWithoutNotify(itemType, amount, true);
        OnInventoryChanged?.Invoke();
    }

    public void AddItems(IReadOnlyList<ItemAmount> itemAmounts)
    {
        Dictionary<ItemData, int> totals =
            AggregateItemAmounts(itemAmounts);

        if (totals.Count == 0)
        {
            return;
        }

        foreach (KeyValuePair<ItemData, int> item in totals)
        {
            AddItemWithoutNotify(item.Key, item.Value, true);
        }

        OnInventoryChanged?.Invoke();
    }

    public bool HasItem(ItemData itemType, int amount)
    {
        return itemType != null && GetItemCount(itemType) >= amount;
    }

    public bool HasItems(IReadOnlyList<ItemAmount> requirements)
    {
        Dictionary<ItemData, int> totals =
            AggregateItemAmounts(requirements);

        foreach (KeyValuePair<ItemData, int> item in totals)
        {
            if (!HasItem(item.Key, item.Value))
            {
                return false;
            }
        }

        return true;
    }

    public bool RemoveItem(ItemData itemType, int amount)
    {
        if (itemType == null)
        {
            return false;
        }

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
        Dictionary<ItemData, int> totals =
            AggregateItemAmounts(requirements);

        if (!HasItemTotals(totals))
        {
            return false;
        }

        foreach (KeyValuePair<ItemData, int> item in totals)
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
        Dictionary<ItemData, int> costTotals =
            AggregateItemAmounts(costs);

        if (!HasItemTotals(costTotals))
        {
            return false;
        }

        Dictionary<ItemData, int> gainTotals =
            AggregateItemAmounts(gains);

        foreach (KeyValuePair<ItemData, int> cost in costTotals)
        {
            RemoveItemWithoutNotify(cost.Key, cost.Value);
        }

        foreach (KeyValuePair<ItemData, int> gain in gainTotals)
        {
            AddItemWithoutNotify(gain.Key, gain.Value, true);
        }

        if (costTotals.Count > 0 || gainTotals.Count > 0)
        {
            OnInventoryChanged?.Invoke();
        }

        return true;
    }

    public int GetItemCount(ItemData itemType)
    {
        if (itemType == null || !items.TryGetValue(itemType, out int amount))
        {
            return 0;
        }

        return amount;
    }

    public List<KeyValuePair<ItemData, int>> GetSortedItems()
    {
        List<KeyValuePair<ItemData, int>> sortedItems =
            new List<KeyValuePair<ItemData, int>>(items);

        sortedItems.Sort((a, b) => string.Compare(
            a.Key != null ? a.Key.DisplayName : string.Empty,
            b.Key != null ? b.Key.DisplayName : string.Empty,
            StringComparison.CurrentCulture
        ));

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

        List<KeyValuePair<ItemData, int>> sortedItems =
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
        ItemData itemType,
        int amount,
        bool showFloatingIcon
    )
    {
        if (itemType == null || amount <= 0)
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
        ItemData itemType,
        int amount
    )
    {
        if (itemType == null || amount <= 0)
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
        IReadOnlyDictionary<ItemData, int> totals
    )
    {
        if (totals == null)
        {
            return true;
        }

        foreach (KeyValuePair<ItemData, int> item in totals)
        {
            if (!HasItem(item.Key, item.Value))
            {
                return false;
            }
        }

        return true;
    }

    private static Dictionary<ItemData, int> AggregateItemAmounts(
        IReadOnlyList<ItemAmount> itemAmounts
    )
    {
        Dictionary<ItemData, int> totals =
            new Dictionary<ItemData, int>(ItemDataComparer.Instance);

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

            ItemData itemType = itemAmount.item;

            if (!totals.ContainsKey(itemType))
            {
                totals[itemType] = 0;
            }

            totals[itemType] += itemAmount.amount;
        }

        return totals;
    }
}
