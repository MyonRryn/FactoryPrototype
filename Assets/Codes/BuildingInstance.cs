using UnityEngine;

public class BuildingInstance : MonoBehaviour
{
    public Vector3Int CellPosition { get; private set; }
    public ItemType CostItemType { get; private set; }
    public int CostAmount { get; private set; }

    public void Initialize(Vector3Int cellPosition, ItemType costItemType, int costAmount)
    {
        CellPosition = cellPosition;
        CostItemType = costItemType;
        CostAmount = costAmount;
    }
}