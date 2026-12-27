using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class FloatingItemIconSpawner : MonoBehaviour
{

    [Header("References")]
    [SerializeField] private FloatingItemIcon floatingIconPrefab;
    [SerializeField] private Transform spawnTarget;

    [Header("Icon Data")]

    [Tooltip("정확한 아이콘을 찾지 못했을 때만 사용하는 최종 대체 이미지야.")]
    [SerializeField] private Sprite defaultIconSprite;

    [Tooltip("꺼두면 아이콘을 찾지 못했을 때 잘못된 기본 이미지를 띄우지 않아.")]
    [SerializeField] private bool useDefaultIconWhenMissing;

    [Header("Spawn Settings")]
    [SerializeField] private Vector3 spawnOffset = new Vector3(0f, 0.8f, 0f);
    [SerializeField] private float randomXRange = 0.15f;

    private readonly Dictionary<ItemData, Sprite> catalogIconCache =
        new Dictionary<ItemData, Sprite>(ItemDataComparer.Instance);

    private bool hasBuiltCatalogCache;

    public void Spawn(ItemData itemType)
    {
        if (floatingIconPrefab == null)
        {
            Debug.LogWarning("Floating Icon Prefab이 연결되어 있지 않아.", this);
            return;
        }

        if (spawnTarget == null)
        {
            Debug.LogWarning("Spawn Target이 연결되어 있지 않아.", this);
            return;
        }

        Sprite iconSprite = GetIconSprite(itemType);

        if (iconSprite == null)
        {
            Debug.LogWarning(
                $"{itemType}의 FloatingItem 아이콘을 찾지 못했어. " +
                "ItemDatabase 또는 Resources/MOTE/ItemCatalog의 아이콘 연결을 확인해.",
                this
            );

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

        Scene ownerScene = spawnTarget.gameObject.scene;
        if (ownerScene.isLoaded && icon.gameObject.scene != ownerScene)
            SceneManager.MoveGameObjectToScene(icon.gameObject, ownerScene);
        if (WorldLayerController.IsSurfaceScene(ownerScene))
        {
            foreach (Renderer renderer in icon.GetComponentsInChildren<Renderer>(true))
                WorldLayerController.MarkSurfaceVisual(renderer.gameObject);
        }
        icon.Initialize(iconSprite);
    }

    private Sprite GetIconSprite(ItemData itemType)
    {
        if (itemType != null)
        {
            Sprite directIcon = itemType.Icon != null
                ? itemType.Icon
                : itemType.WorldSprite;

            if (directIcon != null)
            {
                return directIcon;
            }
        }

        // 직접 참조에 아이콘이 없으면 ItemDatabase에서 한 번 더 찾아.
        if (ItemDatabase.Instance != null)
        {
            ItemData itemData = ItemDatabase.Instance.GetItemData(itemType);

            if (itemData != null)
            {
                Sprite dataIcon = itemData.Icon != null
                    ? itemData.Icon
                    : itemData.WorldSprite;

                if (dataIcon != null)
                {
                    return dataIcon;
                }
            }
        }

        if (itemType == null)
        {
            return useDefaultIconWhenMissing ? defaultIconSprite : null;
        }

        // 씬에 ItemDatabase가 없거나 아직 초기화되지 않은 경우를 위한 보조 경로야.
        BuildCatalogIconCacheIfNeeded();

        if (catalogIconCache.TryGetValue(itemType, out Sprite catalogIcon) &&
            catalogIcon != null)
        {
            return catalogIcon;
        }

        return useDefaultIconWhenMissing ? defaultIconSprite : null;
    }

    private void BuildCatalogIconCacheIfNeeded()
    {
        if (hasBuiltCatalogCache)
        {
            return;
        }

        hasBuiltCatalogCache = true;
        catalogIconCache.Clear();

        ItemCatalog catalog = Resources.Load<ItemCatalog>("MOTE/ItemCatalog");

        if (catalog == null || catalog.Items == null)
        {
            return;
        }

        for (int i = 0; i < catalog.Items.Count; i++)
        {
            ItemData itemData = catalog.Items[i];

            if (itemData == null)
            {
                continue;
            }

            Sprite icon = itemData.Icon != null
                ? itemData.Icon
                : itemData.WorldSprite;

            if (icon != null)
            {
                catalogIconCache[itemData] = icon;
            }
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        randomXRange = Mathf.Max(0f, randomXRange);
        hasBuiltCatalogCache = false;
    }
#endif
}

