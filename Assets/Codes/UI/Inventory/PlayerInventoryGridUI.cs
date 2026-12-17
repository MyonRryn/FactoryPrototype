using System;
using System.Collections.Generic;
using UnityEngine;

public class PlayerInventoryGridUI : MonoBehaviour
{
    [SerializeField] private Transform slotParent;
    [SerializeField] private InventorySlotUI slotPrefab;
    [SerializeField, Min(1)] private int slotCount = 24;

    private readonly List<InventorySlotUI> slotUIs =
        new List<InventorySlotUI>();

    private readonly InventoryPages pages = new();
    private PlayerInventory inventory;
    private Action<ItemData, int> stackClicked;

    public void Bind(
        PlayerInventory playerInventory,
        Action<ItemData, int> onStackClicked = null
    )
    {
        Unsubscribe();

        inventory = playerInventory;
        stackClicked = onStackClicked;

        if (inventory != null)
        {
            inventory.OnInventoryChanged += Refresh;
        }

        ResearchProgression.OnProgressChanged += Refresh;

        BuildSlots();
        Refresh();
    }

    public void Unbind()
    {
        Unsubscribe();
        inventory = null;
        stackClicked = null;
        ClearSlots();
    }

    public void Refresh()
    {
        if (slotUIs.Count != EffectiveSlotCount)
        {
            BuildSlots();
        }

        pages.Render(slotUIs, inventory, stackClicked);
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

        for (int i = 0; i < EffectiveSlotCount; i++)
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

        ResearchProgression.OnProgressChanged -= Refresh;
    }

    private int EffectiveSlotCount => Mathf.Max(
        1,
        slotCount + ResearchProgression.GetInventorySlotBonus()
    );

    private void OnDestroy()
    {
        Unsubscribe();
    }
}
