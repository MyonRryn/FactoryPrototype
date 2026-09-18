using System;
using System.Collections.Generic;
using UnityEngine;

public class PlayerInventoryGridUI : MonoBehaviour
{
    [SerializeField] private Transform slotParent;
    [SerializeField] private InventorySlotButtonUI slotPrefab;
    [SerializeField, Min(1)] private int slotCount = 24;

    private readonly List<InventorySlotButtonUI> slotUIs =
        new List<InventorySlotButtonUI>();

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

        ClearSlots();

        if (inventory == null)
        {
            return;
        }

        List<KeyValuePair<ItemData, int>> sortedItems =
            inventory.GetSortedItems();

        int slotIndex = 0;

        for (int i = 0; i < sortedItems.Count; i++)
        {
            ItemData itemType = sortedItems[i].Key;
            int remainingAmount = sortedItems[i].Value;
            int maxStack = GetMaxStack(itemType);

            while (remainingAmount > 0)
            {
                if (slotIndex >= slotUIs.Count)
                {
                    Debug.LogWarning(
                        "플레이어 인벤토리 UI 슬롯이 부족해서 " +
                        "일부 아이템을 표시하지 못했어."
                    );

                    return;
                }

                int stackAmount =
                    Mathf.Min(maxStack, remainingAmount);

                ItemData capturedType = itemType;
                int capturedAmount = stackAmount;

                Action clickAction = null;

                if (stackClicked != null)
                {
                    clickAction = () =>
                        stackClicked(capturedType, capturedAmount);
                }

                slotUIs[slotIndex].SetItem(
                    itemType,
                    stackAmount,
                    clickAction
                );

                remainingAmount -= stackAmount;
                slotIndex++;
            }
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

        for (int i = 0; i < EffectiveSlotCount; i++)
        {
            InventorySlotButtonUI slotUI =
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

    private static int GetMaxStack(ItemData itemType)
    {
        if (ItemDatabase.Instance != null)
        {
            return Mathf.Max(
                1,
                ItemDatabase.Instance.GetMaxStack(itemType)
            );
        }

        return 999;
    }

    private void OnDestroy()
    {
        Unsubscribe();
    }
}
