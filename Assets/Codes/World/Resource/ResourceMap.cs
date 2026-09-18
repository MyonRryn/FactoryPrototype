using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 광물 셀과 실제 광물 오브젝트를 관리해.
/// 채굴, 채굴기, 상호작용 UI 등 다른 시스템은 이 클래스만 조회하면 돼.
///
/// 광물의 배치 규칙과 시드는 SeededOreGenerator가 담당해.
/// </summary>
public class ResourceMap : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Grid grid;
    [SerializeField] private Transform resourceParent;

    private readonly Dictionary<Vector3Int, ItemData> resourcesByCell =
        new Dictionary<Vector3Int, ItemData>();

    private readonly Dictionary<Vector3Int, Transform> resourceTransformsByCell =
        new Dictionary<Vector3Int, Transform>();

    public Grid Grid => grid;
    public int ResourceCount => resourcesByCell.Count;

    public bool HasResource(Vector3Int cellPosition, ItemData resourceItem)
    {
        return resourcesByCell.TryGetValue(
            NormalizeCell(cellPosition),
            out ItemData foundType
        ) && ItemDataIdentity.Same(foundType, resourceItem);
    }

    public bool HasAnyResource(Vector3Int cellPosition)
    {
        return resourcesByCell.ContainsKey(NormalizeCell(cellPosition));
    }

    public bool TryGetResourceItem(
        Vector3Int cellPosition,
        out ItemData resourceItem
    )
    {
        return resourcesByCell.TryGetValue(
            NormalizeCell(cellPosition),
            out resourceItem
        );
    }

    public bool TryFindNearbyResourceCell(
        Vector3Int centerCell,
        int range,
        ItemData resourceItem,
        out Vector3Int foundCell
    )
    {
        centerCell = NormalizeCell(centerCell);
        range = Mathf.Max(0, range);

        for (int x = -range; x <= range; x++)
        {
            for (int y = -range; y <= range; y++)
            {
                Vector3Int checkCell = new Vector3Int(
                    centerCell.x + x,
                    centerCell.y + y,
                    0
                );

                if (HasResource(checkCell, resourceItem))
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
        out ItemData foundResourceType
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
        out ItemData foundResourceType
    )
    {
        centerCell = NormalizeCell(centerCell);
        range = Mathf.Max(0, range);

        foundCell = Vector3Int.zero;
        foundResourceType = default;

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
        cellPosition = NormalizeCell(cellPosition);

        if (resourceTransformsByCell.TryGetValue(
                cellPosition,
                out Transform resourceTransform
            ) &&
            resourceTransform != null)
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

            worldPosition =
                resourceTransform.position + Vector3.up * 0.65f;

            return true;
        }

        if (grid != null && resourcesByCell.ContainsKey(cellPosition))
        {
            worldPosition =
                grid.GetCellCenterWorld(cellPosition) + Vector3.up * 0.65f;

            return true;
        }

        worldPosition = Vector3.zero;
        return false;
    }

    /// <summary>
    /// SeededOreGenerator가 확정한 광물 셀을 실제 맵에 등록하고 생성해.
    /// 이미 다른 광물이 있는 셀에는 생성하지 않아.
    /// </summary>
    public bool TryCreateResourceNode(
        Vector3Int cellPosition,
        ItemData resourceItem,
        GameObject nodePrefab
    )
    {
        cellPosition = NormalizeCell(cellPosition);

        if (grid == null)
        {
            Debug.LogWarning("ResourceMap에 Grid가 연결되어 있지 않아.");
            return false;
        }

        if (nodePrefab == null)
        {
            Debug.LogWarning(
                resourceItem + " 노드 프리팹이 연결되어 있지 않아."
            );
            return false;
        }

        if (resourcesByCell.ContainsKey(cellPosition))
        {
            return false;
        }

        Vector3 worldPosition = grid.GetCellCenterWorld(cellPosition);
        worldPosition.z = 0f;

        GameObject resourceNode = Instantiate(
            nodePrefab,
            worldPosition,
            Quaternion.identity,
            resourceParent
        );

        resourceNode.name = resourceItem + " Node " + cellPosition;

        resourcesByCell.Add(cellPosition, resourceItem);
        resourceTransformsByCell.Add(
            cellPosition,
            resourceNode.transform
        );

        return true;
    }

    /// <summary>
    /// 특정 셀의 광물을 맵과 오브젝트 양쪽에서 제거해.
    /// 광물이 고갈되는 구조를 만들 때도 사용할 수 있어.
    /// </summary>
    public bool RemoveResourceNode(Vector3Int cellPosition)
    {
        cellPosition = NormalizeCell(cellPosition);

        if (!resourcesByCell.Remove(cellPosition))
        {
            return false;
        }

        if (resourceTransformsByCell.TryGetValue(
                cellPosition,
                out Transform resourceTransform
            ))
        {
            resourceTransformsByCell.Remove(cellPosition);

            if (resourceTransform != null)
            {
                DestroyObject(resourceTransform.gameObject);
            }
        }

        return true;
    }

    /// <summary>
    /// 생성된 모든 광물과 내부 조회 데이터를 초기화해.
    /// 시드를 바꿔 재생성할 때 사용해.
    /// </summary>
    [ContextMenu("Clear Resources")]
    public void ClearResources()
    {
        foreach (
            KeyValuePair<Vector3Int, Transform> pair
            in resourceTransformsByCell
        )
        {
            if (pair.Value != null)
            {
                DestroyObject(pair.Value.gameObject);
            }
        }

        resourcesByCell.Clear();
        resourceTransformsByCell.Clear();
    }

    /// <summary>
    /// 기존 코드에서 ResourceMap.GenerateResources()를 호출하고 있다면
    /// 같은 오브젝트의 SeededOreGenerator로 전달해.
    /// </summary>
    public void GenerateResources()
    {
        SeededOreGenerator generator =
            GetComponent<SeededOreGenerator>();

        if (generator == null)
        {
            Debug.LogWarning(
                "ResourceMap과 같은 오브젝트에 " +
                "SeededOreGenerator가 없어."
            );
            return;
        }

        generator.Generate();
    }

    private static Vector3Int NormalizeCell(Vector3Int cellPosition)
    {
        return new Vector3Int(
            cellPosition.x,
            cellPosition.y,
            0
        );
    }

    private static void DestroyObject(GameObject target)
    {
        if (target == null)
        {
            return;
        }

        if (Application.isPlaying)
        {
            Object.Destroy(target);
        }
        else
        {
            Object.DestroyImmediate(target);
        }
    }
}