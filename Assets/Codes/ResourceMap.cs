using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

public class ResourceMap : MonoBehaviour
{
    [System.Serializable]
    private class ResourceSpawnEntry
    {
        public ItemData item;

        [FormerlySerializedAs("resourceType")]
        [SerializeField, HideInInspector] private ItemType legacyResourceType = ItemType.IronOre;

        public GameObject nodePrefab;
        public int count = 10;

        public ItemData ResolveItem()
        {
            return LegacyItemReference.Resolve(item, legacyResourceType);
        }
    }

    [Header("References")]
    [SerializeField] private Grid grid;
    [SerializeField] private Transform resourceParent;

    [Header("Generation Area")]
    [SerializeField] private Vector2Int minCell = new Vector2Int(-8, -4);
    [SerializeField] private Vector2Int maxCell = new Vector2Int(8, 4);

    [Header("Resource Settings")]
    [SerializeField] private List<ResourceSpawnEntry> resourcesToSpawn = new List<ResourceSpawnEntry>();

    private readonly Dictionary<Vector3Int, ItemData> resourcesByCell =
        new Dictionary<Vector3Int, ItemData>();

    private void Start()
    {
        GenerateResources();
    }

    public bool HasResource(Vector3Int cellPosition, ItemData item)
    {
        return item != null &&
            resourcesByCell.TryGetValue(cellPosition, out ItemData storedItem) &&
            ItemDataIdentity.Same(storedItem, item);
    }

    public bool HasAnyResource(Vector3Int cellPosition)
    {
        return resourcesByCell.ContainsKey(cellPosition);
    }

    public bool TryGetResourceType(Vector3Int cellPosition, out ItemData item)
    {
        return resourcesByCell.TryGetValue(cellPosition, out item);
    }

    public bool TryFindNearbyResourceCell(
        Vector3Int centerCell,
        int range,
        ItemData item,
        out Vector3Int foundCell
    )
    {
        if (item == null)
        {
            foundCell = Vector3Int.zero;
            return false;
        }

        for (int x = -range; x <= range; x++)
        {
            for (int y = -range; y <= range; y++)
            {
                Vector3Int checkCell = new Vector3Int(
                    centerCell.x + x,
                    centerCell.y + y,
                    centerCell.z
                );

                if (HasResource(checkCell, item))
                {
                    foundCell = checkCell;
                    return true;
                }
            }
        }

        foundCell = Vector3Int.zero;
        return false;
    }

    public bool TryFindClosestResourceCell(
        Vector3Int centerCell,
        int range,
        out Vector3Int foundCell,
        out ItemData foundItem
    )
    {
        foundCell = Vector3Int.zero;
        foundItem = null;

        bool hasFoundResource = false;
        int bestDistanceSqr = int.MaxValue;

        foreach (KeyValuePair<Vector3Int, ItemData> resource in resourcesByCell)
        {
            Vector3Int resourceCell = resource.Key;
            int dx = resourceCell.x - centerCell.x;
            int dy = resourceCell.y - centerCell.y;

            if (Mathf.Abs(dx) > range || Mathf.Abs(dy) > range)
            {
                continue;
            }

            int distanceSqr = dx * dx + dy * dy;

            if (!hasFoundResource || distanceSqr < bestDistanceSqr)
            {
                hasFoundResource = true;
                bestDistanceSqr = distanceSqr;
                foundCell = resourceCell;
                foundItem = resource.Value;
            }
        }

        return hasFoundResource;
    }

    private void GenerateResources()
    {
        if (grid == null)
        {
            Debug.LogWarning("ResourceMap에 Grid가 연결되어 있지 않아.");
            return;
        }

        resourcesByCell.Clear();

        for (int i = 0; i < resourcesToSpawn.Count; i++)
        {
            GenerateResourceNodes(resourcesToSpawn[i]);
        }
    }

    private void GenerateResourceNodes(ResourceSpawnEntry entry)
    {
        if (entry == null)
        {
            return;
        }

        ItemData item = entry.ResolveItem();

        if (item == null)
        {
            Debug.LogWarning("ResourceMap 항목에 ItemData가 연결되어 있지 않아.");
            return;
        }

        if (entry.nodePrefab == null)
        {
            Debug.LogWarning(item + " 노드 프리팹이 연결되어 있지 않아.");
            return;
        }

        int width = maxCell.x - minCell.x + 1;
        int height = maxCell.y - minCell.y + 1;
        int maxPossibleCount = width * height;
        int targetCount = Mathf.Min(Mathf.Max(0, entry.count), maxPossibleCount);

        int createdCount = 0;
        int attemptCount = 0;
        int maxAttempts = Mathf.Max(1, targetCount * 30);

        while (createdCount < targetCount && attemptCount < maxAttempts)
        {
            attemptCount++;

            int x = Random.Range(minCell.x, maxCell.x + 1);
            int y = Random.Range(minCell.y, maxCell.y + 1);
            Vector3Int cellPosition = new Vector3Int(x, y, 0);

            if (resourcesByCell.ContainsKey(cellPosition))
            {
                continue;
            }

            CreateResourceNode(cellPosition, item, entry.nodePrefab);
            createdCount++;
        }

        Debug.Log(item + " 생성 완료: " + createdCount + "개");
    }

    private void CreateResourceNode(
        Vector3Int cellPosition,
        ItemData item,
        GameObject nodePrefab
    )
    {
        resourcesByCell.Add(cellPosition, item);

        Vector3 worldPosition = grid.GetCellCenterWorld(cellPosition);
        worldPosition.z = 0f;

        GameObject resourceNode = Instantiate(
            nodePrefab,
            worldPosition,
            Quaternion.identity,
            resourceParent
        );

        resourceNode.name = item.DisplayName + " Node " + cellPosition;
    }
}
