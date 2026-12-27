using Unity.Profiling;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public partial class BuildingPlacer
{
    private static readonly ProfilerMarker FluidTickProfiler = new ProfilerMarker("MOTE.Fluid.Tick");
    // One packet is 0.5 L. A port is keyed by its cell and outward direction.
    private sealed class Port
    {
        public WaterNode owner;
        public Vector3Int cell, dir;
        public bool input, output;
        public Port peer;
    }

    private sealed class WaterNode
    {
        public FluidMachine machine;
        public PipeBuilding pipe;
        public float lastFluidTransferAt = float.NegativeInfinity;
        public readonly List<Port> ports = new List<Port>();
        public readonly Queue<Vector3Int> packets = new Queue<Vector3Int>();
        public float send, receive;
        public int split, merge;
        public Port request, accepted;
        public bool hasIncomingRequest;
        public int Space => (machine == null ? 2 : machine.Capacity) - packets.Count;
        public float Rate => machine != null ? machine.Rate : 60;
    }

    private bool isFluidMode;
    public bool IsFluidMode => isFluidMode;
    private bool IsOrdinaryInventoryOpen => ordinaryInventoryUI != null && ordinaryInventoryUI.IsOpen;
    private const float FlowHighlightSeconds = 0.75f;
    private const float FluidVisualInterval = 0.1f;
    private float nextFluidVisualRefresh;

    private bool HandleFluidModeHotkeys()
    {
        if (IsOrdinaryInventoryOpen || GameUIState.IsPlayerInteractionBlockedThisFrame)
            return false;

        if (Input.GetKeyDown(KeyCode.P))
        {
            if (isFluidMode) EndFluidMode();
            else
            {
                CancelCurrentMode();
                isFluidMode = true;
                nextFluidVisualRefresh = Time.unscaledTime + FluidVisualInterval;
                UpdateModeUI();
                RefreshFluidVisualization();
            }
            return true;
        }

        if (isFluidMode && (Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1)))
        {
            EndFluidMode();
            return true;
        }

        return false;
    }

    private void EndFluidMode()
    {
        if (!isFluidMode) return;
        isFluidMode = false;
        foreach (var node in waterNodes.Values)
            if (node.pipe != null) node.pipe.SetFluidVisualization(false, 0f, false);
        RefreshPipeRunMarkers(false);
        UpdateModeUI();
    }

    private static bool RecentlyFlowed(WaterNode node)
        => Time.time - node.lastFluidTransferAt <= FlowHighlightSeconds;

    private static readonly ProfilerMarker FluidVisualProfiler = new ProfilerMarker("MOTE.Fluid.Visuals");

    private void RefreshFluidVisualization()
    {
        using var profile = FluidVisualProfiler.Auto();
        EnsurePipeVisualRuns();
        foreach (var node in waterNodes.Values)
        {
            if (node.pipe == null) continue;
            float capacity = node.Space + node.packets.Count;
            float fill = capacity > 0f ? node.packets.Count / capacity : 0f;
            node.pipe.SetFluidVisualization(true, fill, RecentlyFlowed(node));
        }
        RefreshPipeRunMarkers(true);
    }

    private void LateUpdate()
    {
        bool topologyChanged = pipeRunsDirty;
        EnsurePipeVisualRuns();
        if (isFluidMode && (topologyChanged || Time.unscaledTime >= nextFluidVisualRefresh))
        {
            nextFluidVisualRefresh = Time.unscaledTime + FluidVisualInterval;
            RefreshFluidVisualization();
        }
    }

    private readonly Dictionary<Vector3Int, WaterNode> waterNodes = new Dictionary<Vector3Int, WaterNode>();
    private readonly List<WaterNode> fluidMachines = new List<WaterNode>();
    private readonly Dictionary<(Vector3Int, Vector3Int), Port> sockets = new Dictionary<(Vector3Int, Vector3Int), Port>();
    private readonly HashSet<Vector3Int> waterCells = new HashSet<Vector3Int>();
    [Header("Water Terrain")]
    [SerializeField] private Texture2D waterTerrainTexture;
    private GameObject lakes;
    private Tile runtimeWaterTile;
    private Sprite runtimeWaterSprite;

    // Descriptions are side-effect free. Preview validation uses these virtual nodes;
    // real socket registration happens only after placement has been accepted.
    private WaterNode DescribePipe(Vector3Int cell, int mask)
    {
        var node = new WaterNode();
        for (int i = 0; i < PipeTopology.Directions.Length; i++)
            if ((mask & (1 << i)) != 0)
                node.ports.Add(new Port { owner = node, cell = cell,
                    dir = PipeTopology.Directions[i], input = true, output = true });
        return node;
    }

    private WaterNode DescribeWater(GameObject obj, Vector3Int cell, int turns, int mask)
    {
        var machine = obj.GetComponent<FluidMachine>();
        if (machine == null) return DescribePipe(cell, mask);

        var node = new WaterNode { machine = machine };
        void Add(Vector3Int pos, Vector3Int dir, bool input, bool output)
        {
            node.ports.Add(new Port { owner = node, cell = pos, dir = dir, input = input, output = output });
        }

        var right = RotateCellOffset(Vector3Int.right, turns);
        var up = RotateCellOffset(Vector3Int.up, turns);
        switch (machine.kind)
        {
            case FluidMachine.Kind.Pump: Add(cell + right, right, false, true); break;
            case FluidMachine.Kind.Generator: Add(cell + up, -right, true, false); break;
            case FluidMachine.Kind.Tank:
                Add(cell, -right, true, false);
                Add(cell + right, right, false, true);
                break;
            case FluidMachine.Kind.Valve:
                Add(cell, -right, true, true);
                Add(cell, right, true, true);
                break;
        }
        return node;
    }

    private static bool CompatibleWaterPorts(Port a, Port b)
        => a.owner != b.owner && ((a.input && b.output) || (a.output && b.input));

    private void RegisterWaterPort(Port port)
    {
        sockets.Add((port.cell, port.dir), port);
        if (sockets.TryGetValue((port.cell + port.dir, -port.dir), out var peer) &&
            CompatibleWaterPorts(port, peer))
        {
            port.peer = peer;
            peer.peer = port;
        }
    }

    private bool TryGetPlacedPipe(Vector3Int cell, out BuildingInstance instance,
        out PipeBuilding pipe, out WaterNode node)
    {
        pipe = null;
        node = null;
        return placedBuildings.TryGetValue(cell, out instance) && instance != null &&
            instance.CellPosition == cell && instance.TryGetComponent(out pipe) &&
            waterNodes.TryGetValue(cell, out node) && node.machine == null;
    }

    private int GetAdjacentMachinePortMask(Vector3Int cell)
    {
        int mask = 0;
        for (int i = 0; i < PipeTopology.Directions.Length; i++)
        {
            var direction = PipeTopology.Directions[i];
            if (sockets.TryGetValue((cell + direction, -direction), out var port) &&
                port.owner.machine != null)
                mask |= 1 << i;
        }
        return mask;
    }

    // A machine placed after the pipe may open a new branch in that pipe.
    // Never remove any of the pipe's existing openings.
    private Dictionary<Vector3Int, int> GetMachinePipeExpansions(WaterNode machine)
    {
        var expansions = new Dictionary<Vector3Int, int>();
        foreach (var port in machine.ports)
        {
            var cell = port.cell + port.dir;
            if (!TryGetPlacedPipe(cell, out _, out var pipe, out _)) continue;
            if (!expansions.TryGetValue(cell, out int mask)) mask = pipe.PortMask;
            mask |= DragPortBit(-port.dir);
            if (mask != pipe.PortMask)
                expansions[cell] = mask;
        }
        return expansions;
    }

    // Add only missing ports, retaining the original WaterNode, its queue,
    // throughput credits, existing peers, build cost and object identity.
    private bool ExpandPlacedPipe(Vector3Int cell, int requiredMask)
    {
        if (!TryGetPlacedPipe(cell, out var instance, out var pipe, out var node)) return false;
        int oldMask = pipe.PortMask;
        int combined = oldMask | requiredMask;
        if (combined == oldMask) return true;
        if (!PipeTopology.TryGetShapeForMask(combined, out var shape, out int rotation)) return false;

        foreach (var port in DescribePipe(cell, combined & ~oldMask).ports)
        {
            port.owner = node;
            node.ports.Add(port);
            RegisterWaterPort(port);
        }
        pipe.ApplyShape(shape, rotation);
        pipeRunsDirty = true;
        instance.UpdatePipeRotation(rotation);
        RefreshPipesAround(cell);
        return true;
    }

    // Validate the final topology, not a series of isolated additions. All
    // existing nodes whose ports change are replaced only in this virtual graph.
    // This also distinguishes continuing along an existing branch from creating a cycle.
    private bool WouldWaterEditCreateCycle(Dictionary<Vector3Int, WaterNode> edits)
    {
        if (edits.Count == 0) return false;
        var replaced = new HashSet<WaterNode>();
        var editedSockets = new Dictionary<(Vector3Int, Vector3Int), Port>();
        foreach (var edit in edits)
        {
            if (waterNodes.TryGetValue(edit.Key, out var existing))
                replaced.Add(existing);
            foreach (var port in edit.Value.ports)
                editedSockets.Add((port.cell, port.dir), port);
        }

        Port PeerAfterEdit(Port port)
        {
            var key = (port.cell + port.dir, -port.dir);
            if (!editedSockets.TryGetValue(key, out var peer))
            {
                if (!sockets.TryGetValue(key, out peer) || replaced.Contains(peer.owner))
                    return null;
            }
            return CompatibleWaterPorts(port, peer) ? peer : null;
        }

        var visited = new HashSet<WaterNode>();
        var traversal = new Stack<(WaterNode node, Port entry)>();
        foreach (var edited in edits.Values)
        {
            if (!visited.Add(edited)) continue;
            traversal.Push((edited, null));
            while (traversal.Count > 0)
            {
                var current = traversal.Pop();
                foreach (var port in current.node.ports)
                {
                    if (port == current.entry) continue; // skip only the reverse edge
                    var peer = PeerAfterEdit(port);
                    if (peer == null) continue;
                    if (!visited.Add(peer.owner)) return true;
                    traversal.Push((peer.owner, peer));
                }
            }
        }
        return false;
    }

    private static bool IsValveRecipe(BuildingData recipe)
        => recipe != null && recipe.Prefab != null &&
            recipe.FootprintSize == Vector2Int.one &&
            recipe.Prefab.TryGetComponent<FluidMachine>(out var machine) &&
            machine.kind == FluidMachine.Kind.Valve;

    private bool TryGetValveReplacement(BuildingData recipe, Vector3Int cell,
        out BuildingInstance instance, out PipeBuilding pipe, out WaterNode node)
    {
        instance = null;
        pipe = null;
        node = null;
        return IsValveRecipe(recipe) && TryGetPlacedPipe(cell, out instance, out pipe, out node);
    }

    private static int ConnectedWaterMask(WaterNode node)
    {
        int mask = 0;
        foreach (var port in node.ports)
            if (port.peer != null) mask |= DragPortBit(port.dir);
        return mask;
    }

    // A valve has two opposite ports. Prefer the old pipe axis and the
    // player's chosen facing; never silently disconnect a live branch.
    private void ResolveValveReplacementRotation(BuildingData recipe, Vector3Int cell, ref int rotation)
    {
        if (!TryGetValveReplacement(recipe, cell, out _, out var pipe, out var node)) return;
        int connected = ConnectedWaterMask(node);
        int requested = PipeTopology.NormalizeRotation(rotation);
        int best = int.MaxValue;
        for (int turns = 0; turns < 4; turns++)
        {
            int mask = PipeTopology.GetPortMask(PipeShape.Linear, turns);
            if ((connected & ~mask) != 0) continue;
            int delta = (turns - requested + 4) % 4;
            int score = PipeTopology.CountConnections(pipe.PortMask & ~mask) * 10 + Mathf.Min(delta, 4 - delta);
            if (score >= best) continue;
            best = score;
            rotation = turns;
        }
    }

    // Keep manual R/T settings away from machines. At a machine port, choose
    // the closest shape/rotation that actually opens toward all required ports.
    private void ResolvePipeForMachinePorts(Vector3Int cell, int routeMask, ref PipeShape shape, ref int rotation)
    {
        int machineMask = GetAdjacentMachinePortMask(cell);
        if (machineMask == 0) return;

        int required = machineMask | routeMask;
        int preferredMask = PipeTopology.GetPortMask(shape, rotation);
        int desiredCount = Mathf.Max(PipeTopology.CountConnections(required),
            routeMask != 0 ? 2 : PipeTopology.CountConnections(preferredMask));
        int adjacent = PipeTopology.GetConnectionMask(cell, 15, GetPipePortsAt);
        int bestScore = int.MaxValue;
        PipeShape bestShape = shape;
        int bestRotation = rotation;
        for (int type = 0; type < 4; type++)
        for (int turns = 0; turns < 4; turns++)
        {
            var candidate = (PipeShape)type;
            int mask = PipeTopology.GetPortMask(candidate, turns);
            if ((mask & required) != required) continue;
            int rotationDistance = (turns - PipeTopology.NormalizeRotation(rotation) + 4) % 4;
            rotationDistance = Mathf.Min(rotationDistance, 4 - rotationDistance);
            int score = Mathf.Abs(PipeTopology.CountConnections(mask) - desiredCount) * 100
                + PipeTopology.CountConnections(adjacent & ~mask) * 12
                + (candidate == shape ? 0 : 4)
                + PipeTopology.CountConnections(preferredMask & ~mask) * 2
                + rotationDistance;
            if (score >= bestScore) continue;
            bestScore = score;
            bestShape = candidate;
            bestRotation = turns;
        }
        shape = bestShape;
        rotation = bestRotation;
    }

    private bool InvalidWaterPlacement(BuildingData recipe, Vector3Int anchor, List<Vector3Int> cells,
        int rotationIndex, PipeShape pipeShape, bool validateTopology = true)
    {
        var machine = recipe.Prefab.GetComponent<FluidMachine>();
        bool pump = machine != null && machine.kind == FluidMachine.Kind.Pump;
        foreach (var cell in cells)
            if (waterCells.Contains(cell) != pump) return true;
        if (machine == null && !IsPipeRecipe(recipe)) return false;
        if (!validateTopology) return false;

        var candidate = DescribeWater(recipe.Prefab, anchor, rotationIndex,
            PipeTopology.GetPortMask(pipeShape, rotationIndex));
        var edits = new Dictionary<Vector3Int, WaterNode> { [anchor] = candidate };
        if (machine != null)
            foreach (var expansion in GetMachinePipeExpansions(candidate))
                edits[expansion.Key] = DescribePipe(expansion.Key, expansion.Value);

        return WouldWaterEditCreateCycle(edits);
    }

    private void InstallWater(BuildingInstance instance)
    {
        var pipe = instance.GetComponent<PipeBuilding>();
        var machine = instance.GetComponent<FluidMachine>();
        if (pipe == null && machine == null) return;
        var anchor = instance.CellPosition;
        var node = DescribeWater(instance.gameObject, anchor, instance.RotationIndex, pipe == null ? 0 : pipe.PortMask);
        node.pipe = pipe;

        // Expand neighbouring pipes before registering the new machine's sockets.
        // The same final topology has already been checked during the preview.
        if (machine != null)
            foreach (var expansion in GetMachinePipeExpansions(node))
                ExpandPlacedPipe(expansion.Key, expansion.Value);

        waterNodes.Add(anchor, node);
        pipeRunsDirty = true;
        if (machine != null)
        {
            fluidMachines.Add(node);
            machine.Install(anchor, instance.RotationIndex);
            var interactable = instance.GetComponent<FluidMachineInteractable>();
            if (interactable == null) interactable = instance.gameObject.AddComponent<FluidMachineInteractable>();
            interactable.Initialize(machine, instance, grid);
        }
        foreach (var port in node.ports)
            RegisterWaterPort(port);
        foreach (var cell in instance.OccupiedCells) RefreshPipesAround(cell);
    }

    private void RemoveWater(BuildingInstance instance, bool recover = true)
    {
        if (!waterNodes.TryGetValue(instance.CellPosition, out var node)) return;
        if (node.machine != null)
        {
            fluidMachines.Remove(node);
            if (recover) node.machine.Recover(playerInventory);
        }
        foreach (var port in node.ports)
        {
            if (port.peer != null) port.peer.peer = null;
            sockets.Remove((port.cell, port.dir));
        }
        waterNodes.Remove(instance.CellPosition);
        pipeRunsDirty = true;
        foreach (var cell in instance.OccupiedCells) RefreshPipesAround(cell);
    }

    private void FixedUpdate()
    {
        using var profile = FluidTickProfiler.Auto();
        float dt = Time.fixedDeltaTime;
        foreach (var n in waterNodes.Values)
        {
            n.request = n.accepted = null;
            n.hasIncomingRequest = false;
            if (n.machine != null)
            {
                int target = n.machine.Step(dt, n.packets.Count, n.ports[0].peer != null);
                while (n.packets.Count < target) n.packets.Enqueue(Vector3Int.zero);
                while (n.packets.Count > target) n.packets.Dequeue();
            }
            if (n.Rate <= 0) { n.send = n.receive = 0; continue; }
            float credit = dt * n.Rate / 30f;
            n.send = Mathf.Min(1 + credit, n.send + credit);
            n.receive = Mathf.Min(1 + credit, n.receive + credit);
        }

        foreach (var n in waterNodes.Values)
        {
            if (n.Rate <= 0 || n.send < 0.999999f || n.packets.Count == 0) continue;
            for (int i = 0; i < n.ports.Count; i++)
            {
                var port = n.ports[(i + n.split) % n.ports.Count];
                if (!port.output || port.peer == null || !port.peer.input || port.dir == n.packets.Peek()) continue;
                var to = port.peer.owner;
                if (to.Space <= 0 || to.Rate <= 0 || to.receive < 0.999999f) continue;
                n.request = port;
                to.hasIncomingRequest = true;
                break;
            }
        }

        foreach (var n in waterNodes.Values)
        {
            if (!n.hasIncomingRequest) continue;
            for (int i = 0; i < n.ports.Count; i++)
            {
                int index = (i + n.merge) % n.ports.Count;
                var port = n.ports[index];
                if (port.peer == null || port.peer.owner.request != port.peer) continue;
                if (n.request == port) continue; // No simultaneous swap.
                n.accepted = port;
                n.merge = (index + 1) % n.ports.Count;
                break;
            }
        }
        foreach (var n in waterNodes.Values)
        {
            if (n.accepted == null) continue;
            var source = n.accepted.peer.owner;
            source.packets.Dequeue();
            int sourcePortIndex = source.ports.IndexOf(source.request);
            source.split = (sourcePortIndex + 1) % source.ports.Count;
            source.send = Mathf.Max(0, source.send - 1);
            n.receive = Mathf.Max(0, n.receive - 1);
            n.packets.Enqueue(n.accepted.dir);
            source.lastFluidTransferAt = n.lastFluidTransferAt = Time.time;
            source.machine?.RecordFluidOutgoing(sourcePortIndex);
            n.machine?.RecordFluidIncoming();
        }

        // Observe the actual post-transfer buffer, not the pre-transfer Step value.
        foreach (var n in fluidMachines)
        {
            if (n.machine == null) continue;
            int linked = 0;
            bool input = false, output = false;
            foreach (var port in n.ports)
            {
                if (port.peer == null) continue;
                linked++;
                input |= port.input && port.peer.output;
                output |= port.output && port.peer.input;
            }
            n.machine.ObserveFluid(dt, n.packets.Count, linked, input, output);
        }
    }

    public void GenerateWater(int seed, Vector2Int min, Vector2Int max, ResourceMap map)
    {
        if (grid == null || map == null || min.x >= max.x || min.y >= max.y)
        {
            Debug.LogWarning("[MOTE] Water generation requires a grid, resource map and valid bounds.", this);
            return;
        }

        // Terrain is independent of whether the pump is unlocked or its prefab is available.
        Sprite sprite = null;
        Sprite generatedSprite = null;
        if (waterTerrainTexture != null)
        {
            generatedSprite = Sprite.Create(waterTerrainTexture,
                new Rect(0, 0, waterTerrainTexture.width, waterTerrainTexture.height),
                new Vector2(0.5f, 0.5f), 16f, 0, SpriteMeshType.FullRect);
            sprite = generatedSprite;
        }
        else
        {
            foreach (var recipe in buildingRecipes)
            {
                if (recipe != null && recipe.Prefab != null &&
                    recipe.Prefab.TryGetComponent<FluidMachine>(out var machine) &&
                    machine.kind == FluidMachine.Kind.Pump && machine.waterTile != null)
                {
                    sprite = machine.waterTile;
                    break;
                }
            }
        }
        if (sprite == null)
        {
            Debug.LogWarning("[MOTE] Water terrain texture is not assigned; no water generated.", this);
            return;
        }

        if (lakes != null)
        {
            lakes.SetActive(false);
            Destroy(lakes);
        }
        if (runtimeWaterTile != null) Destroy(runtimeWaterTile);
        if (runtimeWaterSprite != null) Destroy(runtimeWaterSprite);

        runtimeWaterSprite = generatedSprite;
        runtimeWaterTile = ScriptableObject.CreateInstance<Tile>();
        runtimeWaterTile.sprite = sprite;
        runtimeWaterTile.colliderType = Tile.ColliderType.Grid;

        lakes = new GameObject("WaterTilemap", typeof(Tilemap), typeof(TilemapRenderer));
        lakes.transform.SetParent(grid.transform, false);
        var tilemap = lakes.GetComponent<Tilemap>();
        var renderer = lakes.GetComponent<TilemapRenderer>();
        int waterLayer = LayerMask.NameToLayer("Water");
        lakes.layer = waterLayer >= 0 ? waterLayer : gameObject.layer;
        if (groundTilemap != null)
        {
            tilemap.tileAnchor = groundTilemap.tileAnchor;
            var floor = groundTilemap.GetComponent<TilemapRenderer>();
            if (floor != null)
            {
                renderer.sharedMaterial = floor.sharedMaterial;
                renderer.sortingLayerID = floor.sortingLayerID;
                renderer.sortingOrder = floor.sortingOrder + 1;
            }
        }

        waterCells.Clear();
        // A seed regeneration must not create colliders underneath the current player.
        var player = FindFirstObjectByType<PlayerMovement>();
        if (player != null && player.gameObject.scene != grid.gameObject.scene) player = null;
        var playerCollider = player != null ? player.GetComponentInChildren<Collider2D>() : null;
        Vector3Int playerMin = player != null ? grid.WorldToCell(playerCollider != null
            ? playerCollider.bounds.min : player.transform.position) : Vector3Int.zero;
        Vector3Int playerMax = player != null ? grid.WorldToCell(playerCollider != null
            ? playerCollider.bounds.max : player.transform.position) : Vector3Int.zero;
        var rng = new System.Random(seed ^ 0x57A7E);
        var protectedOutlets = new HashSet<Vector3Int>();
        var directions = new[] { Vector3Int.right, Vector3Int.up, Vector3Int.left, Vector3Int.down };
        int lakeCount = 0;
        Vector3Int starterAnchor = Vector3Int.zero;

        bool IsFreeTerrain(Vector3Int cell)
        {
            return cell.x >= min.x && cell.x <= max.x && cell.y >= min.y && cell.y <= max.y &&
                   !map.HasAnyResource(cell) && !IsCellOccupied(cell) &&
                   (!requireGroundTile || (groundTilemap != null && groundTilemap.HasTile(cell)));
        }

        bool CanFill(Vector3Int cell)
        {
            if (cell.sqrMagnitude < 36 || !IsFreeTerrain(cell) ||
                waterCells.Contains(cell) || protectedOutlets.Contains(cell)) return false;
            if (player != null && cell.x >= playerMin.x && cell.x <= playerMax.x &&
                cell.y >= playerMin.y && cell.y <= playerMax.y) return false;

            // Leave a strip of dry ground between separately generated lakes.
            foreach (var direction in directions)
                if (waterCells.Contains(cell + direction)) return false;
            return true;
        }

        bool TryCommitLake(List<Vector3Int> cells)
        {
            if (cells.Count < 4) return false;
            var shape = new HashSet<Vector3Int>(cells);
            foreach (var cell in cells)
                if (!CanFill(cell)) return false;

            // Reject disconnected islands and diagonal-only contacts.
            var visited = new HashSet<Vector3Int> { cells[0] };
            var pending = new Queue<Vector3Int>();
            pending.Enqueue(cells[0]);
            while (pending.Count > 0)
            {
                var cell = pending.Dequeue();
                foreach (var direction in directions)
                {
                    var next = cell + direction;
                    if (shape.Contains(next) && visited.Add(next)) pending.Enqueue(next);
                }
            }
            if (visited.Count != shape.Count) return false;

            // Every lake must have a 2x2 pump site with its output facing dry ground.
            // Reserve one output cell so subsequent lakes cannot cover it.
            Vector3Int outlet = Vector3Int.zero;
            bool hasPumpSite = false;
            foreach (var cell in cells)
            {
                for (int turns = 0; turns < 4; turns++)
                {
                    var right = RotateCellOffset(Vector3Int.right, turns);
                    var up = RotateCellOffset(Vector3Int.up, turns);
                    if (!shape.Contains(cell + right) || !shape.Contains(cell + up) ||
                        !shape.Contains(cell + right + up)) continue;
                    var candidate = cell + right * 2;
                    if (shape.Contains(candidate) || waterCells.Contains(candidate) ||
                        !IsFreeTerrain(candidate)) continue;
                    outlet = candidate;
                    hasPumpSite = true;
                    break;
                }
                if (hasPumpSite) break;
            }
            if (!hasPumpSite) return false;

            protectedOutlets.Add(outlet);
            foreach (var cell in cells)
            {
                waterCells.Add(cell);
                tilemap.SetTile(cell, runtimeWaterTile);
            }
            lakeCount++;
            return true;
        }

        bool TryLake(Vector3Int anchor, float minRadius, float maxRadius)
        {
            // An ellipse with a seed-dependent rotation and low-frequency shoreline
            // waves yields rounded, asymmetric lakes rather than rectangles.
            float rx = Mathf.Lerp(minRadius, maxRadius, (float)rng.NextDouble());
            float ry = Mathf.Lerp(minRadius, maxRadius, (float)rng.NextDouble());
            float rotation = (float)rng.NextDouble() * Mathf.PI;
            float cos = Mathf.Cos(rotation), sin = Mathf.Sin(rotation);
            float phaseA = (float)rng.NextDouble() * Mathf.PI * 2f;
            float phaseB = (float)rng.NextDouble() * Mathf.PI * 2f;
            float phaseC = (float)rng.NextDouble() * Mathf.PI * 2f;

            int extent = Mathf.CeilToInt(Mathf.Max(rx, ry) * 1.4f + 1f);
            var cells = new List<Vector3Int>();
            int left = int.MaxValue, right = int.MinValue;
            int bottom = int.MaxValue, top = int.MinValue;
            for (int x = -extent; x <= extent; x++)
            for (int y = -extent; y <= extent; y++)
            {
                float dx = x - 0.5f, dy = y - 0.5f;
                float u = (dx * cos + dy * sin) / rx;
                float v = (-dx * sin + dy * cos) / ry;
                float angle = Mathf.Atan2(v, u);
                float boundary = 1f + 0.20f * Mathf.Sin(angle * 3f + phaseA)
                                    + 0.10f * Mathf.Cos(angle * 5f + phaseB)
                                    + 0.06f * Mathf.Sin(angle * 2f + phaseC);
                if (u * u + v * v > boundary * boundary) continue;

                var cell = anchor + new Vector3Int(x, y, 0);
                if (!CanFill(cell)) return false;
                cells.Add(cell);
                left = Mathf.Min(left, x);
                right = Mathf.Max(right, x);
                bottom = Mathf.Min(bottom, y);
                top = Mathf.Max(top, y);
            }

            // Never accept a completely rectangular outline in normal generation.
            if (cells.Count < 8 || cells.Count == (right - left + 1) * (top - bottom + 1))
                return false;
            return TryCommitLake(cells);
        }

        // Find an accessible lake near the player before distributing the other lakes.
        bool TryStarterLake(float minRadius, float maxRadius)
        {
            for (int distance = 9; distance <= 18; distance++)
            {
                var candidates = new List<Vector3Int>();
                for (int x = -distance; x <= distance; x++)
                for (int y = -distance; y <= distance; y++)
                    if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) == distance)
                        candidates.Add(new Vector3Int(x, y, 0));

                for (int i = candidates.Count - 1; i >= 0; i--)
                {
                    int j = rng.Next(i + 1);
                    var anchor = candidates[j];
                    candidates[j] = candidates[i];
                    candidates[i] = anchor;
                    if (TryLake(anchor, minRadius, maxRadius))
                    {
                        starterAnchor = anchor;
                        return true;
                    }
                }
            }
            return false;
        }

        bool hasStarterLake = TryStarterLake(3.0f, 4.4f) || TryStarterLake(1.8f, 2.8f);
        for (int attempt = 0; attempt < 800 && lakeCount < 12; attempt++)
        {
            var anchor = new Vector3Int(rng.Next(min.x, max.x), rng.Next(min.y, max.y), 0);
            TryLake(anchor, 2.2f, 5.0f);
        }

        // On unusually crowded or tiny maps, try small irregular sources first.
        if (lakeCount == 0)
        {
            for (int x = min.x; x < max.x && lakeCount == 0; x++)
            for (int y = min.y; y < max.y && lakeCount == 0; y++)
                TryLake(new Vector3Int(x, y, 0), 1.7f, 2.3f);
        }
        // A minimal 2x2 source is only a last resort when no natural lake fits.
        if (lakeCount == 0)
        {
            for (int x = min.x; x < max.x && lakeCount == 0; x++)
            for (int y = min.y; y < max.y && lakeCount == 0; y++)
                TryCommitLake(GetBuildingFootprint(new Vector3Int(x, y, 0), new Vector2Int(2, 2), 0));
        }

        tilemap.CompressBounds();

        // Grid colliders cover the entire water cell, regardless of sprite transparency.
        // Merge adjacent cells into one static shore collider so the player can slide along it.
        var body = lakes.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Static;
        var composite = lakes.AddComponent<CompositeCollider2D>();
        composite.geometryType = CompositeCollider2D.GeometryType.Polygons;
        composite.generationType = CompositeCollider2D.GenerationType.Manual;
        composite.isTrigger = false;
        var waterCollider = lakes.AddComponent<TilemapCollider2D>();
        waterCollider.compositeOperation = Collider2D.CompositeOperation.Merge;
        waterCollider.extrusionFactor = 0.005f;
        waterCollider.ProcessTilemapChanges();
        composite.GenerateGeometry();
        Physics2D.SyncTransforms();

        Debug.Log($"[MOTE] Water: {lakeCount} sources, {waterCells.Count} tiles, " +
                  (hasStarterLake ? $"starter source at {starterAnchor}." : "no nearby starter source."), this);
    }

#if UNITY_EDITOR
    [ContextMenu("MOTE/Log water positions")]
    private void LogWater()
    {
        Debug.Log("Water cells: " + string.Join(", ", waterCells));
    }
#endif

    private WaterNode InspectedWater()
    {
        if (WorldLayerController.IsSurface || BlocksPlayerInteraction || GameUIState.IsModalOpen || IsOrdinaryInventoryOpen ||
            GameUIState.IsPlayerInteractionBlockedThisFrame ||
            (powerConnectionController != null && powerConnectionController.IsConnectionMode) ||
            Camera.main == null || grid == null) return null;
        if (!placedBuildings.TryGetValue(GetMouseCellPosition(), out var building)) return null;
        waterNodes.TryGetValue(building.CellPosition, out var node);
        return node;
    }

    private void ControlWater()
    {
        if (!Input.GetKeyDown(KeyCode.LeftBracket) && !Input.GetKeyDown(KeyCode.RightBracket)
            && !Input.GetKeyDown(KeyCode.R)) return;
        var machine = InspectedWater()?.machine;
        if (machine == null) return;
        if (machine.kind == FluidMachine.Kind.Valve)
        {
            float step = Input.GetKey(KeyCode.LeftShift) ? 10 : 0.5f;
            if (Input.GetKeyDown(KeyCode.LeftBracket)) machine.SetRate(machine.Rate - step);
            if (Input.GetKeyDown(KeyCode.RightBracket)) machine.SetRate(machine.Rate + step);
        }
        if (machine.kind == FluidMachine.Kind.Generator && Input.GetKeyDown(KeyCode.R))
            machine.GeneratorPowerNode?.Network?.TryRestart();
    }

    private void OnGUI()
    {
        DrawDismantleDragArea();
        var node = InspectedWater();
        if (node == null) return;
        var machine = node.machine;
        // All fluid machines use the regular E-key UI; only bare pipes have this hover readout.
        if (machine != null) return;
        string info = $"Water  {node.packets.Count * 0.5f:0.0} / {(node.Space + node.packets.Count) * 0.5f:0.0} L";
        if (isFluidMode)
        {
            string state = RecentlyFlowed(node) ? "Flowing" :
                node.packets.Count > 0 ? "Stored" : "Empty";
            info += "  |  " + state;
        }
        GUI.Box(new Rect((Screen.width - 340) / 2f, Screen.height - 48, 340, 30), info);
    }
}




