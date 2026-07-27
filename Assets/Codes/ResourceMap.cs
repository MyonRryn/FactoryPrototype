using System.Collections.Generic;
using UnityEngine;

public class ResourceMap : MonoBehaviour
{
    [System.Serializable]
    private class ResourceSpawnEntry
    {
        public ItemType resourceType;
        public GameObject nodePrefab;
        public int count = 10;
    }

    [Header("References")]
    [SerializeField] private Grid grid;
    [SerializeField] private Transform resourceParent;

    [Header("Generation Area")]
    [SerializeField] private Vector2Int minCell = new Vector2Int(-8, -4);
    [SerializeField] private Vector2Int maxCell = new Vector2Int(8, 4);

    [Header("Resource Settings")]
    [SerializeField] private List<ResourceSpawnEntry> resourcesToSpawn = new List<ResourceSpawnEntry>();

    private Dictionary<Vector3Int, ItemType> resourcesByCell = new Dictionary<Vector3Int, ItemType>();
    private Dictionary<Vector3Int, Transform> resourceTransformsByCell = new Dictionary<Vector3Int, Transform>();

    private void Start()
    {
        GenerateResources();
    }

    public bool HasResource(Vector3Int cellPosition, ItemType resourceType)
    {
        if (!resourcesByCell.ContainsKey(cellPosition))
        {
            return false;
        }

        return resourcesByCell[cellPosition] == resourceType;
    }

    public bool HasAnyResource(Vector3Int cellPosition)
    {
        return resourcesByCell.ContainsKey(cellPosition);
    }

    public bool TryGetResourceType(Vector3Int cellPosition, out ItemType resourceType)
    {
        if (resourcesByCell.TryGetValue(cellPosition, out resourceType))
        {
            return true;
        }

        resourceType = default;
        return false;
    }

    public bool TryFindNearbyResourceCell(
        Vector3Int centerCell,
        int range,
        ItemType resourceType,
        out Vector3Int foundCell
    )
    {
        for (int x = -range; x <= range; x++)
        {
            for (int y = -range; y <= range; y++)
            {
                Vector3Int checkCell = new Vector3Int(
                    centerCell.x + x,
                    centerCell.y + y,
                    centerCell.z
                );

                if (HasResource(checkCell, resourceType))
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
        out ItemType foundResourceType
    )
    {
        return TryFindClosestResourceCell(
            centerCell,
            range,
            null,
            out foundCell,
            out foundResourceType
        );
    }

    /// <summary>
    /// 추가 조건을 통과하는 자원 중 가장 가까운 셀을 찾아.
    /// 예를 들어 건물이 점유한 셀을 제외할 때 사용할 수 있어.
    /// </summary>
    public bool TryFindClosestResourceCell(
        Vector3Int centerCell,
        int range,
        System.Predicate<Vector3Int> cellFilter,
        out Vector3Int foundCell,
        out ItemType foundResourceType
    )
    {
        foundCell = Vector3Int.zero;
        foundResourceType = default;

        bool hasFoundResource = false;
        int bestDistanceSqr = int.MaxValue;

        foreach (KeyValuePair<Vector3Int, ItemType> resource in resourcesByCell)
        {
            Vector3Int resourceCell = resource.Key;

            int dx = resourceCell.x - centerCell.x;
            int dy = resourceCell.y - centerCell.y;

            if (Mathf.Abs(dx) > range || Mathf.Abs(dy) > range)
            {
                continue;
            }

            if (cellFilter != null && !cellFilter(resourceCell))
            {
                continue;
            }

            int distanceSqr = dx * dx + dy * dy;

            if (!hasFoundResource || distanceSqr < bestDistanceSqr)
            {
                hasFoundResource = true;
                bestDistanceSqr = distanceSqr;
                foundCell = resourceCell;
                foundResourceType = resource.Value;
            }
        }

        return hasFoundResource;
    }

    public bool TryGetResourcePromptWorldPosition(
        Vector3Int cellPosition,
        out Vector3 worldPosition
    )
    {
        if (resourceTransformsByCell.TryGetValue(
            cellPosition,
            out Transform resourceTransform
        ) && resourceTransform != null)
        {
            SpriteRenderer spriteRenderer =
                resourceTransform.GetComponentInChildren<SpriteRenderer>();

            if (spriteRenderer != null)
            {
                Bounds bounds = spriteRenderer.bounds;
                worldPosition = new Vector3(
                    bounds.center.x,
                    bounds.max.y + 0.15f,
                    resourceTransform.position.z
                );

                return true;
            }

            worldPosition = resourceTransform.position + Vector3.up * 0.65f;
            return true;
        }

        if (grid != null && resourcesByCell.ContainsKey(cellPosition))
        {
            worldPosition = grid.GetCellCenterWorld(cellPosition) + Vector3.up * 0.65f;
            return true;
        }

        worldPosition = Vector3.zero;
        return false;
    }

    private void GenerateResources()
    {
        if (grid == null)
        {
            Debug.LogWarning("ResourceMap에 Grid가 연결되어 있지 않아.");
            return;
        }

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

        if (entry.nodePrefab == null)
        {
            Debug.LogWarning(entry.resourceType + " 노드 프리팹이 연결되어 있지 않아.");
            return;
        }

        int width = maxCell.x - minCell.x + 1;
        int height = maxCell.y - minCell.y + 1;
        int maxPossibleCount = width * height;
        int targetCount = Mathf.Min(entry.count, maxPossibleCount);

        int createdCount = 0;
        int attemptCount = 0;
        int maxAttempts = targetCount * 30;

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

            CreateResourceNode(cellPosition, entry.resourceType, entry.nodePrefab);

            createdCount++;
        }

        Debug.Log(entry.resourceType + " 생성 완료: " + createdCount + "개");
    }

    private void CreateResourceNode(Vector3Int cellPosition, ItemType resourceType, GameObject nodePrefab)
    {
        resourcesByCell.Add(cellPosition, resourceType);

        Vector3 worldPosition = grid.GetCellCenterWorld(cellPosition);
        worldPosition.z = 0f;

        GameObject resourceNode = Instantiate(
            nodePrefab,
            worldPosition,
            Quaternion.identity,
            resourceParent
        );

        resourceNode.name = resourceType + " Node " + cellPosition;
        resourceTransformsByCell[cellPosition] = resourceNode.transform;
    }
}