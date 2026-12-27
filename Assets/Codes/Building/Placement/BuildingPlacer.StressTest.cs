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

    // Mixed fixtures use the same placement path and own every temporary terrain edit.
    public bool EditorMixedAreaFree(Vector3Int start, int width, int height)
    {
        if (!Application.isPlaying || WorldLayerController.IsSurface || grid == null || resourceMap == null ||
            lakes == null || runtimeWaterTile == null) return false;
        var player = FindFirstObjectByType<PlayerMovement>();
        var playerCell = player != null ? grid.WorldToCell(player.transform.position) : new Vector3Int(int.MinValue, int.MinValue, 0);
        for (int x = -1; x <= width; x++)
        for (int y = -1; y <= height; y++)
        {
            var cell = start + new Vector3Int(x, y, 0);
            if (placedBuildings.ContainsKey(cell) || waterCells.Contains(cell) ||
                cell == playerCell || (requireGroundTile && (groundTilemap == null || !groundTilemap.HasTile(cell))))
                return false;
        }
        return true;
    }

    public bool EditorMixedAddOre(Vector3Int cell, ItemData item, GameObject prefab, out bool created)
    {
        created = false;
        if (resourceMap == null || item == null || prefab == null) return false;
        if (resourceMap.HasAnyResource(cell)) return resourceMap.HasResource(cell, item);
        created = resourceMap.TryCreateResourceNode(cell, item, prefab);
        return created;
    }

    public bool EditorMixedAddWater(Vector3Int cell)
    {
        if (lakes == null || runtimeWaterTile == null || resourceMap == null ||
            placedBuildings.ContainsKey(cell) || waterCells.Contains(cell) ||
            resourceMap.HasAnyResource(cell)) return false;
        lakes.GetComponent<UnityEngine.Tilemaps.Tilemap>().SetTile(cell, runtimeWaterTile);
        waterCells.Add(cell);
        return true;
    }

    public void EditorMixedRemoveTerrain(Vector3Int cell, bool water)
    {
        // Do not remove terrain beneath a building the player installed later.
        if (placedBuildings.ContainsKey(cell)) return;
        if (water)
        {
            if (waterCells.Remove(cell) && lakes != null)
                lakes.GetComponent<UnityEngine.Tilemaps.Tilemap>().SetTile(cell, null);
        }
        else if (resourceMap != null) resourceMap.RemoveResourceNode(cell);
    }

    public void EditorMixedRefreshWaterCollision()
    {
        if (lakes == null) return;
        var collider = lakes.GetComponent<UnityEngine.Tilemaps.TilemapCollider2D>();
        if (collider != null) collider.ProcessTilemapChanges();
        var composite = lakes.GetComponent<CompositeCollider2D>();
        if (composite != null) composite.GenerateGeometry();
        Physics2D.SyncTransforms();
    }

    public bool EditorMixedBootstrap(FluidMachine generator, ItemData coal)
    {
        if (generator == null || !generator.TryGetComponent<BuildingInstance>(out var instance) ||
            !waterNodes.TryGetValue(instance.CellPosition, out var node) || node.machine != generator)
            return false;
        generator.EditorSeedMixedCoal(coal);
        // Only the ignition/recovery buffer is seeded. Pump and miner supply every subsequent unit.
        while (node.Space > 0) node.packets.Enqueue(Vector3Int.zero);
        int target = generator.Step(0f, node.packets.Count, node.ports[0].peer != null);
        while (node.packets.Count > target) node.packets.Dequeue();
        return true;
    }

    public bool EditorDeleteMixedBuilding(BuildingInstance instance)
    {
        if (!Application.isPlaying || instance == null ||
            !placedBuildings.TryGetValue(instance.CellPosition, out var registered) || registered != instance)
            return false;
        foreach (var cell in instance.OccupiedCells)
            if (placedBuildings.TryGetValue(cell, out var entry) && entry == instance) placedBuildings.Remove(cell);
        // Test goods must not enter the player's inventory; normal registry/graph teardown still runs.
        RemoveWater(instance, false);
        instance.gameObject.SetActive(false);
        Destroy(instance.gameObject);
        return true;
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


