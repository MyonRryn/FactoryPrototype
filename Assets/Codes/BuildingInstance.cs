using System.Collections.Generic;
using UnityEngine;

public class BuildingInstance : MonoBehaviour
{
    public Vector3Int CellPosition { get; private set; }
    public IReadOnlyList<Vector3Int> OccupiedCells => occupiedCells;
    public ItemData CostItemType { get; private set; }
    public int CostAmount { get; private set; }
    public int RotationIndex { get; private set; }

    private List<Vector3Int> occupiedCells = new List<Vector3Int>();

    public void Initialize(Vector3Int cellPosition, ItemData costItemType, int costAmount)
    {
        List<Vector3Int> cells = new List<Vector3Int>();
        cells.Add(cellPosition);

        Initialize(cellPosition, cells, costItemType, costAmount, 0);
    }

    public void Initialize(
        Vector3Int cellPosition,
        List<Vector3Int> occupiedCells,
        ItemData costItemType,
        int costAmount,
        int rotationIndex
    )
    {
        CellPosition = cellPosition;
        CostItemType = costItemType;
        CostAmount = costAmount;
        RotationIndex = rotationIndex;

        this.occupiedCells = new List<Vector3Int>(occupiedCells);
    }
}