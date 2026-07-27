using UnityEngine;

/// <summary>
/// 기존 씬과 프리팹에 직렬화된 ItemType 값을 ItemData로 바꾸기 위한 임시 호환 계층이야.
/// 새 코드와 새 아이템은 ItemType을 사용하지 않고 ItemData를 직접 연결해.
/// </summary>
public static class LegacyItemReference
{
    public static ItemData Resolve(ItemData item, ItemType legacyType)
    {
        // 새 방식으로 ItemData가 직접 연결돼 있다면 그대로 사용해.
        if (item != null)
        {
            return item;
        }

        // 현재 ItemDatabase는 ItemType을 키로 사용하므로 기존 조회 함수를 그대로 사용해.
        if (ItemDatabase.Instance != null)
        {
            ItemData databaseItem = ItemDatabase.Instance.GetItemData(legacyType);

            if (databaseItem != null)
            {
                return databaseItem;
            }
        }

        // 데이터베이스가 없거나 등록되지 않은 경우 Resources의 카탈로그에서 한 번 더 찾아.
        ItemCatalog catalog = Resources.Load<ItemCatalog>("MOTE/ItemCatalog");

        if (catalog == null || catalog.Items == null)
        {
            return null;
        }

        for (int i = 0; i < catalog.Items.Count; i++)
        {
            ItemData candidate = catalog.Items[i];

            if (candidate != null &&
                candidate.TryGetLegacyItemType(out ItemType candidateType) &&
                candidateType == legacyType)
            {
                return candidate;
            }
        }

        return null;
    }
}
