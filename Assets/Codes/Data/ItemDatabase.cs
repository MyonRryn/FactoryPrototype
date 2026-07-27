using System;
using System.Collections.Generic;
using UnityEngine;

public class ItemDatabase : MonoBehaviour
{
    public static ItemDatabase Instance { get; private set; }

    [Header("Compiled Item Data")]
    [SerializeField] private ItemCatalog catalog;
    [SerializeField] private List<ItemData> fallbackItems = new List<ItemData>();
    [SerializeField] private Sprite defaultIcon;

    private readonly Dictionary<string, ItemData> itemsById =
        new Dictionary<string, ItemData>(StringComparer.Ordinal);

    private readonly Dictionary<string, ItemData> itemsByLegacyType =
        new Dictionary<string, ItemData>(StringComparer.Ordinal);

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        ResolveCatalog();
        BuildMaps();
    }

    private void OnValidate()
    {
        if (!Application.isPlaying)
        {
            ResolveCatalog();
            BuildMaps();
        }
    }

    private void ResolveCatalog()
    {
        if (catalog == null)
        {
            catalog = Resources.Load<ItemCatalog>("MOTE/ItemCatalog");
        }
    }

    private void BuildMaps()
    {
        itemsById.Clear();
        itemsByLegacyType.Clear();

        IReadOnlyList<ItemData> sourceItems =
            catalog != null ? catalog.Items : fallbackItems;

        if (sourceItems == null)
        {
            return;
        }

        for (int i = 0; i < sourceItems.Count; i++)
        {
            ItemData item = sourceItems[i];

            if (item == null)
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(item.ItemId))
            {
                Debug.LogWarning($"ItemDatabase에 ID가 없는 ItemData가 있어: {item.name}");
                continue;
            }

            if (itemsById.ContainsKey(item.ItemId))
            {
                Debug.LogWarning($"중복된 itemId가 ItemDatabase에 등록되어 있어: {item.ItemId}");
                continue;
            }

            itemsById.Add(item.ItemId, item);

            if (!string.IsNullOrWhiteSpace(item.LegacyType))
            {
                if (itemsByLegacyType.ContainsKey(item.LegacyType))
                {
                    Debug.LogWarning($"중복된 legacyType이 ItemDatabase에 등록되어 있어: {item.LegacyType}");
                }
                else
                {
                    itemsByLegacyType.Add(item.LegacyType, item);
                }
            }
        }
    }

    public ItemData GetItemData(string itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId))
        {
            return null;
        }

        itemsById.TryGetValue(itemId, out ItemData item);
        return item;
    }

    public ItemData GetItemDataByLegacyType(string legacyType)
    {
        if (string.IsNullOrWhiteSpace(legacyType))
        {
            return null;
        }

        itemsByLegacyType.TryGetValue(legacyType, out ItemData item);
        return item;
    }

    public string GetItemName(ItemData item)
    {
        return item != null ? item.DisplayName : "알 수 없는 아이템";
    }

    public Sprite GetIcon(ItemData item)
    {
        return item != null && item.Icon != null ? item.Icon : defaultIcon;
    }

    public Sprite GetWorldSprite(ItemData item)
    {
        return item != null && item.WorldSprite != null
            ? item.WorldSprite
            : defaultIcon;
    }

    public int GetMaxStack(ItemData item)
    {
        return item != null ? item.MaxStack : 1;
    }
}
