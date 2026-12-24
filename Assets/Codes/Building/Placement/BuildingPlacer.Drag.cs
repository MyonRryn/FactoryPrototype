using System.Collections.Generic;
using UnityEngine;

public partial class BuildingPlacer
{
    // Drag gestures are previews until the left mouse button is released.
    private const int MaxPlacementDragCells = 256;
    private bool placementDragActive;
    private bool placementDragOverflow;
    private float nextDragPreviewTime;
    private int shownDragCostCount = -1;
    private Vector3Int placementDragMouseCell;
    private readonly List<Vector3Int> placementDragCells = new List<Vector3Int>();
    private readonly List<GameObject> placementDragGhosts = new List<GameObject>();
    private GameObject dragGhostStaging;

    private bool dismantleDragActive;
    private Vector3Int dismantleDragStart;
    private Vector3Int dismantleDragEnd;
    private readonly HashSet<BuildingInstance> dismantleDragTargets = new HashSet<BuildingInstance>();

    private struct DragSegment
    {
        public Vector3Int cell;
        public int rotation;
        public PipeShape pipeShape;
        public ConveyorPathData conveyorPath;
    }

    private bool SupportsPlacementDrag(BuildingData recipe)
    {
        return recipe != null && recipe.FootprintSize.x == 1 && recipe.FootprintSize.y == 1 &&
            (IsPipeRecipe(recipe) || IsConveyorRecipe(recipe));
    }

    private void BeginPlacementDrag()
    {
        if (!HasRequiredReferences() || Camera.main == null) return;
        ResetPlacementDrag();
        placementDragActive = true;
        placementDragMouseCell = GetMouseCellPosition();
        placementDragCells.Add(placementDragMouseCell);
    }

    private void HandlePlacementDrag(BuildingData recipe)
    {
        if (!SupportsPlacementDrag(recipe) || Camera.main == null ||
            (!Input.GetMouseButton(0) && !Input.GetMouseButtonUp(0)))
        {
            ResetPlacementDrag();
            return;
        }

        Vector3Int mouseCell = GetMouseCellPosition();
        bool changed = mouseCell != placementDragMouseCell;
        if (changed)
        {
            placementDragMouseCell = mouseCell;
            ExtendPlacementDrag(mouseCell);
        }

        if (Input.GetMouseButtonUp(0))
        {
            if (placementDragCells.Count == 1 && !placementDragOverflow)
            {
                ResetPlacementDrag();
                TryConfirmBuildingPlacement(); // R/T still apply to a normal click.
                return;
            }

            bool success = TryCommitPlacementDrag(recipe);
            ResetPlacementDrag();
            AudioManager.Play(success ? SoundType.BuildPlace : SoundType.BuildFail);
            UpdateGhost();
            return;
        }

        if (placementDragCells.Count == 1 && !placementDragOverflow)
        {
            HidePlacementDragGhosts(0);
            if (ghostObject != null) ghostObject.SetActive(true);
            UpdateGhost();
            ShowDragCost(recipe, 1);
        }
        else if (changed || Time.unscaledTime >= nextDragPreviewTime)
        {
            nextDragPreviewTime = Time.unscaledTime + 0.12f;
            UpdatePlacementDragPreview(recipe);
        }
    }

    // Follow the mouse across grid cells, filling skipped cells orthogonally.
    // Moving back over an earlier cell removes the tail rather than creating a U-turn.
    private void ExtendPlacementDrag(Vector3Int target)
    {
        placementDragOverflow = false;
        if (target.z != placementDragCells[0].z)
        {
            placementDragOverflow = true;
            return;
        }
        int existing = placementDragCells.IndexOf(target);
        if (existing >= 0)
        {
            placementDragCells.RemoveRange(existing + 1, placementDragCells.Count - existing - 1);
            return;
        }

        Vector3Int cursor = placementDragCells[placementDragCells.Count - 1];
        Vector3Int delta = target - cursor;
        // Prefer continuing the previous axis on a diagonal jump.
        bool horizontalFirst = Mathf.Abs(delta.x) >= Mathf.Abs(delta.y);
        if (delta.x != 0 && delta.y != 0 && placementDragCells.Count > 1)
        {
            Vector3Int previous = cursor - placementDragCells[placementDragCells.Count - 2];
            horizontalFirst = previous.x != 0;
        }

        while (cursor != target)
        {
            delta = target - cursor;
            bool horizontal = delta.x != 0 && (delta.y == 0 || horizontalFirst);
            Vector3Int next = cursor + (horizontal
                ? new Vector3Int(delta.x > 0 ? 1 : -1, 0, 0)
                : new Vector3Int(0, delta.y > 0 ? 1 : -1, 0));

            existing = placementDragCells.IndexOf(next);
            if (existing >= 0)
                placementDragCells.RemoveRange(existing + 1, placementDragCells.Count - existing - 1);
            else
            {
                if (placementDragCells.Count >= MaxPlacementDragCells)
                {
                    placementDragOverflow = true;
                    return;
                }
                placementDragCells.Add(next);
            }
            cursor = next;
        }
    }

    private int DragRotation(Direction direction)
    {
        for (int rotation = 0; rotation < 4; rotation++)
            if (GetDirectionFromRotationIndex(rotation) == direction) return rotation;
        return 0;
    }

    private static int DragPortBit(Vector3Int direction)
    {
        for (int i = 0; i < PipeTopology.Directions.Length; i++)
            if (PipeTopology.Directions[i] == direction) return 1 << i;
        return 0;
    }

    private bool IsCompatibleDragEndpoint(BuildingData recipe, Vector3Int cell, Vector3Int neighbor, bool first)
    {
        if (!placedBuildings.ContainsKey(cell)) return false;
        if (IsPipeRecipe(recipe))
            return (GetPipePortsAt(cell) & DragPortBit(neighbor - cell)) != 0;
        if (!TryGetDirectionFromCellToCell(first ? cell : neighbor, first ? neighbor : cell, out var direction))
            return false;
        if (!TryGetConveyorAtCell(cell, out var conveyor)) return false;
        return first ? conveyor.OutputDirection == direction : conveyor.CanReceiveFrom(direction);
    }

    private static bool TryGetDragPipeShape(int mask, out PipeShape shape, out int rotation)
    {
        // A path has two openings: opposite openings make a straight pipe,
        // perpendicular openings make a bend. T/cross remain manual T-key options.
        foreach (PipeShape candidate in new[] { PipeShape.Linear, PipeShape.Bend })
            for (int i = 0; i < 4; i++)
                if (PipeTopology.GetPortMask(candidate, i) == mask)
                {
                    shape = candidate;
                    rotation = i;
                    return true;
                }

        shape = PipeShape.Linear;
        rotation = 0;
        return false;
    }

    private bool BuildDragPlan(BuildingData recipe, out List<DragSegment> segments)
    {
        segments = new List<DragSegment>();
        if (!SupportsPlacementDrag(recipe) || placementDragCells.Count < 2 ||
            grid == null || playerInventory == null) return false;

        bool valid = !placementDragOverflow;
        bool pipe = IsPipeRecipe(recipe);
        int savedRotation = placementRotationIndex;
        PipeShape savedShape = placementPipeShape;
        int last = placementDragCells.Count - 1;
        try
        {
            for (int i = 0; i <= last; i++)
            {
                Vector3Int cell = placementDragCells[i];
                Vector3Int incoming = i > 0 ? cell - placementDragCells[i - 1]
                    : placementDragCells[1] - cell;
                Vector3Int outgoing = i < last ? placementDragCells[i + 1] - cell : incoming;

                // Existing compatible start/end tiles are anchors, not extra purchases.
                if (i == 0 && IsCompatibleDragEndpoint(recipe, cell, placementDragCells[1], true)) continue;
                if (i == last && IsCompatibleDragEndpoint(recipe, cell, placementDragCells[i - 1], false)) continue;

                var segment = new DragSegment { cell = cell, pipeShape = PipeShape.Linear };
                if (pipe)
                {
                    int mask = DragPortBit(-incoming) | DragPortBit(outgoing);
                    if (!TryGetDragPipeShape(mask, out segment.pipeShape, out segment.rotation))
                        valid = false;
                }
                else
                {
                    TryGetDirectionFromCellToCell(cell - incoming, cell, out var inputDirection);
                    TryGetDirectionFromCellToCell(cell, cell + outgoing, out var outputDirection);
                    if (i == 0)
                    {
                        // Preserve the existing first-tile auto-connection to an output
                        // building or an incoming conveyor, unless it would make a U-turn.
                        var firstPath = CalculateConveyorPathData(cell, outputDirection);
                        if (firstPath.outputDirection != outputDirection) valid = false;
                        inputDirection = firstPath.inputMoveDirection;
                    }
                    else if (TryGetForcedInputMoveDirectionFromOutputBuildings(cell, out var forced) &&
                        forced != inputDirection)
                    {
                        valid = false;
                    }
                    segment.conveyorPath = CreateConveyorPathData(inputDirection, outputDirection);
                    if (segment.conveyorPath.outputDirection != outputDirection) valid = false;
                    segment.rotation = DragRotation(outputDirection);
                }

                placementRotationIndex = segment.rotation;
                placementPipeShape = segment.pipeShape;
                if (!CanPlaceBuildingAt(recipe, cell, new List<Vector3Int> { cell }, false))
                    valid = false;
                segments.Add(segment);
            }
        }
        finally
        {
            placementRotationIndex = savedRotation;
            placementPipeShape = savedShape;
        }

        if (segments.Count == 0) return false;
        if (!developerBuildMode && !playerInventory.HasItems(GetDragCosts(recipe, segments.Count))) valid = false;
        if (pipe && WouldDragCreateWaterCycle(segments)) valid = false;
        return valid;
    }

    // The proposed route is already one connected component. Linking it twice
    // to any one existing water component, or linking nonconsecutive route tiles,
    // would create a cycle even when each individual placement looks legal.
    private bool WouldDragCreateWaterCycle(List<DragSegment> segments)
    {
        var proposed = new Dictionary<Vector3Int, int>();
        var routeIndices = new Dictionary<Vector3Int, int>();
        for (int i = 0; i < placementDragCells.Count; i++)
            routeIndices[placementDragCells[i]] = i;
        foreach (var segment in segments)
            proposed[segment.cell] = PipeTopology.GetPortMask(segment.pipeShape, segment.rotation);

        var visited = new HashSet<WaterNode>();
        var pending = new Stack<WaterNode>();
        foreach (var segment in segments)
        {
            Vector3Int cell = segment.cell;
            int mask = proposed[cell];
            for (int i = 0; i < 4; i++)
            {
                if ((mask & (1 << i)) == 0) continue;
                Vector3Int direction = PipeTopology.Directions[i];
                Vector3Int next = cell + direction;
                if (proposed.TryGetValue(next, out int nextMask))
                {
                    if ((nextMask & DragPortBit(-direction)) != 0 &&
                        Mathf.Abs(routeIndices[cell] - routeIndices[next]) != 1)
                        return true;
                    continue;
                }

                if (!sockets.TryGetValue((next, -direction), out var peer)) continue;
                if (!visited.Add(peer.owner)) return true;
                pending.Push(peer.owner);
                while (pending.Count > 0)
                    foreach (var edge in pending.Pop().ports)
                        if (edge.peer != null && visited.Add(edge.peer.owner))
                            pending.Push(edge.peer.owner);
            }
        }
        return false;
    }

    private static List<ItemAmount> GetDragCosts(BuildingData recipe, int count)
    {
        var totals = new Dictionary<ItemData, int>(ItemDataComparer.Instance);
        if (recipe.Costs != null)
            foreach (var cost in recipe.Costs)
            {
                if (cost == null || cost.item == null || cost.amount <= 0) continue;
                totals.TryGetValue(cost.item, out int old);
                totals[cost.item] = old + cost.amount * count;
            }
        return ToItemAmounts(totals);
    }

    private static List<ItemAmount> ToItemAmounts(Dictionary<ItemData, int> totals)
    {
        var amounts = new List<ItemAmount>();
        foreach (var pair in totals)
            amounts.Add(new ItemAmount { item = pair.Key, amount = pair.Value });
        return amounts;
    }

    private void ApplyDragConveyorPath(GameObject obj, DragSegment segment)
    {
        var path = segment.conveyorPath;
        if (obj.TryGetComponent<ConveyorBuilding>(out var building))
            building.InitializePath(segment.cell, path.inputMoveDirection, path.outputDirection,
                path.visualKind, path.turnDirection);
        else if (obj.TryGetComponent<ConveyorTransport>(out var transport))
            transport.SetPath(path.inputMoveDirection, path.outputDirection, path.visualKind);
    }

    private bool TryCommitPlacementDrag(BuildingData recipe)
    {
        if (!BuildDragPlan(recipe, out var segments))
        {
            Debug.Log("드래그 설치 불가: 설치 범위, 연결 방향, 자원 또는 배관 순환을 확인해.");
            return false;
        }

        // Pay for the entire validated path once; never build a partial path on insufficient materials.
        if (!developerBuildMode && !playerInventory.TryRemoveItems(GetDragCosts(recipe, segments.Count)))
            return false;

        int savedRotation = placementRotationIndex;
        PipeShape savedShape = placementPipeShape;
        try
        {
            foreach (var segment in segments)
            {
                placementRotationIndex = segment.rotation;
                placementPipeShape = segment.pipeShape;
                PlaceBuilding(recipe, segment.cell, new List<Vector3Int> { segment.cell }, segment.rotation);
                if (!IsPipeRecipe(recipe))
                    ApplyDragConveyorPath(placedBuildings[segment.cell].gameObject, segment);
            }

            // Ordinary placement refreshes nearby conveyors. Reapply the explicit
            // route afterward so competing adjacent inputs cannot change its turns.
            if (!IsPipeRecipe(recipe))
                foreach (var segment in segments)
                    ApplyDragConveyorPath(placedBuildings[segment.cell].gameObject, segment);
        }
        finally
        {
            placementRotationIndex = savedRotation;
            placementPipeShape = savedShape;
        }
        return true;
    }

    private void ShowDragCost(BuildingData recipe, int count)
    {
        if (shownDragCostCount == count || buildingCostUI == null || developerBuildMode) return;
        shownDragCostCount = count;
        buildingCostUI.ShowBuildCost(recipe, count);
    }

    private void UpdatePlacementDragPreview(BuildingData recipe)
    {
        bool valid = BuildDragPlan(recipe, out var segments);
        if (ghostObject != null) ghostObject.SetActive(false);
        ShowDragCost(recipe, segments.Count);

        for (int i = 0; i < segments.Count; i++)
        {
            var segment = segments[i];
            GameObject preview = GetPlacementDragGhost(recipe, i);
            preview.transform.position = grid.GetCellCenterWorld(segment.cell);
            preview.transform.rotation = Quaternion.identity;
            if (IsPipeRecipe(recipe) && preview.TryGetComponent<PipeBuilding>(out var pipe))
                pipe.ApplyShape(segment.pipeShape, segment.rotation);
            else
                ApplyDragConveyorPath(preview, segment);
            foreach (var renderer in preview.GetComponentsInChildren<SpriteRenderer>(true))
                if (renderer.enabled) renderer.color = valid ? validGhostColor : invalidGhostColor;
            preview.SetActive(true);
        }
        HidePlacementDragGhosts(segments.Count);
    }

    private GameObject GetPlacementDragGhost(BuildingData recipe, int index)
    {
        if (dragGhostStaging == null)
        {
            dragGhostStaging = new GameObject("Drag ghost staging");
            dragGhostStaging.SetActive(false);
        }

        while (placementDragGhosts.Count <= index)
        {
            // Instantiate under an inactive parent before disabling gameplay
            // components so preview belts never register with LogisticsRegistry.
            GameObject preview = Instantiate(recipe.Prefab, dragGhostStaging.transform);
            preview.SetActive(false);
            preview.name = recipe.DisplayName + " Drag Ghost";
            DisableGhostGameplayComponents(preview);
            SetupGhostVisuals(preview, invalidGhostColor);
            preview.transform.SetParent(null, true);
            placementDragGhosts.Add(preview);
        }
        return placementDragGhosts[index];
    }

    private void HidePlacementDragGhosts(int from)
    {
        for (int i = from; i < placementDragGhosts.Count; i++)
            if (placementDragGhosts[i] != null) placementDragGhosts[i].SetActive(false);
    }

    private void ResetPlacementDrag()
    {
        bool wasActive = placementDragActive;
        placementDragActive = false;
        placementDragOverflow = false;
        placementDragCells.Clear();
        foreach (var preview in placementDragGhosts)
            if (preview != null)
            {
                preview.SetActive(false);
                Destroy(preview);
            }
        placementDragGhosts.Clear();
        if (dragGhostStaging != null) Destroy(dragGhostStaging);
        dragGhostStaging = null;
        shownDragCostCount = -1;
        nextDragPreviewTime = 0f;
        if (!wasActive) return;
        if (ghostObject != null) ghostObject.SetActive(true);
        if (buildingCostUI != null && isBuildMode && !developerBuildMode)
            buildingCostUI.ShowBuildCost(GetSelectedRecipe());
    }

    private void BeginDismantleDrag()
    {
        if (!HasRequiredReferences() || Camera.main == null) return;
        ClearDismantleHover();
        dismantleDragActive = true;
        dismantleDragStart = GetMouseCellPosition();
        UpdateDismantleDragSelection(dismantleDragStart);
    }

    private void HandleDismantleDrag()
    {
        if (Camera.main == null || (!Input.GetMouseButton(0) && !Input.GetMouseButtonUp(0)))
        {
            ResetDismantleDrag();
            return;
        }

        Vector3Int mouseCell = GetMouseCellPosition();
        if (mouseCell != dismantleDragEnd)
            UpdateDismantleDragSelection(mouseCell);
        if (!Input.GetMouseButtonUp(0)) return;

        // Copy the distinct instances before clearing the highlights and mutating the occupancy map.
        var targets = new List<BuildingInstance>(dismantleDragTargets);
        ResetDismantleDrag();
        int count = 0;
        foreach (var building in targets)
            if (DismantleBuilding(building)) count++;
        if (count > 0) AudioManager.Play(SoundType.Dismantle);
    }

    private void UpdateDismantleDragSelection(Vector3Int end)
    {
        dismantleDragEnd = end;
        ClearDismantleHover();
        dismantleDragTargets.Clear();
        int minX = Mathf.Min(dismantleDragStart.x, end.x);
        int maxX = Mathf.Max(dismantleDragStart.x, end.x);
        int minY = Mathf.Min(dismantleDragStart.y, end.y);
        int maxY = Mathf.Max(dismantleDragStart.y, end.y);

        // Select any building with at least one occupied cell inside the rectangle.
        // HashSet ensures a multi-cell building is only highlighted/refunded once.
        foreach (var pair in placedBuildings)
        {
            var cell = pair.Key;
            if (cell.z != dismantleDragStart.z || cell.x < minX || cell.x > maxX ||
                cell.y < minY || cell.y > maxY || pair.Value == null) continue;
            dismantleDragTargets.Add(pair.Value);
        }

        var totals = new Dictionary<ItemData, int>(ItemDataComparer.Instance);
        foreach (var building in dismantleDragTargets)
        {
            ApplyDismantleHover(building);
            foreach (var item in building.CreateRefundItems(dismantleRefundRate))
            {
                totals.TryGetValue(item.item, out int old);
                totals[item.item] = old + item.amount;
            }
        }
        if (buildingCostUI != null)
            buildingCostUI.ShowDismantleRefund(ToItemAmounts(totals));
    }

    private void DrawDismantleDragArea()
    {
        if (!dismantleDragActive || Camera.main == null || grid == null) return;
        var min = new Vector3Int(Mathf.Min(dismantleDragStart.x, dismantleDragEnd.x),
            Mathf.Min(dismantleDragStart.y, dismantleDragEnd.y), dismantleDragStart.z);
        var max = new Vector3Int(Mathf.Max(dismantleDragStart.x, dismantleDragEnd.x) + 1,
            Mathf.Max(dismantleDragStart.y, dismantleDragEnd.y) + 1, dismantleDragStart.z);
        Vector3 a = Camera.main.WorldToScreenPoint(grid.CellToWorld(min));
        Vector3 b = Camera.main.WorldToScreenPoint(grid.CellToWorld(max));
        var rect = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Screen.height - Mathf.Max(a.y, b.y),
            Mathf.Max(a.x, b.x), Screen.height - Mathf.Min(a.y, b.y));

        Color previous = GUI.color;
        Color tint = dismantleHoverColor;
        GUI.color = new Color(tint.r, tint.g, tint.b, 0.10f);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = new Color(tint.r, tint.g, tint.b, 0.95f);
        const float line = 2f;
        GUI.DrawTexture(new Rect(rect.xMin, rect.yMin, rect.width, line), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMin, rect.yMax - line, rect.width, line), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMin, rect.yMin, line, rect.height), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMax - line, rect.yMin, line, rect.height), Texture2D.whiteTexture);
        GUI.color = previous;
        GUI.Box(new Rect(rect.xMin, Mathf.Max(0f, rect.yMin - 24f), 124f, 24f),
            $"해체: {dismantleDragTargets.Count}개");
    }

    private void ResetDismantleDrag()
    {
        if (!dismantleDragActive) return;
        dismantleDragActive = false;
        dismantleDragTargets.Clear();
        ClearDismantleHover();
    }

    private void CancelDragGestures()
    {
        if (placementDragActive) ResetPlacementDrag();
        if (dismantleDragActive) ResetDismantleDrag();
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused) CancelDragGestures();
    }

    private void OnDisable()
    {
        CancelDragGestures();
    }
}
