using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Deterministic streamed surface. Only nearby chunks own live renderers and
/// colliders; harvested cells store sparse deltas from the seed. No surface
/// chunk is registered with the underground construction Grid.
/// </summary>
public sealed class SurfaceWorldGenerator : MonoBehaviour
{
    [Header("Streaming")]
    [SerializeField, Range(32, 1024)] private int worldHalfSize = 512;
    [SerializeField, Range(1, 3)] private int activeChunkRadius = 1;
    [SerializeField, Min(16)] private int cellsPerFrame = 128;
    [Header("Vegetation")]
    [SerializeField, Range(0f, 1f)] private float treeChance = .48f;
    [SerializeField, Range(0f, 1f)] private float bushChance = .035f;
    [SerializeField, Range(0f, 1f)] private float grassChance = .12f;
    [Header("Gathering")]
    [SerializeField, Min(1)] private int bushYield = 2;
    [SerializeField, Min(1)] private int grassYield = 1;

    public enum ResourceKind { Tree, Bush, Grass }

    // A lightweight record; no extra Update or scene-wide registry scan for plants.
    public sealed class GatherTarget
    {
        public Vector2Int Cell { get; internal set; }
        public ResourceKind Kind { get; internal set; }
        public string ItemId { get; internal set; }
        public string DisplayName { get; internal set; }
        public bool IsInstant => Kind != ResourceKind.Tree;
        public float GatherSeconds => IsInstant ? 0f : 1f;
        public int RemainingHarvests { get; internal set; }
        public int Amount { get; internal set; }
        internal Transform Root;
        internal SpriteRenderer Renderer;
        internal BoxCollider2D Trunk;
        public Vector3 Position => Root != null ? Root.position : Vector3.zero;
        public Vector3 PromptPosition
        {
            get
            {
                if (Renderer == null) return Position;
                Bounds bounds = Renderer.bounds;
                return new Vector3(bounds.center.x, bounds.max.y + .1f, Position.z);
            }
        }
    }

    public const int ChunkSize = 32;
    private const int SpawnClearance = 5;
    private sealed class ChunkRuntime
    {
        public Transform Root, Foliage;
        public int MinX, MinY, Width, Height, NextCell;
        public bool Complete => NextCell >= Width * Height;
        public readonly List<Vector2Int> CreatedCells = new();
    }

    // Runtime references are bounded by the streaming radius. Only deltas and
    // visited chunk coordinates survive unloading; untouched cells cost no memory.
    private readonly Dictionary<Vector2Int, ChunkRuntime> chunks = new();
    private readonly Dictionary<Vector2Int, GatherTarget> resources = new();
    private readonly Dictionary<Vector2Int, Transform> stumps = new();
    private readonly Dictionary<Vector2Int, int> remainingHarvestsByCell = new();
    private readonly HashSet<Vector2Int> reservedLadderCells = new();
    private readonly HashSet<Vector2Int> visitedChunks = new();
    private readonly HashSet<Vector2Int> wantedChunks = new();
    private readonly List<Vector2Int> pendingChunks = new();
    private readonly List<Vector2Int> retireScratch = new();
    private Vector2Int activeCenter;
    private bool hasActiveCenter;
    public int RemainingResources => resources.Count;
    public int ActiveChunkCount => chunks.Count;
    public int VisitedChunkCount => visitedChunks.Count;
    public int ModifiedResourceCount => remainingHarvestsByCell.Count;
    private int Extent => Mathf.Clamp(worldHalfSize, ChunkSize, 1024);

    private Transform generated, chunkParent;
    private Material worldMaterial;
    private MoteSurfaceArt art;
    private System.Random harvestRandom;
    private int worldSeed;
    private float noiseX, noiseY;

    public Vector3 LocalCellCenter(Vector2Int cell) =>
        transform.TransformPoint(new Vector3(cell.x + .5f, cell.y + .5f, 0));
    public Vector2Int WorldToLocalCell(Vector3 position)
    {
        Vector3 local = transform.InverseTransformPoint(position);
        return new Vector2Int(Mathf.FloorToInt(local.x), Mathf.FloorToInt(local.y));
    }

    public bool IsClearForLadder(Vector2Int anchor, Vector2Int size)
    {
        if (generated == null) return false;
        for (int x = 0; x < size.x; x++)
        for (int y = 0; y < size.y; y++)
        {
            Vector2Int cell = anchor + new Vector2Int(x, y);
            if (!InsideWorld(cell) || reservedLadderCells.Contains(cell)) return false;
            // Even a not-yet-built chunk has a deterministic resource layout.
            // Fully depleted trees are decorative stumps, not obstacles.
            if (TryGetResourceKind(cell, out var kind) && GetRemainingHarvests(cell, kind) > 0)
                return false;
        }
        return true;
    }

    public void ReserveLadderFootprint(Vector2Int anchor, Vector2Int size)
    {
        for (int x = 0; x < size.x; x++)
        for (int y = 0; y < size.y; y++)
        {
            Vector2Int cell = anchor + new Vector2Int(x, y);
            reservedLadderCells.Add(cell);
            if (stumps.TryGetValue(cell, out Transform stump))
            {
                stumps.Remove(cell);
                if (stump != null)
                {
                    stump.gameObject.SetActive(false);
                    Destroy(stump.gameObject);
                }
            }
        }
    }

    public bool Generate(int seed, Vector3 origin, Material material)
    {
        if (generated != null) return true;
        art = MoteSurfaceArt.Load();
        if (art == null || !art.IsReady)
        {
            Debug.LogError("MOTE: 지상 잔디, 나무, 덤불, 풀이 필요해.", this);
            return false;
        }
        worldMaterial = material;
        worldSeed = seed;
        transform.position = origin;
        var noiseRandom = new System.Random(seed ^ 0x412D3);
        noiseX = noiseRandom.Next(1000) * .13f;
        noiseY = noiseRandom.Next(1000) * .13f;
        harvestRandom = new System.Random(seed ^ 0x54F21);
        generated = NewChild("Generated Surface", transform);
        chunkParent = NewChild("Active Chunks", generated);
        var walls = NewChild("Surface Bounds", generated);

        float extent = Extent;
        AddWall(walls, "Left", new Vector2(-extent - .5f, 0), new Vector2(1, extent * 2 + 2));
        AddWall(walls, "Right", new Vector2(extent + .5f, 0), new Vector2(1, extent * 2 + 2));
        AddWall(walls, "Bottom", new Vector2(0, -extent - .5f), new Vector2(extent * 2 + 2, 1));
        AddWall(walls, "Top", new Vector2(0, extent + .5f), new Vector2(extent * 2 + 2, 1));

        // Complete the initial playable area before the world camera becomes visible.
        PrepareAround(LocalCellCenter(Vector2Int.zero));
        Debug.Log($"MOTE Surface: seed {seed}, {Extent * 2}x{Extent * 2}, {ChunkSize}x{ChunkSize} chunks, {ActiveChunkCount} active.");
        return true;
    }

    private bool InsideWorld(Vector2Int cell)
        => cell.x >= -Extent && cell.x < Extent && cell.y >= -Extent && cell.y < Extent;

    private static int FloorDivide(int value, int divisor)
    {
        int quotient = value / divisor;
        return value % divisor < 0 ? quotient - 1 : quotient;
    }

    private static Vector2Int ChunkOf(Vector2Int cell)
        => new Vector2Int(FloorDivide(cell.x, ChunkSize), FloorDivide(cell.y, ChunkSize));

    private bool ChunkIntersectsWorld(Vector2Int coord)
    {
        int x = coord.x * ChunkSize, y = coord.y * ChunkSize;
        return x < Extent && x + ChunkSize > -Extent && y < Extent && y + ChunkSize > -Extent;
    }

    // Called before a ladder/debug teleport so the landing always has full
    // terrain and collision. Ordinary walking uses the incremental budget.
    public void PrepareAround(Vector3 worldPosition)
    {
        if (generated == null) return;
        RefreshWanted(ChunkOf(WorldToLocalCell(worldPosition)));
        while (pendingChunks.Count > 0)
            PopulatePending(int.MaxValue);
    }

    public void UpdateStreaming(Vector3 worldPosition)
    {
        if (generated == null) return;
        Vector2Int center = ChunkOf(WorldToLocalCell(worldPosition));
        if (!hasActiveCenter || center != activeCenter)
            RefreshWanted(center);

        // If an external teleport jumps ahead of the queued outer ring, finish
        // the current chunk immediately instead of walking through unbuilt colliders.
        if (wantedChunks.Contains(center))
        {
            ChunkRuntime current = GetOrCreateChunk(center);
            if (!current.Complete)
            {
                PopulateChunk(current, int.MaxValue);
                pendingChunks.Remove(center);
            }
        }
        if (pendingChunks.Count > 0)
            PopulatePending(Mathf.Max(16, cellsPerFrame));
    }

    private void RefreshWanted(Vector2Int center)
    {
        activeCenter = center;
        hasActiveCenter = true;
        if (ChunkIntersectsWorld(center)) visitedChunks.Add(center);
        wantedChunks.Clear();
        int radius = Mathf.Clamp(activeChunkRadius, 1, 3);
        for (int x = -radius; x <= radius; x++)
        for (int y = -radius; y <= radius; y++)
        {
            Vector2Int coord = center + new Vector2Int(x, y);
            if (ChunkIntersectsWorld(coord)) wantedChunks.Add(coord);
        }

        retireScratch.Clear();
        foreach (var pair in chunks)
            if (!wantedChunks.Contains(pair.Key)) retireScratch.Add(pair.Key);
        foreach (Vector2Int coord in retireScratch) UnloadChunk(coord);

        pendingChunks.Clear();
        foreach (Vector2Int coord in wantedChunks)
            if (!chunks.TryGetValue(coord, out var chunk) || !chunk.Complete)
                pendingChunks.Add(coord);
        pendingChunks.Sort((a, b) =>
        {
            Vector2Int da = a - center, db = b - center;
            int distance = da.sqrMagnitude.CompareTo(db.sqrMagnitude);
            if (distance != 0) return distance;
            int x = a.x.CompareTo(b.x);
            return x != 0 ? x : a.y.CompareTo(b.y);
        });
    }

    private ChunkRuntime GetOrCreateChunk(Vector2Int coord)
    {
        if (chunks.TryGetValue(coord, out var existing)) return existing;
        int x = coord.x * ChunkSize, y = coord.y * ChunkSize;
        int minX = Mathf.Max(x, -Extent), minY = Mathf.Max(y, -Extent);
        int width = Mathf.Min(x + ChunkSize, Extent) - minX;
        int height = Mathf.Min(y + ChunkSize, Extent) - minY;
        Transform root = NewChild($"Chunk {coord.x},{coord.y}", chunkParent);
        Transform ground = NewChild("Grass Ground", root);
        ground.localPosition = new Vector3(minX + width * .5f, minY + height * .5f, 0);
        SpriteRenderer renderer = MakeRenderer(ground, art.grassGround, "Ground", -10);
        renderer.drawMode = SpriteDrawMode.Tiled;
        renderer.tileMode = SpriteTileMode.Continuous;
        renderer.size = new Vector2(width, height);
        var chunk = new ChunkRuntime
        {
            Root = root,
            Foliage = NewChild("Vegetation", root),
            MinX = minX, MinY = minY, Width = width, Height = height
        };
        chunks.Add(coord, chunk);
        return chunk;
    }

    private void PopulatePending(int budget)
    {
        while (pendingChunks.Count > 0 && budget > 0)
        {
            Vector2Int coord = pendingChunks[0];
            ChunkRuntime chunk = GetOrCreateChunk(coord);
            budget -= PopulateChunk(chunk, budget);
            if (!chunk.Complete) return;
            pendingChunks.RemoveAt(0);
        }
    }

    private int PopulateChunk(ChunkRuntime chunk, int budget)
    {
        int count = Mathf.Min(budget, chunk.Width * chunk.Height - chunk.NextCell);
        int end = chunk.NextCell + count;
        for (; chunk.NextCell < end; chunk.NextCell++)
        {
            Vector2Int cell = new Vector2Int(chunk.MinX + chunk.NextCell % chunk.Width,
                chunk.MinY + chunk.NextCell / chunk.Width);
            if (!TryGetResourceKind(cell, out var kind)) continue;
            int remaining = GetRemainingHarvests(cell, kind);
            if (remaining == 0)
            {
                if (kind == ResourceKind.Tree && art.treeStump != null)
                {
                    CreateStump(chunk.Foliage, cell);
                    chunk.CreatedCells.Add(cell);
                }
                continue;
            }

            Sprite sprite = kind == ResourceKind.Tree ? art.tree :
                kind == ResourceKind.Bush ? art.bush : art.grass;
            Plant(chunk.Foliage, sprite, cell, kind, remaining);
            chunk.CreatedCells.Add(cell);
        }
        return count;
    }

    private void UnloadChunk(Vector2Int coord)
    {
        if (!chunks.TryGetValue(coord, out var chunk)) return;
        foreach (Vector2Int cell in chunk.CreatedCells)
        {
            resources.Remove(cell);
            stumps.Remove(cell);
        }
        // Destroy is deferred by Unity; deactivate immediately to eliminate
        // stale colliders and renderers before any replacement can be created.
        if (chunk.Root != null)
        {
            chunk.Root.gameObject.SetActive(false);
            Destroy(chunk.Root.gameObject);
        }
        chunks.Remove(coord);
    }

    private uint CellHash(Vector2Int cell, uint salt)
    {
        unchecked
        {
            uint hash = (uint)worldSeed ^ ((uint)cell.x * 0x9E3779B9u)
                ^ ((uint)cell.y * 0x85EBCA6Bu) ^ salt;
            hash ^= hash >> 16;
            hash *= 0x7FEB352Du;
            hash ^= hash >> 15;
            hash *= 0x846CA68Bu;
            hash ^= hash >> 16;
            return hash;
        }
    }

    private float Sample01(Vector2Int cell, uint salt)
        => (CellHash(cell, salt) & 0xFFFFFFu) / 16777216f;

    private bool TryGetResourceKind(Vector2Int cell, out ResourceKind kind)
    {
        kind = default;
        if (!InsideWorld(cell) || InSpawnArea(cell) || reservedLadderCells.Contains(cell)) return false;

        // Jittered 3x3 global lattice, independent of the chunk boundaries.
        // This avoids tree placement changing when traversal order changes.
        Vector2Int block = new Vector2Int(FloorDivide(cell.x, 3), FloorDivide(cell.y, 3));
        Vector2Int treeCell = block * 3 + new Vector2Int((int)(CellHash(block, 0xA51u) % 2u),
            (int)(CellHash(block, 0xB62u) % 2u));
        if (cell == treeCell && Mathf.Abs(cell.x) < Extent - 1 && Mathf.Abs(cell.y) < Extent - 1)
        {
            float patch = Mathf.PerlinNoise(noiseX + cell.x * .075f, noiseY + cell.y * .075f);
            if (Sample01(cell, 0xC73u) < treeChance * Mathf.Lerp(.24f, 1.5f, patch))
            {
                kind = ResourceKind.Tree;
                return true;
            }
        }

        float sample = Sample01(cell, 0xD84u);
        if (sample < bushChance)
        {
            kind = ResourceKind.Bush;
            return true;
        }
        if (sample < bushChance + grassChance)
        {
            kind = ResourceKind.Grass;
            return true;
        }
        return false;
    }

    private int GetRemainingHarvests(Vector2Int cell, ResourceKind kind)
    {
        if (remainingHarvestsByCell.TryGetValue(cell, out int remaining)) return remaining;
        return kind == ResourceKind.Tree ? 3 + (int)(CellHash(cell, 0xE95u) % 3u) : 1;
    }

    private void CreateStump(Transform parent, Vector2Int cell)
    {
        Transform stump = NewChild("TreeStump", parent);
        stump.localPosition = new Vector3(cell.x + .5f, cell.y + .5f, 0);
        Transform visual = NewChild("Visual", stump);
        SetVisualPivot(visual, art.treeStump);
        MakeRenderer(visual, art.treeStump, "Ground", 2);
        stumps[cell] = stump;
    }

    private static bool InSpawnArea(Vector2Int cell)
        => Mathf.Abs(cell.x) <= SpawnClearance && Mathf.Abs(cell.y) <= SpawnClearance;

    private static Transform NewChild(string name, Transform parent)
    {
        var child = new GameObject(name);
        // Parenting to an object in a different loaded scene transfers the
        // child to its scene as well.
        if (child.scene != parent.gameObject.scene)
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(child, parent.gameObject.scene);
        child.transform.SetParent(parent, false);
        return child.transform;
    }

    private SpriteRenderer MakeRenderer(Transform target, Sprite sprite, string sortingLayer, int order)
    {
        WorldLayerController.MarkSurfaceVisual(target.gameObject);
        var sr = target.gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingLayerName = sortingLayer;
        sr.sortingOrder = order;
        if (worldMaterial != null) sr.sharedMaterial = worldMaterial;
        return sr;
    }

    private void Plant(Transform parent, Sprite sprite, Vector2Int cell, ResourceKind kind, int remaining)
    {
        bool tree = kind == ResourceKind.Tree;
        Transform plant = NewChild(kind.ToString(), parent);
        plant.localPosition = new Vector3(cell.x + .5f, cell.y + .5f, 0);
        Transform visual = NewChild("Visual", plant);
        SetVisualPivot(visual, sprite);
        var renderer = MakeRenderer(visual, sprite, tree ? "Player" : "Ground",
            tree ? -Mathf.FloorToInt((cell.y + .5f) * 16f) : 1);
        BoxCollider2D trunk = null;
        if (tree)
        {
            trunk = plant.gameObject.AddComponent<BoxCollider2D>();
            trunk.size = new Vector2(.55f, .42f);
            trunk.offset = new Vector2(0, .21f);
            int obstacleLayer = LayerMask.NameToLayer("Building");
            if (obstacleLayer >= 0) plant.gameObject.layer = obstacleLayer;
        }
        resources.Add(cell, new GatherTarget
        {
            Cell = cell,
            Kind = kind,
            Root = plant,
            Renderer = renderer,
            Trunk = trunk,
            ItemId = tree ? "wood" : "grass",
            DisplayName = tree ? "나무" : kind == ResourceKind.Bush ? "덤불" : "풀",
            RemainingHarvests = remaining,
            Amount = tree ? 1 : Mathf.Max(1, kind == ResourceKind.Bush ? bushYield : grassYield)
        });
    }

    private static void SetVisualPivot(Transform visual, Sprite sprite)
    {
        float ppu = Mathf.Max(1, sprite.pixelsPerUnit);
        visual.localPosition = new Vector3((sprite.pivot.x - sprite.rect.width * .5f) / ppu,
            sprite.pivot.y / ppu, 0);
    }

    public bool CanGather(GatherTarget target, Vector3 player, int range)
    {
        if (!WorldLayerController.IsSurface || target == null || target.Root == null || target.Renderer == null ||
            !resources.TryGetValue(target.Cell, out var current) || !ReferenceEquals(current, target)) return false;
        Vector2Int cell = WorldToLocalCell(player);
        return Mathf.Abs(cell.x - target.Cell.x) <= range && Mathf.Abs(cell.y - target.Cell.y) <= range;
    }

    public GatherTarget FindGatherTarget(Vector3 player, Vector3 pointer, bool usePointer,
        int automaticRange, int pointerRange, out int selectedRange)
    {
        GatherTarget underPointer = null, nearest = null;
        float pointerDistance = float.MaxValue, nearestDistance = float.MaxValue;
        Vector2Int cell = WorldToLocalCell(player);
        int range = Mathf.Max(automaticRange, pointerRange);
        for (int x = -range; x <= range; x++)
        for (int y = -range; y <= range; y++)
        {
            if (!resources.TryGetValue(cell + new Vector2Int(x, y), out var node) ||
                node.Root == null || node.Renderer == null) continue;
            Vector2 position = node.Position;
            if (usePointer && Mathf.Abs(x) <= pointerRange && Mathf.Abs(y) <= pointerRange &&
                node.Renderer.bounds.Contains(new Vector3(pointer.x, pointer.y, node.Renderer.bounds.center.z)))
            {
                float distance = ((Vector2)pointer - position).sqrMagnitude;
                if (distance < pointerDistance)
                {
                    underPointer = node;
                    pointerDistance = distance;
                }
            }
            if (Mathf.Abs(x) <= automaticRange && Mathf.Abs(y) <= automaticRange)
            {
                float distance = ((Vector2)player - position).sqrMagnitude;
                if (distance < nearestDistance)
                {
                    nearest = node;
                    nearestDistance = distance;
                }
            }
        }
        selectedRange = underPointer != null ? pointerRange : automaticRange;
        return underPointer ?? nearest;
    }

    public bool TryGather(GatherTarget target, PlayerInventory inventory, int range, out ItemData item)
    {
        item = null;
        if (inventory == null || !CanGather(target, inventory.transform.position, range)) return false;
        var database = ItemDatabase.Instance;
        if (database == null || target.RemainingHarvests <= 0) return false;
        item = database.GetItemData(target.ItemId);
        bool tree = target.Kind == ResourceKind.Tree;
        ItemData grass = tree ? database.GetItemData("grass") : null;
        // Never spend a harvest if the required item data is missing.
        if (item == null || (tree && grass == null)) return false;

        int grassAmount = tree ? harvestRandom.Next(0, 3) : 0;
        target.RemainingHarvests--;
        remainingHarvestsByCell[target.Cell] = target.RemainingHarvests;
        if (target.RemainingHarvests == 0)
            Deplete(target);

        if (grassAmount > 0)
        {
            inventory.AddItems(new[]
            {
                new ItemAmount { item = item, amount = target.Amount },
                new ItemAmount { item = grass, amount = grassAmount }
            });
        }
        else inventory.AddItem(item, target.Amount);
        return true;
    }

    private void Deplete(GatherTarget target)
    {
        resources.Remove(target.Cell);
        if (target.Kind == ResourceKind.Tree && art != null && art.treeStump != null)
        {
            target.Root.name = "TreeStump";
            stumps[target.Cell] = target.Root;
            if (target.Trunk != null) target.Trunk.enabled = false;
            target.Renderer.sprite = art.treeStump;
            target.Renderer.sortingLayerName = "Ground";
            target.Renderer.sortingOrder = 2;
            SetVisualPivot(target.Renderer.transform, art.treeStump);
        }
        else
        {
            target.Root.gameObject.SetActive(false);
            Destroy(target.Root.gameObject);
        }
    }

    private static void AddWall(Transform parent, string name, Vector2 position, Vector2 size)
    {
        Transform wall = NewChild(name, parent);
        wall.localPosition = position;
        wall.gameObject.AddComponent<BoxCollider2D>().size = size;
        int layer = LayerMask.NameToLayer("Building");
        if (layer >= 0) wall.gameObject.layer = layer;
    }
}





