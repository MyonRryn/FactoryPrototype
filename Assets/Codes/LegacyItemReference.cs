using System;
using UnityEngine;

/// <summary>
/// 기존 씬과 프리팹에 직렬화된 ItemType 값을 ItemData로 바꾸기 위한 임시 호환 계층이야.
/// 새 코드와 새 아이템은 ItemType을 사용하지 않고 ItemData를 직접 연결해.
/// </summary>
public static class LegacyItemReference
{
    public static ItemData Resolve(ItemData item, ItemType legacyType)
    {
        if (item != null)
        {
            return item;
        }

        string legacyName = legacyType.ToString();

        if (ItemDatabase.Instance != null)
        {
            ItemData databaseItem =
                ItemDatabase.Instance.GetItemDataByLegacyType(legacyName);

            if (databaseItem != null)
            {
                return databaseItem;
            }
        }

        ItemCatalog catalog = Resources.Load<ItemCatalog>("MOTE/ItemCatalog");

        if (catalog == null || catalog.Items == null)
        {
            return null;
        }

        for (int i = 0; i < catalog.Items.Count; i++)
        {
            ItemData candidate = catalog.Items[i];

            if (candidate != null &&
                string.Equals(candidate.LegacyType, legacyName, StringComparison.Ordinal))
            {
                return candidate;
            }
        }

        return null;
    }
}
