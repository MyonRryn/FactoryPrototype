using System;
using System.Collections.Generic;
using UnityEngine;

public class ItemDatabase : MonoBehaviour
{
    public static ItemDatabase Instance { get; private set; }

    [Header("Item Data")]
    [Tooltip("수동 등록 항목이 있으면 컴파일된 ItemCatalog와 함께 병합해.")]
    [SerializeField] private List<ItemData> items = new List<ItemData>();
    [SerializeField] private Sprite defaultIcon;

    private readonly Dictionary<ItemType, ItemData> itemMap =
        new Dictionary<ItemType, ItemData>();

    private readonly Dictionary<string, ItemData> itemIdMap =
        new Dictionary<string, ItemData>(StringComparer.Ordinal);

    private readonly Dictionary<string, ItemData> legacyTypeMap =
        new Dictionary<string, ItemData>(StringComparer.OrdinalIgnoreCase);

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        BuildMap();
    }

    private void OnValidate()
    {
        if (!Application.isPlaying)
        {
            BuildMap();
        }
    }

    private void BuildMap()
    {
        itemMap.Clear();
        itemIdMap.Clear();
        legacyTypeMap.Clear();

        // 기존에 Inspector에서 직접 등록한 에셋을 먼저 반영해.
        AddItems(items, false);

        // JSON 컴파일러가 만든 카탈로그를 최종 기준으로 덮어써.
        ItemCatalog catalog = Resources.Load<ItemCatalog>("MOTE/ItemCatalog");

        if (catalog != null)
        {
            AddItems(catalog.Items, true);
        }
    }

    private void AddItems(IReadOnlyList<ItemData> source, bool overwrite)
    {
        if (source == null)
        {
            return;
        }

        for (int i = 0; i < source.Count; i++)
        {
            ItemData itemData = source[i];

            if (itemData == null)
            {
                continue;
            }

            if (!string.IsNullOrWhiteSpace(itemData.ItemId))
            {
                AddOrSet(itemIdMap, itemData.ItemId, itemData, overwrite);
            }

            if (!string.IsNullOrWhiteSpace(itemData.LegacyType))
            {
                AddOrSet(legacyTypeMap, itemData.LegacyType, itemData, overwrite);
            }

            if (itemData.TryGetLegacyItemType(out ItemType legacyItemType))
            {
                AddOrSet(itemMap, legacyItemType, itemData, overwrite);
            }
        }
    }

    private static void AddOrSet<TKey>(
        Dictionary<TKey, ItemData> map,
        TKey key,
        ItemData value,
        bool overwrite
    )
    {
        if (overwrite || !map.ContainsKey(key))
        {
            map[key] = value;
        }
    }

    public ItemData GetItemData(ItemType itemType)
    {
        itemMap.TryGetValue(itemType, out ItemData itemData);
        return itemData;
    }

    public ItemData GetItemData(string itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId))
        {
            return null;
        }

        itemIdMap.TryGetValue(itemId.Trim(), out ItemData itemData);
        return itemData;
    }

    public ItemData GetItemDataByLegacyType(string legacyType)
    {
        if (string.IsNullOrWhiteSpace(legacyType))
        {
            return null;
        }

        legacyTypeMap.TryGetValue(legacyType.Trim(), out ItemData itemData);
        return itemData;
    }

    public string GetItemName(ItemType itemType)
    {
        ItemData itemData = GetItemData(itemType);
        return itemData != null ? itemData.DisplayName : itemType.ToString();
    }

    public Sprite GetIcon(ItemType itemType)
    {
        ItemData itemData = GetItemData(itemType);

        if (itemData != null && itemData.Icon != null)
        {
            return itemData.Icon;
        }

        return defaultIcon;
    }

    public int GetMaxStack(ItemType itemType)
    {
        ItemData itemData = GetItemData(itemType);
        return itemData != null ? itemData.MaxStack : 999;
    }
}
