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

    private void Awake()
    {
        EnsureSlots();
    }

    /// <summary>
    /// 아이템을 가능한 만큼 넣고,
    /// 저장하지 못한 남은 수량을 반환해.
    /// </summary>
    public int AddItem(ItemType itemType, int amount)
    {
        if (amount <= 0)
        {
            return 0;
        }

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

            if (slot.ItemType != itemType)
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

    public bool CanAddItem(ItemType itemType)
    {
        EnsureSlots();

        int maxStack = GetMaxStack(itemType);

        for (int i = 0; i < slots.Count; i++)
        {
            InventorySlotData slot = slots[i];

            if (slot.IsEmpty)
            {
                return true;
            }

            if (slot.ItemType == itemType &&
                slot.Amount < maxStack)
            {
                return true;
            }
        }

        return false;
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

        Dictionary<ItemType, int> collectedItems =
            new Dictionary<ItemType, int>();

        int totalAmount = 0;

        for (int i = 0; i < slots.Count; i++)
        {
            InventorySlotData slot = slots[i];

            if (slot.IsEmpty)
            {
                continue;
            }

            if (!collectedItems.ContainsKey(slot.ItemType))
            {
                collectedItems.Add(slot.ItemType, 0);
            }

            collectedItems[slot.ItemType] += slot.Amount;
            totalAmount += slot.Amount;

            slot.Clear();
        }

        foreach (KeyValuePair<ItemType, int> item in collectedItems)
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
                $"슬롯 {i}: {slot.ItemType} x{slot.Amount}"
            );
        }

        if (!hasItem)
        {
            Debug.Log("저장소가 비어 있어.");
        }
    }

    private int GetMaxStack(ItemType itemType)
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