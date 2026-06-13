using System.Collections.Generic;
using UnityEngine;

public class ResourceMap : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Grid grid;
    [SerializeField] private GameObject ironOreNodePrefab;
    [SerializeField] private Transform resourceParent;

    [Header("Generation Area")]
    [SerializeField] private Vector2Int minCell = new Vector2Int(-8, -4);
    [SerializeField] private Vector2Int maxCell = new Vector2Int(8, 4);

    [Header("Iron Ore Settings")]
    [SerializeField] private int ironOreCount = 15;

    private Dictionary<Vector3Int, ItemType> resourcesByCell = new Dictionary<Vector3Int, ItemType>();

    void Start()
    {
        GenerateIronOreNodes();
    }

    public bool HasResource(Vector3Int cellPosition, ItemType resourceType)
    {
        if (!resourcesByCell.ContainsKey(cellPosition))
        {
            return false;
        }

        return resourcesByCell[cellPosition] == resourceType;
    }

    public bool TryFindNearbyResourceCell(Vector3Int centerCell, int range, ItemType resourceType, out Vector3Int foundCell)
    {
        for (int x = -range; x <= range; x++)
        {
            for (int y = -range; y <= range; y++)
            {
                Vector3Int checkCell = new Vector3Int(centerCell.x + x, centerCell.y + y, centerCell.z);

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

    private void GenerateIronOreNodes()
    {
        if (grid == null)
        {
            Debug.LogWarning("ResourceMap에 Grid가 연결되어 있지 않습니다.");
            return;
        }

        if (ironOreNodePrefab == null)
        {
            Debug.LogWarning("IronOreNode 프리팹이 연결되어 있지 않습니다.");
            return;
        }

        int width = maxCell.x - minCell.x + 1;
        int height = maxCell.y - minCell.y + 1;
        int maxPossibleCount = width * height;
        int targetCount = Mathf.Min(ironOreCount, maxPossibleCount);

        int createdCount = 0;
        int attemptCount = 0;
        int maxAttempts = targetCount * 20;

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

            CreateIronOreNode(cellPosition);

            createdCount++;
        }

        Debug.Log("철광석 생성 완료: " + createdCount + "개");
    }

    private void CreateIronOreNode(Vector3Int cellPosition)
    {
        resourcesByCell.Add(cellPosition, ItemType.IronOre);

        Vector3 worldPosition = grid.GetCellCenterWorld(cellPosition);
        worldPosition.z = 0f;

        GameObject oreNode = Instantiate(ironOreNodePrefab, worldPosition, Quaternion.identity, resourceParent);
        oreNode.name = "IronOreNode " + cellPosition;
    }
}