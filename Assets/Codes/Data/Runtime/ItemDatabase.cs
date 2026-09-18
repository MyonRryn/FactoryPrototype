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

    private readonly Dictionary<string, ItemData> itemIdMap =
        new Dictionary<string, ItemData>(StringComparer.Ordinal);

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
        itemIdMap.Clear();
        AddItems(items, false);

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
            ItemData item = source[i];

            if (item == null || string.IsNullOrWhiteSpace(item.ItemId))
            {
                continue;
            }

            string id = item.ItemId.Trim();

            if (overwrite || !itemIdMap.ContainsKey(id))
            {
                itemIdMap[id] = item;
            }
        }
    }

    public ItemData GetItemData(string itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId))
        {
            return null;
        }

        itemIdMap.TryGetValue(itemId.Trim(), out ItemData item);
        return item;
    }

    public ItemData GetItemData(ItemData item)
    {
        if (item == null)
        {
            return null;
        }

        ItemData canonical = GetItemData(item.ItemId);
        return canonical != null ? canonical : item;
    }

    public string GetItemName(ItemData item)
    {
        ItemData resolved = GetItemData(item);
        return resolved != null ? resolved.DisplayName : string.Empty;
    }

    public Sprite GetIcon(ItemData item)
    {
        ItemData resolved = GetItemData(item);

        if (resolved != null && resolved.Icon != null)
        {
            return resolved.Icon;
        }

        return defaultIcon;
    }

    public int GetMaxStack(ItemData item)
    {
        ItemData resolved = GetItemData(item);
        return resolved != null ? resolved.MaxStack : 999;
    }
}
