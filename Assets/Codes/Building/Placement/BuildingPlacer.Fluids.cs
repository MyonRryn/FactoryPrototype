using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public partial class BuildingPlacer
{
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
        public readonly List<Port> ports = new List<Port>();
        public readonly Queue<Vector3Int> packets = new Queue<Vector3Int>();
        public float send, receive;
        public int split, merge;
        public Port request, accepted;
        public int Space => (machine == null ? 2 : machine.Capacity) - packets.Count;
        public float Rate => machine != null ? machine.Rate : 60;
    }

    private readonly Dictionary<Vector3Int, WaterNode> waterNodes = new Dictionary<Vector3Int, WaterNode>();
    private readonly Dictionary<(Vector3Int, Vector3Int), Port> sockets = new Dictionary<(Vector3Int, Vector3Int), Port>();
    private readonly HashSet<Vector3Int> waterCells = new HashSet<Vector3Int>();
    [Header("Water Terrain")]
    [SerializeField] private Texture2D waterTerrainTexture;
    private GameObject lakes;
    private Tile runtimeWaterTile;
    private Sprite runtimeWaterSprite;

    private WaterNode DescribeWater(GameObject obj, Vector3Int cell, int turns, int mask)
    {
        var node = new WaterNode { machine = obj.GetComponent<FluidMachine>() };
        void Add(Vector3Int pos, Vector3Int dir, bool input, bool output)
        {
            var port = new Port { owner = node, cell = pos, dir = dir, input = input, output = output };
            if (sockets.TryGetValue((pos + dir, -dir), out var other) &&
                ((other.input && output) || (other.output && input))) port.peer = other;
            node.ports.Add(port);
        }
        if (node.machine == null)
        {
            for (int i = 0; i < 4; i++)
                if ((mask & (1 << i)) != 0) Add(cell, PipeTopology.Directions[i], true, true);
            return node;
        }

        var right = RotateCellOffset(Vector3Int.right, turns);
        var up = RotateCellOffset(Vector3Int.up, turns);
        switch (node.machine.kind)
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

    private bool InvalidWaterPlacement(BuildingData recipe, Vector3Int anchor, List<Vector3Int> cells)
    {
        var machine = recipe.Prefab.GetComponent<FluidMachine>();
        bool pump = machine != null && machine.kind == FluidMachine.Kind.Pump;
        foreach (var cell in cells)
            if (waterCells.Contains(cell) != pump) return true;
        if (machine == null && !IsPipeRecipe(recipe)) return false;
        var candidate = DescribeWater(recipe.Prefab, anchor, placementRotationIndex,
            PipeTopology.GetPortMask(placementPipeShape, placementRotationIndex));
        // Two ports touching the same connected component would close a loop.
        if (candidate.ports.FindAll(port => port.peer != null).Count < 2) return false;
        var visited = new HashSet<WaterNode>();
        var pending = new Stack<WaterNode>();
        foreach (var port in candidate.ports)
        {
            if (port.peer == null) continue;
            if (!visited.Add(port.peer.owner)) return true;
            pending.Push(port.peer.owner);
            while (pending.Count > 0)
                foreach (var edge in pending.Pop().ports)
                    if (edge.peer != null && visited.Add(edge.peer.owner)) pending.Push(edge.peer.owner);
        }
        return false;
    }

    private void InstallWater(BuildingInstance instance)
    {
        var pipe = instance.GetComponent<PipeBuilding>();
        var machine = instance.GetComponent<FluidMachine>();
        if (pipe == null && machine == null) return;
        var anchor = instance.CellPosition;
        var node = DescribeWater(instance.gameObject, anchor, instance.RotationIndex, pipe == null ? 0 : pipe.PortMask);
        waterNodes.Add(anchor, node);
        if (machine != null)
        {
            machine.Install(anchor, instance.RotationIndex);
            if (machine.kind != FluidMachine.Kind.Generator)
            {
                var interactable = instance.GetComponent<FluidMachineInteractable>();
                if (interactable == null) interactable = instance.gameObject.AddComponent<FluidMachineInteractable>();
                interactable.Initialize(machine, instance, grid);
            }
        }
        foreach (var port in node.ports)
        {
            sockets.Add((port.cell, port.dir), port);
            if (port.peer != null) port.peer.peer = port;
        }
        foreach (var cell in instance.OccupiedCells) RefreshPipesAround(cell);
    }

    private void RemoveWater(BuildingInstance instance)
    {
        if (!waterNodes.TryGetValue(instance.CellPosition, out var node)) return;
        if (node.machine != null) node.machine.Recover(playerInventory);
        foreach (var port in node.ports)
        {
            if (port.peer != null) port.peer.peer = null;
            sockets.Remove((port.cell, port.dir));
        }
        waterNodes.Remove(instance.CellPosition);
        foreach (var cell in instance.OccupiedCells) RefreshPipesAround(cell);
    }

    private void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        foreach (var n in waterNodes.Values)
        {
            n.request = n.accepted = null;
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
                break;
            }
        }

        foreach (var n in waterNodes.Values)
        {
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
            source.split = (source.ports.IndexOf(source.request) + 1) % source.ports.Count;
            source.send = Mathf.Max(0, source.send - 1);
            n.receive = Mathf.Max(0, n.receive - 1);
            n.packets.Enqueue(n.accepted.dir);
            source.machine?.RecordFluidOutgoing(source.ports.IndexOf(source.request));
            n.machine?.RecordFluidIncoming();
        }

        // Observe the actual post-transfer buffer, not the pre-transfer Step value.
        foreach (var n in waterNodes.Values)
        {
            if (n.machine == null || n.machine.kind == FluidMachine.Kind.Generator) continue;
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
        runtimeWaterTile.colliderType = Tile.ColliderType.None;

        lakes = new GameObject("WaterTilemap", typeof(Tilemap), typeof(TilemapRenderer));
        lakes.transform.SetParent(grid.transform, false);
        var tilemap = lakes.GetComponent<Tilemap>();
        var renderer = lakes.GetComponent<TilemapRenderer>();
        if (groundTilemap != null)
        {
            lakes.layer = groundTilemap.gameObject.layer;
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
        var rng = new System.Random(seed ^ 0x57A7E);
        int lakeCount = 0;
        Vector3Int starterAnchor = Vector3Int.zero;

        bool TryLake(Vector3Int anchor, int size)
        {
            if (anchor.x < min.x || anchor.y < min.y ||
                anchor.x + size - 1 > max.x || anchor.y + size - 1 > max.y) return false;

            var cells = GetBuildingFootprint(anchor, new Vector2Int(size, size), 0);
            foreach (var cell in cells)
            {
                if (cell.sqrMagnitude < 36 || waterCells.Contains(cell) ||
                    map.HasAnyResource(cell) || placedBuildings.ContainsKey(cell) ||
                    (requireGroundTile && (groundTilemap == null || !groundTilemap.HasTile(cell))))
                    return false;
            }
            foreach (var cell in cells)
            {
                waterCells.Add(cell);
                tilemap.SetTile(cell, runtimeWaterTile);
            }
            lakeCount++;
            return true;
        }

        // A source near the starting area, without replacing any ore or buildings.
        // Search outward, randomizing candidates on each ring with the world seed.
        bool TryStarterLake(int size)
        {
            for (int distance = 6; distance <= 16; distance++)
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
                    if (TryLake(anchor, size))
                    {
                        starterAnchor = anchor;
                        return true;
                    }
                }
            }
            return false;
        }

        bool hasStarterLake = TryStarterLake(4) || TryStarterLake(2);
        for (int attempt = 0; attempt < 400 && lakeCount < 12; attempt++)
        {
            var anchor = new Vector3Int(rng.Next(min.x, max.x), rng.Next(min.y, max.y), 0);
            TryLake(anchor, 2);
        }

        // If random sampling misses every available source, exhaust the generation area.
        if (lakeCount == 0)
        {
            for (int x = min.x; x < max.x && lakeCount == 0; x++)
            for (int y = min.y; y < max.y && lakeCount == 0; y++)
                TryLake(new Vector3Int(x, y, 0), 2);
        }

        tilemap.CompressBounds();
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
        if (BlocksPlayerInteraction || GameUIState.IsModalOpen || Camera.main == null || grid == null) return null;
        if (!placedBuildings.TryGetValue(GetMouseCellPosition(), out var building)) return null;
        waterNodes.TryGetValue(building.CellPosition, out var node);
        return node;
    }

    private void ControlWater()
    {
        if (!Input.GetKeyDown(KeyCode.LeftBracket) && !Input.GetKeyDown(KeyCode.RightBracket)
            && !Input.GetKeyDown(KeyCode.P)) return;
        var machine = InspectedWater()?.machine;
        if (machine == null) return;
        if (machine.kind == FluidMachine.Kind.Valve)
        {
            float step = Input.GetKey(KeyCode.LeftShift) ? 10 : 0.5f;
            if (Input.GetKeyDown(KeyCode.LeftBracket)) machine.SetRate(machine.Rate - step);
            if (Input.GetKeyDown(KeyCode.RightBracket)) machine.SetRate(machine.Rate + step);
        }
        if (machine.kind == FluidMachine.Kind.Generator && Input.GetKeyDown(KeyCode.P))
            machine.GetComponent<PowerNode>().Network?.TryRestart();
    }

    private void OnGUI()
    {
        DrawDismantleDragArea();
        var node = InspectedWater();
        if (node == null) return;
        var machine = node.machine;
        // The three inspectable machines now use the regular E-key UI.
        if (machine != null && machine.kind != FluidMachine.Kind.Generator) return;
        string info = $"Water  {node.packets.Count * 0.5f:0.0} / {(node.Space + node.packets.Count) * 0.5f:0.0} L";
        if (machine != null)
        {
            info += $"    Coal {machine.Coal}    " + (machine.GetComponent<PowerProducer>().IsTripped ?
                "Trip (P)" : machine.Running ? "120 MW" : "Idle");
        }
        GUI.Box(new Rect((Screen.width - 340) / 2f, Screen.height - 48, 340, 30), info);
    }
}
