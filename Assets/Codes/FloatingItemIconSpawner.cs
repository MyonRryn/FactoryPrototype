using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

public class FloatingItemIconSpawner : MonoBehaviour
{
    [System.Serializable]
    private class ItemIconEntry
    {
        public ItemData item;

        [FormerlySerializedAs("itemType")]
        [SerializeField, HideInInspector] private ItemType legacyItemType;

        public Sprite iconSprite;

        public ItemData ResolveItem()
        {
            return LegacyItemReference.Resolve(item, legacyItemType);
        }
    }

    [Header("References")]
    [SerializeField] private FloatingItemIcon floatingIconPrefab;
    [SerializeField] private Transform spawnTarget;

    [Header("Optional Icon Overrides")]
    [SerializeField] private List<ItemIconEntry> itemIcons = new List<ItemIconEntry>();
    [SerializeField] private Sprite defaultIconSprite;

    [Header("Spawn Settings")]
    [SerializeField] private Vector3 spawnOffset = new Vector3(0f, 0.8f, 0f);
    [SerializeField] private float randomXRange = 0.15f;

    public void Spawn(ItemData item)
    {
        if (item == null)
        {
            return;
        }

        if (floatingIconPrefab == null)
        {
            Debug.LogWarning("Floating Icon Prefab이 연결되어 있지 않아.");
            return;
        }

        if (spawnTarget == null)
        {
            Debug.LogWarning("Spawn Target이 연결되어 있지 않아.");
            return;
        }

        Sprite iconSprite = GetIconSprite(item);

        if (iconSprite == null)
        {
            Debug.LogWarning(item + " 아이콘 Sprite가 없어.");
            return;
        }

        Vector3 randomOffset = new Vector3(
            Random.Range(-randomXRange, randomXRange),
            0f,
            0f
        );

        Vector3 spawnPosition = spawnTarget.position + spawnOffset + randomOffset;

        FloatingItemIcon icon = Instantiate(
            floatingIconPrefab,
            spawnPosition,
            Quaternion.identity
        );

        icon.Initialize(iconSprite);
    }

    private Sprite GetIconSprite(ItemData item)
    {
        for (int i = 0; i < itemIcons.Count; i++)
        {
            ItemIconEntry entry = itemIcons[i];

            if (entry != null && ItemDataIdentity.Same(entry.ResolveItem(), item) && entry.iconSprite != null)
            {
                return entry.iconSprite;
            }
        }

        if (item.Icon != null)
        {
            return item.Icon;
        }

        if (ItemDatabase.Instance != null)
        {
            return ItemDatabase.Instance.GetIcon(item);
        }

        return defaultIconSprite;
    }
}
