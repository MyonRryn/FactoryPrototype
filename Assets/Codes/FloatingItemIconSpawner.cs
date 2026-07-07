using System.Collections.Generic;
using UnityEngine;

public class FloatingItemIconSpawner : MonoBehaviour
{
    [System.Serializable]
    private class ItemIconEntry
    {
        public ItemType itemType;
        public Sprite iconSprite;
    }

    [Header("References")]
    [SerializeField] private FloatingItemIcon floatingIconPrefab;
    [SerializeField] private Transform spawnTarget;

    [Header("Icon Data")]
    [SerializeField] private List<ItemIconEntry> itemIcons = new List<ItemIconEntry>();
    [SerializeField] private Sprite defaultIconSprite;

    [Header("Spawn Settings")]
    [SerializeField] private Vector3 spawnOffset = new Vector3(0f, 0.8f, 0f);
    [SerializeField] private float randomXRange = 0.15f;

    public void Spawn(ItemType itemType)
    {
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

        Sprite iconSprite = GetIconSprite(itemType);

        if (iconSprite == null)
        {
            Debug.LogWarning(itemType + " 아이콘 Sprite가 없어.");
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

    private Sprite GetIconSprite(ItemType itemType)
    {
        for (int i = 0; i < itemIcons.Count; i++)
        {
            if (itemIcons[i].itemType == itemType)
            {
                return itemIcons[i].iconSprite;
            }
        }

        if (ItemDatabase.Instance != null)
        {
            Sprite databaseIcon = ItemDatabase.Instance.GetIcon(itemType);

            if (databaseIcon != null)
            {
                return databaseIcon;
            }
        }

        return defaultIconSprite;
    }
}