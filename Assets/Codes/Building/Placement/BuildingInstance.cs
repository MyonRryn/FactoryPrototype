using System.Collections.Generic;
using UnityEngine;

public class BuildingInstance : MonoBehaviour
{
    public Vector3Int CellPosition { get; private set; }
    public IReadOnlyList<Vector3Int> OccupiedCells => occupiedCells;
    public IReadOnlyList<ItemAmount> BuildCosts => buildCosts;
    public int RotationIndex { get; private set; }
    public BuildingData BuildingData { get; private set; }

    private List<Vector3Int> occupiedCells = new List<Vector3Int>();
    private List<ItemAmount> buildCosts = new List<ItemAmount>();

    public void Initialize(
        Vector3Int cellPosition,
        List<Vector3Int> occupiedCells,
        BuildingData buildingData,
        int rotationIndex,
        bool paid = true
    )
    {
        CellPosition = cellPosition;
        BuildingData = buildingData;
        RotationIndex = rotationIndex;
        this.occupiedCells = occupiedCells != null
            ? new List<Vector3Int>(occupiedCells)
            : new List<Vector3Int> { cellPosition };
        buildCosts = CloneItemAmounts(paid && buildingData != null ? buildingData.Costs : null);
    }

    // Expanding a pipe changes its artwork/ports without rebuilding the paid instance.
    internal void UpdatePipeRotation(int rotationIndex)
    {
        RotationIndex = PipeTopology.NormalizeRotation(rotationIndex);
    }

    public List<ItemAmount> CreateRefundItems(float refundRate)
    {
        List<ItemAmount> result = new List<ItemAmount>();
        float clampedRate = Mathf.Clamp01(refundRate);

        for (int i = 0; i < buildCosts.Count; i++)
        {
            ItemAmount cost = buildCosts[i];

            if (cost == null || cost.item == null || cost.amount <= 0)
            {
                continue;
            }

            int refundAmount = Mathf.FloorToInt(cost.amount * clampedRate);

            if (refundAmount <= 0)
            {
                continue;
            }

            result.Add(new ItemAmount
            {
                item = cost.item,
                amount = refundAmount
            });
        }

        return result;
    }

    private static List<ItemAmount> CloneItemAmounts(IReadOnlyList<ItemAmount> source)
    {
        List<ItemAmount> result = new List<ItemAmount>();

        if (source == null)
        {
            return result;
        }

        for (int i = 0; i < source.Count; i++)
        {
            ItemAmount entry = source[i];

            if (entry == null || entry.item == null || entry.amount <= 0)
            {
                continue;
            }

            result.Add(new ItemAmount
            {
                item = entry.item,
                amount = entry.amount
            });
        }

        return result;
    }
}
