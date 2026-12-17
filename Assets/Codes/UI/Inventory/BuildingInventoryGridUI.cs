using System;
using System.Collections.Generic;
using UnityEngine;

public class BuildingInventoryGridUI : MonoBehaviour
{
    [SerializeField] private Transform slotParent;
    [SerializeField] private InventorySlotUI slotPrefab;

    private readonly List<InventorySlotUI> slotUIs =
        new List<InventorySlotUI>();

    private BuildingInventory inventory;
    private Action<int, ItemData, int> slotClicked;

    public void Bind(
        BuildingInventory buildingInventory,
        Action<int, ItemData, int> onSlotClicked = null
    )
    {
        Unsubscribe();

        inventory = buildingInventory;
        slotClicked = onSlotClicked;

        if (inventory != null)
        {
            inventory.OnInventoryChanged += Refresh;
        }

        BuildSlots();
        Refresh();
    }

    public void Unbind()
    {
        Unsubscribe();
        inventory = null;
        slotClicked = null;
        ClearSlots();
    }

    public void Refresh()
    {
        int targetCount = inventory != null
            ? inventory.Slots.Count
            : 0;

        if (slotUIs.Count != targetCount)
        {
            BuildSlots();
        }

        ClearSlots();

        if (inventory == null)
        {
            return;
        }

        for (int i = 0; i < inventory.Slots.Count; i++)
        {
            InventorySlotData slot = inventory.Slots[i];

            slotUIs[i].Link(inventory, slot, i);
            if (slot == null || slot.IsEmpty)
            {
                continue;
            }

            int capturedIndex = i;
            ItemData capturedType = slot.Item;
            int capturedAmount = slot.Amount;

            Action clickAction = null;

            if (slotClicked != null)
            {
                clickAction = () =>
                    slotClicked(
                        capturedIndex,
                        capturedType,
                        capturedAmount
                    );
            }

            slotUIs[i].SetItem(
                slot.Item,
                slot.Amount,
                clickAction
            );
        }
    }

    private void BuildSlots()
    {
        if (slotParent == null || slotPrefab == null)
        {
            return;
        }

        for (int i = slotUIs.Count - 1; i >= 0; i--)
        {
            if (slotUIs[i] != null)
            {
                Destroy(slotUIs[i].gameObject);
            }
        }

        slotUIs.Clear();

        int targetCount = inventory != null
            ? inventory.Slots.Count
            : 0;

        for (int i = 0; i < targetCount; i++)
        {
            InventorySlotUI slotUI =
                Instantiate(slotPrefab, slotParent);

            slotUI.Clear();
            slotUIs.Add(slotUI);
        }
    }

    private void ClearSlots()
    {
        for (int i = 0; i < slotUIs.Count; i++)
        {
            if (slotUIs[i] != null)
            {
                slotUIs[i].Clear();
            }
        }
    }

    private void Unsubscribe()
    {
        if (inventory != null)
        {
            inventory.OnInventoryChanged -= Refresh;
        }
    }

    private void OnDestroy()
    {
        Unsubscribe();
    }
}
