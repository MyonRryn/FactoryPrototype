using System.Collections.Generic;
using UnityEngine;

// Player stacks have no gaps. A building keeps its serialized number of empty slots at the end.
public static class StackOrder
{
    public static bool Split(List<InventorySlotData> stacks, InventorySlotData source, int count, bool fixedSize)
    {
        int index = stacks.IndexOf(source);
        if (index < 0 || source.IsEmpty || count <= 0 || count >= source.Amount) return false;
        var part = new InventorySlotData();
        if (fixedSize)
        {
            int empty = stacks.FindLastIndex(x => x.IsEmpty);
            if (empty < 0) return false;
            part = stacks[empty];
            stacks.RemoveAt(empty);
            index = stacks.IndexOf(source);
        }
        part.Set(source.Item, count);
        source.AddAmount(-count);
        stacks.Insert(index + 1, part);
        if (fixedSize) Compact(stacks);
        return true;
    }

    public static bool Move(List<InventorySlotData> stacks, InventorySlotData source, int target, bool merge)
    {
        int from = stacks.IndexOf(source);
        if (from < 0 || source.IsEmpty || target < 0 || target == from) return false;
        target = Mathf.Min(target, stacks.Count - 1);
        var other = stacks[target];
        if (source == other) return false;
        if (merge && ItemDataIdentity.Same(source.Item, other.Item))
        {
            int count = Mathf.Min(source.Amount, other.Item.MaxStack - other.Amount);
            if (count <= 0) return false;
            other.AddAmount(count);
            source.AddAmount(-count);
            if (source.IsEmpty) stacks.RemoveAt(from);
        }
        else
        {
            stacks.RemoveAt(from);
            stacks.Insert(target, source);
        }
        Compact(stacks);
        return true;
    }

    public static void Compact(List<InventorySlotData> stacks)
    {
        int next = 0;
        for (int i = 0; i < stacks.Count; i++)
        {
            if (stacks[i].IsEmpty) continue;
            if (i != next)
            {
                var empty = stacks[next];
                stacks[next] = stacks[i];
                stacks[i] = empty;
            }
            next++;
        }
    }
}
