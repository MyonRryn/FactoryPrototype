using System;
using System.Collections.Generic;
using UnityEngine;

// The same ordered inventory is displayed in the backpack and in smaller facility panels.
public sealed class InventoryPages
{
    private PlayerInventory source;
    private int page;

    public void Render(List<InventorySlotUI> cells, PlayerInventory inventory,
        Action<ItemData, int> transfer = null)
    {
        if (source != inventory) page = 0;
        source = inventory;
        if (cells.Count == 0) return;
        if (!source)
        {
            foreach (var cell in cells) cell.Clear();
            return;
        }
        int pages = Mathf.Max(1, (source.Stacks.Count + cells.Count - 1) / cells.Count);
        page = Mathf.Clamp(page, 0, pages - 1);
        void ChangePage(int delta)
        {
            if (!inventory || page + delta < 0 || page + delta >= pages) return;
            page += delta;
            Render(cells, inventory, transfer);
        }

        for (int i = 0; i < cells.Count; i++)
        {
            var cell = cells[i];
            int index = page * cells.Count + i;
            var part = index < inventory.Stacks.Count ? inventory.Stacks[index] : null;
            if (part == null) cell.Clear();
            else
            {
                Action click = null;
                if (transfer != null) click = () => inventory.Transfer(part, transfer);
                cell.SetItem(part.Item, part.Amount, click);
            }
            cell.Link(inventory, part, index, pages > 1 ? ChangePage : null, page, pages);
        }
    }
}
