#if UNITY_EDITOR
using UnityEngine;

public partial class BuildingPlacer
{
    // Play-mode developer fixture only. Every tile takes the normal validated
    // placement path; no research/cost, no refunds, no replacement of user buildings.
    public bool EditorPlaceStressBuilding(BuildingData recipe, Vector3Int cell, out BuildingInstance instance)
    {
        instance = null;
        if (!Application.isPlaying || recipe == null || recipe.Prefab == null ||
            grid == null || playerInventory == null || IsHubRecipe(recipe)) return false;

        var footprint = GetBuildingFootprint(cell, recipe.FootprintSize, 0);
        foreach (Vector3Int tile in footprint)
            if (placedBuildings.ContainsKey(tile)) return false;

        if (!CanPlaceBuildingAt(recipe, cell, footprint, false, 0, PipeShape.Linear,
                validateWaterTopology: true, checkCost: false))
            return false;

        bool previous = developerBuildMode;
        try
        {
            developerBuildMode = true;
            PlaceBuilding(recipe, cell, footprint, 0, PipeShape.Linear, false);
            return placedBuildings.TryGetValue(cell, out instance);
        }
        finally
        {
            developerBuildMode = previous;
        }
    }

    // Seed ONLY the newly placed fixture tiles, deliberately bypassing the source
    // machine to exercise the real conveyor/pipe transport even before wiring.
    public bool EditorSeedStressBuilding(BuildingInstance instance, ItemOnBelt prefab, ItemData itemData)
    {
        if (!Application.isPlaying || instance == null) return false;

        if (instance.TryGetComponent<ConveyorTransport>(out var belt) &&
            prefab != null && itemData != null && !belt.HasItem())
        {
            ItemOnBelt item = Instantiate(prefab);
            item.Initialize(itemData, itemData.Icon != null ? itemData.Icon : itemData.WorldSprite);
            if (belt.TryReceiveFromDirection(item, belt.InputMoveDirection))
                return true;
            Destroy(item.gameObject);
            return false;
        }

        if (waterNodes.TryGetValue(instance.CellPosition, out var node) && node.pipe != null &&
            node.Space > 0)
        {
            node.packets.Enqueue(Vector3Int.zero);
            return true;
        }
        return false;
    }

    public Vector2Int EditorStressCameraCell()
    {
        if (grid == null || Camera.main == null) return Vector2Int.zero;
        Vector3 world = Camera.main.transform.position;
        world.z = 0f;
        Vector3Int cell = grid.WorldToCell(world);
        return new Vector2Int(cell.x, cell.y);
    }
}
#endif
