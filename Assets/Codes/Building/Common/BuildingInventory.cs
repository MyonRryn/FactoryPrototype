using System;
using System.Collections.Generic;
using UnityEngine;

public class BuildingInventory : MonoBehaviour
{
    [Header("Storage")]
    [SerializeField, Min(1)] private int slotCount = 12;

    [SerializeField]
    private List<InventorySlotData> slots =
        new List<InventorySlotData>();

    public IReadOnlyList<InventorySlotData> Slots => slots;

    public event Action OnInventoryChanged;

    // Optional per-inventory input policy. Extraction and existing items are unaffected.
    private Func<ItemData, bool> itemFilter;

    public void SetItemFilter(Func<ItemData, bool> filter)
    {
        itemFilter = filter;
    }

    public bool Split(InventorySlotData source, int count)
    {
        if (!StackOrder.Split(slots, source, count, true)) return false;
        OnInventoryChanged?.Invoke();
        return true;
    }

    public void Move(InventorySlotData source, int target, bool merge)
    {
        if (!StackOrder.Move(slots, source, target, merge)) return;
        EnsureSlots();
        OnInventoryChanged?.Invoke();
    }

    private void Awake()
    {
        EnsureSlots();
    }

    /// <summary>
    /// 아이템을 가능한 만큼 넣고,
    /// 저장하지 못한 남은 수량을 반환해.
    /// </summary>
    public int AddItem(ItemData itemType, int amount)
    {
        if (itemType == null)
        {
            return Mathf.Max(0, amount);
        }

        if (amount <= 0)
        {
            return 0;
        }

        if (itemFilter != null && !itemFilter(itemType)) return amount;

        EnsureSlots();

        int originalAmount = amount;
        int remainingAmount = amount;
        int maxStack = GetMaxStack(itemType);

        // 1. 같은 아이템의 미완성 스택부터 채워.
        for (int i = 0; i < slots.Count; i++)
        {
            if (remainingAmount <= 0)
            {
                break;
            }

            InventorySlotData slot = slots[i];

            if (slot.IsEmpty)
            {
                continue;
            }

            if (!ItemDataIdentity.Same(slot.Item, itemType))
            {
                continue;
            }

            int availableSpace = maxStack - slot.Amount;

            if (availableSpace <= 0)
            {
                continue;
            }

            int addAmount =
                Mathf.Min(availableSpace, remainingAmount);

            slot.AddAmount(addAmount);
            remainingAmount -= addAmount;
        }

        // 2. 남은 수량을 빈 슬롯에 분산해.
        for (int i = 0; i < slots.Count; i++)
        {
            if (remainingAmount <= 0)
            {
                break;
            }

            InventorySlotData slot = slots[i];

            if (!slot.IsEmpty)
            {
                continue;
            }

            int addAmount =
                Mathf.Min(maxStack, remainingAmount);

            slot.Set(itemType, addAmount);
            remainingAmount -= addAmount;
        }

        if (remainingAmount != originalAmount)
        {
            OnInventoryChanged?.Invoke();
        }

        return remainingAmount;
    }

    /// <summary>
    /// 특정 슬롯에서 최대 amount만큼 제거하고 실제 제거량을 반환해.
    /// 상자 UI처럼 슬롯 단위 이동이 필요할 때 사용해.
    /// </summary>
    public int RemoveFromSlot(int slotIndex, int amount)
    {
        if (amount <= 0)
        {
            return 0;
        }

        EnsureSlots();

        if (slotIndex < 0 || slotIndex >= slots.Count)
        {
            return 0;
        }

        InventorySlotData slot = slots[slotIndex];

        if (slot == null || slot.IsEmpty)
        {
            return 0;
        }

        int removedAmount = Mathf.Min(slot.Amount, amount);

        slot.AddAmount(-removedAmount);

        if (slot.Amount <= 0)
        {
            slot.Clear();
            StackOrder.Compact(slots);
        }

        OnInventoryChanged?.Invoke();
        return removedAmount;
    }

    public bool CanAddItem(ItemData itemType)
    {
        return CanAddItem(itemType, 1);
    }

    /// <summary>
    /// 지정한 수량 전체를 저장할 수 있는지 확인해.
    /// 실제 인벤토리 내용은 변경하지 않아.
    /// </summary>
    public bool CanAddItem(ItemData itemType, int amount)
    {
        if (itemType == null)
        {
            return false;
        }

        if (amount <= 0)
        {
            return true;
        }

        if (itemFilter != null && !itemFilter(itemType)) return false;

        EnsureSlots();

        int remainingAmount = amount;
        int maxStack = GetMaxStack(itemType);

        for (int i = 0; i < slots.Count; i++)
        {
            InventorySlotData slot = slots[i];

            if (slot.IsEmpty)
            {
                remainingAmount -= maxStack;
            }
            else if (ItemDataIdentity.Same(slot.Item, itemType))
            {
                remainingAmount -= Mathf.Max(0, maxStack - slot.Amount);
            }

            if (remainingAmount <= 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 여러 종류의 아이템을 한 번에 모두 저장할 수 있는지 확인해.
    /// 제작 결과물이 여러 종류인 레시피의 출력 공간 검사에 사용해.
    /// </summary>
    public bool CanAddItems(
        IReadOnlyDictionary<ItemData, int> itemAmounts
    )
    {
        if (itemAmounts == null || itemAmounts.Count == 0)
        {
            return true;
        }

        EnsureSlots();

        int emptySlotCount = 0;

        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i].IsEmpty)
            {
                emptySlotCount++;
            }
        }

        int requiredEmptySlots = 0;

        foreach (KeyValuePair<ItemData, int> itemAmount in itemAmounts)
        {
            int remainingAmount = Mathf.Max(0, itemAmount.Value);

            if (remainingAmount <= 0)
            {
                continue;
            }

            if (itemFilter != null && !itemFilter(itemAmount.Key)) return false;

            int maxStack = GetMaxStack(itemAmount.Key);

            for (int i = 0; i < slots.Count; i++)
            {
                InventorySlotData slot = slots[i];

                if (slot.IsEmpty || !ItemDataIdentity.Same(slot.Item, itemAmount.Key))
                {
                    continue;
                }

                remainingAmount -=
                    Mathf.Max(0, maxStack - slot.Amount);

                if (remainingAmount <= 0)
                {
                    break;
                }
            }

            if (remainingAmount > 0)
            {
                requiredEmptySlots +=
                    Mathf.CeilToInt((float)remainingAmount / maxStack);
            }

            if (requiredEmptySlots > emptySlotCount)
            {
                return false;
            }
        }

        return requiredEmptySlots <= emptySlotCount;
    }

    public int GetItemCount(ItemData itemType)
    {
        if (itemType == null)
        {
            return 0;
        }

        EnsureSlots();

        int totalAmount = 0;

        for (int i = 0; i < slots.Count; i++)
        {
            InventorySlotData slot = slots[i];

            if (slot.IsEmpty || !ItemDataIdentity.Same(slot.Item, itemType))
            {
                continue;
            }

            totalAmount += slot.Amount;
        }

        return totalAmount;
    }

    public bool HasItem(ItemData itemType, int amount)
    {
        if (amount <= 0)
        {
            return true;
        }

        return GetItemCount(itemType) >= amount;
    }

    /// <summary>
    /// 지정한 수량을 여러 슬롯에서 나누어 제거해.
    /// 수량이 부족하면 아무것도 제거하지 않고 false를 반환해.
    /// </summary>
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

        EnsureSlots();

        if (!HasItem(itemType, amount))
        {
            return false;
        }

        int remainingAmount = amount;

        for (int i = 0; i < slots.Count; i++)
        {
            if (remainingAmount <= 0)
            {
                break;
            }

            InventorySlotData slot = slots[i];

            if (slot.IsEmpty || !ItemDataIdentity.Same(slot.Item, itemType))
            {
                continue;
            }

            int removeAmount = Mathf.Min(slot.Amount, remainingAmount);

            slot.AddAmount(-removeAmount);
            remainingAmount -= removeAmount;

            if (slot.Amount <= 0)
            {
                slot.Clear();
            }
        }

        StackOrder.Compact(slots);
        OnInventoryChanged?.Invoke();
        return true;
    }

    /// <summary>
    /// 저장된 아이템을 전부 플레이어에게 돌려줘.
    /// 해체나 임시 회수 기능에 사용해.
    /// </summary>
    public int CollectAllTo(PlayerInventory inventory)
    {
        if (inventory == null)
        {
            return 0;
        }

        EnsureSlots();

        Dictionary<ItemData, int> collectedItems =
            new Dictionary<ItemData, int>(ItemDataComparer.Instance);

        int totalAmount = 0;

        for (int i = 0; i < slots.Count; i++)
        {
            InventorySlotData slot = slots[i];

            if (slot.IsEmpty)
            {
                continue;
            }

            if (!collectedItems.ContainsKey(slot.Item))
            {
                collectedItems.Add(slot.Item, 0);
            }

            collectedItems[slot.Item] += slot.Amount;
            totalAmount += slot.Amount;

            slot.Clear();
        }

        foreach (KeyValuePair<ItemData, int> item in collectedItems)
        {
            inventory.AddItem(item.Key, item.Value);
        }

        if (totalAmount > 0)
        {
            OnInventoryChanged?.Invoke();
        }

        return totalAmount;
    }

    public void PrintContents()
    {
        EnsureSlots();

        Debug.Log($"=== {name} 저장소 ===");

        bool hasItem = false;

        for (int i = 0; i < slots.Count; i++)
        {
            InventorySlotData slot = slots[i];

            if (slot.IsEmpty)
            {
                continue;
            }

            hasItem = true;

            Debug.Log(
                $"슬롯 {i}: {slot.Item} x{slot.Amount}"
            );
        }

        if (!hasItem)
        {
            Debug.Log("저장소가 비어 있어.");
        }
    }

    private int GetMaxStack(ItemData itemType)
    {
        if (ItemDatabase.Instance != null)
        {
            return Mathf.Max(
                1,
                ItemDatabase.Instance.GetMaxStack(itemType)
            );
        }

        // ItemDatabase가 아직 초기화되지 않은 경우의 예비값이야.
        return 999;
    }

    private void EnsureSlots()
    {
        slotCount = Mathf.Max(1, slotCount);

        if (slots == null)
        {
            slots = new List<InventorySlotData>();
        }

        while (slots.Count < slotCount)
        {
            slots.Add(new InventorySlotData());
        }

        while (slots.Count > slotCount)
        {
            slots.RemoveAt(slots.Count - 1);
        }

        for (int i = 0; i < slots.Count; i++)
        {
            if (slots[i] == null)
            {
                slots[i] = new InventorySlotData();
            }
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        EnsureSlots();
    }
#endif
}