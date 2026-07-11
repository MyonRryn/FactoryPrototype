using System.Collections.Generic;
using UnityEngine;

public class BuildingInventory : MonoBehaviour
{
    [SerializeField] private int slotCount = 12;
    [SerializeField] private int defaultMaxStack = 100;

    [SerializeField]
    private List<InventorySlotData> slots = new();

    public IReadOnlyList<InventorySlotData> Slots => slots;

    private void Awake()
    {
        InitializeSlots();
    }

    private void InitializeSlots()
    {
        while (slots.Count < slotCount)
        {
            slots.Add(new InventorySlotData());
        }

        while (slots.Count > slotCount)
        {
            slots.RemoveAt(slots.Count - 1);
        }
    }

    /// <summary>
    /// 아이템을 가능한 만큼 저장하고, 들어가지 못한 수량을 반환해.
    /// 반환값이 0이면 전부 저장된 상태야.
    /// </summary>
    public int AddItem(ItemType itemType, int amount)
    {
        if (amount <= 0)
            return 0;

        int remainingAmount = amount;
        int maxStack = GetMaxStack(itemType);

        // 1. 이미 존재하는 같은 아이템 스택부터 채워
        foreach (InventorySlotData slot in slots)
        {
            if (remainingAmount <= 0)
                break;

            if (slot.IsEmpty)
                continue;

            if (slot.itemType != itemType)
                continue;

            int availableSpace = maxStack - slot.amount;

            if (availableSpace <= 0)
                continue;

            int moveAmount = Mathf.Min(availableSpace, remainingAmount);

            slot.amount += moveAmount;
            remainingAmount -= moveAmount;
        }

        // 2. 남은 아이템을 빈 슬롯에 새 스택으로 넣어
        foreach (InventorySlotData slot in slots)
        {
            if (remainingAmount <= 0)
                break;

            if (!slot.IsEmpty)
                continue;

            int moveAmount = Mathf.Min(maxStack, remainingAmount);

            slot.Set(itemType, moveAmount);
            remainingAmount -= moveAmount;
        }

        return remainingAmount;
    }

    private int GetMaxStack(ItemType itemType)
    {
        // 현재는 임시로 모든 아이템의 최대 스택을 100으로 사용해.
        // 아이템별 최대 스택 데이터가 있다면 그 값을 반환하도록 바꾸면 돼.
        return defaultMaxStack;
    }
}