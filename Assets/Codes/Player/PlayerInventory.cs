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

    private readonly List<InventorySlotData> stacks = new();
    public IReadOnlyList<InventorySlotData> Stacks => stacks;
    private InventorySlotData preferred;

    public bool Split(InventorySlotData source, int count)
    {
        if (!StackOrder.Split(stacks, source, count, false)) return false;
        OnInventoryChanged?.Invoke();
        return true;
    }

    public void Move(InventorySlotData source, int target, bool merge)
    {
        if (StackOrder.Move(stacks, source, target, merge)) OnInventoryChanged?.Invoke();
    }

    // Existing transfer callbacks may accept only part of the clicked stack.
    public void Transfer(InventorySlotData source, Action<ItemData, int> transfer)
    {
        if (transfer == null || !stacks.Contains(source) || source.IsEmpty) return;
        var previous = preferred;
        preferred = source;
        try { transfer(source.Item, source.Amount); }
        finally { preferred = previous; }
    }

    private void AddToStacks(ItemData item, int count)
    {
        foreach (var stack in stacks)
        {
            if (!ItemDataIdentity.Same(stack.Item, item)) continue;
            int add = Mathf.Min(count, Mathf.Max(0, stack.Item.MaxStack - stack.Amount));
            stack.AddAmount(add);
            count -= add;
            if (count == 0) return;
        }
        while (count > 0)
        {
            var stack = new InventorySlotData();
            stack.Set(item, Mathf.Min(item.MaxStack, count));
            stacks.Add(stack);
            count -= stack.Amount;
        }
    }

    private void Consume(ItemData item, int count)
    {
        void Take(InventorySlotData stack)
        {
            if (stack == null || !ItemDataIdentity.Same(stack.Item, item)) return;
            int taken = Mathf.Min(stack.Amount, count);
            stack.AddAmount(-taken);
            count -= taken;
        }

        if (preferred != null && stacks.Contains(preferred)) Take(preferred);
        for (int i = stacks.Count - 1; i >= 0 && count > 0; i--) Take(stacks[i]);
        stacks.RemoveAll(stack => stack.IsEmpty);
    }

#if UNITY_EDITOR
    // Seed an inactive, disposable inventory without logging or spawning pickup effects.
    public void SeedPreview(ItemData item, int amount)
    {
        if (!gameObject.activeInHierarchy && item != null && amount > 0)
        {
            stacks.RemoveAll(stack => ItemDataIdentity.Same(stack.Item, item));
            items[item] = amount;
            AddToStacks(item, amount);
        }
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
        // Keep the legacy aggregate API in first-visible order.
        var result = new List<KeyValuePair<ItemData, int>>();
        var seen = new HashSet<ItemData>(ItemDataComparer.Instance);
        foreach (var stack in stacks)
            if (seen.Add(stack.Item))
                result.Add(new KeyValuePair<ItemData, int>(stack.Item, items[stack.Item]));
        return result;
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
        AddToStacks(itemType, amount);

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
        Consume(itemType, amount);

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
