using System;
using System.Collections.Generic;

public static class ItemDataIdentity
{
    public static bool Same(ItemData a, ItemData b)
    {
        if (ReferenceEquals(a, b))
        {
            return true;
        }

        if (a == null || b == null)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(a.ItemId) ||
            string.IsNullOrWhiteSpace(b.ItemId))
        {
            return false;
        }

        return string.Equals(a.ItemId, b.ItemId, StringComparison.Ordinal);
    }
}

public sealed class ItemDataComparer : IEqualityComparer<ItemData>
{
    public static readonly ItemDataComparer Instance = new ItemDataComparer();

    private ItemDataComparer()
    {
    }

    public bool Equals(ItemData x, ItemData y)
    {
        return ItemDataIdentity.Same(x, y);
    }

    public int GetHashCode(ItemData item)
    {
        if (item == null)
        {
            return 0;
        }

        if (!string.IsNullOrWhiteSpace(item.ItemId))
        {
            return StringComparer.Ordinal.GetHashCode(item.ItemId);
        }

        return item.GetInstanceID();
    }
}
