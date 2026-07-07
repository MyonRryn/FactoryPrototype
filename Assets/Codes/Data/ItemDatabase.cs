using System.Collections.Generic;
using UnityEngine;

public class ItemDatabase : MonoBehaviour
{
    public static ItemDatabase Instance { get; private set; }

    [Header("Item Data")]
    [SerializeField] private List<ItemData> items = new List<ItemData>();
    [SerializeField] private Sprite defaultIcon;

    private Dictionary<ItemType, ItemData> itemMap = new Dictionary<ItemType, ItemData>();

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

        for (int i = 0; i < items.Count; i++)
        {
            ItemData itemData = items[i];

            if (itemData == null)
            {
                continue;
            }

            if (itemMap.ContainsKey(itemData.itemType))
            {
                Debug.LogWarning("중복된 ItemType이 ItemDatabase에 등록되어 있어: " + itemData.itemType);
                continue;
            }

            itemMap.Add(itemData.itemType, itemData);
        }
    }

    public ItemData GetItemData(ItemType itemType)
    {
        if (itemMap.TryGetValue(itemType, out ItemData itemData))
        {
            return itemData;
        }

        return null;
    }

    public string GetItemName(ItemType itemType)
    {
        ItemData itemData = GetItemData(itemType);

        if (itemData == null)
        {
            return itemType.ToString();
        }

        return itemData.DisplayName;
    }

    public Sprite GetIcon(ItemType itemType)
    {
        ItemData itemData = GetItemData(itemType);

        if (itemData != null && itemData.icon != null)
        {
            return itemData.icon;
        }

        return defaultIcon;
    }

    public int GetMaxStack(ItemType itemType)
    {
        ItemData itemData = GetItemData(itemType);

        if (itemData == null)
        {
            return 999;
        }

        return Mathf.Max(1, itemData.maxStack);
    }
}
