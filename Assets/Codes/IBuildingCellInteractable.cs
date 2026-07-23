using UnityEngine;

public interface IBuildingCellInteractable
{
    bool TryInteractAtCell(
        Vector3Int worldCell,
        PlayerInventory playerInventory
    );
}
