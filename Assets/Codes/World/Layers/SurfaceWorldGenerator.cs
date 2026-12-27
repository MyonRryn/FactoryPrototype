using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Seeded natural surface; it deliberately has no Grid, BuildingPlacer or
/// ResourceMap registration. Coordinates are local to the separate world.
/// Grass background is chunked, and flora has no per-object Update loops.
/// </summary>
public sealed class SurfaceWorldGenerator : MonoBehaviour
{
    [SerializeField, Range(12, 100)] private int halfSize = 50;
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

    private readonly Dictionary<Vector2Int, GatherTarget> resources = new Dictionary<Vector2Int, GatherTarget>();
    public int RemainingResources => resources.Count;
    private const int ChunkSize = 16;
    private const int SpawnClearance = 5;
    private Transform generated;
    private Material worldMaterial;
    private MoteSurfaceArt art;
    private System.Random harvestRandom;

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
            if (cell.x < -halfSize || cell.x >= halfSize || cell.y < -halfSize ||
                cell.y >= halfSize || resources.ContainsKey(cell)) return false;
        }
        return true;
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
        transform.position = origin;
        generated = NewChild("Generated Surface", transform);
        var ground = NewChild("Grass Ground", generated);
        var foliage = NewChild("Vegetation", generated);
        var walls = NewChild("Surface Bounds", generated);

        // Chunking keeps the 100x100 grass field out of the construction Grid,
        // and lets SpriteRenderer cull far-away chunks normally.
        for (int x = -halfSize; x < halfSize; x += ChunkSize)
        for (int y = -halfSize; y < halfSize; y += ChunkSize)
        {
            int w = Mathf.Min(ChunkSize, halfSize - x);
            int h = Mathf.Min(ChunkSize, halfSize - y);
            var chunk = NewChild($"Grass {x},{y}", ground);
            chunk.localPosition = new Vector3(x + w * .5f, y + h * .5f, 0);
            SpriteRenderer sr = MakeRenderer(chunk, art.grassGround, "Ground", -10);
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.tileMode = SpriteTileMode.Continuous;
            sr.size = new Vector2(w, h);
        }

        var rng = new System.Random(seed ^ 0x412D3);
        // Separate from world generation so harvest counts never change vegetation layout.
        harvestRandom = new System.Random(seed ^ 0x54F21);
        float nx = rng.Next(1000) * .13f;
        float ny = rng.Next(1000) * .13f;
        var occupied = new HashSet<Vector2Int>();
        int trees = 0, bushes = 0, grasses = 0;

        // One jittered candidate per 3x3 block avoids dense, overlapping trunks.
        for (int x = -halfSize + 2; x < halfSize - 3; x += 3)
        for (int y = -halfSize + 2; y < halfSize - 3; y += 3)
        {
            var cell = new Vector2Int(x + rng.Next(0, 2), y + rng.Next(0, 2));
            if (InSpawnArea(cell)) continue;
            float patch = Mathf.PerlinNoise(nx + cell.x * .075f, ny + cell.y * .075f);
            if (rng.NextDouble() >= treeChance * Mathf.Lerp(.24f, 1.5f, patch)) continue;
            Plant(foliage, art.tree, cell, ResourceKind.Tree);
            occupied.Add(cell);
            trees++;
        }

        for (int x = -halfSize + 1; x < halfSize - 1; x++)
        for (int y = -halfSize + 1; y < halfSize - 1; y++)
        {
            var cell = new Vector2Int(x, y);
            if (occupied.Contains(cell) || InSpawnArea(cell)) continue;
            float sample = (float)rng.NextDouble();
            if (sample < bushChance)
            {
                Plant(foliage, art.bush, cell, ResourceKind.Bush);
                bushes++;
            }
            else if (sample < bushChance + grassChance)
            {
                Plant(foliage, art.grass, cell, ResourceKind.Grass);
                grasses++;
            }
        }

        float extent = halfSize;
        AddWall(walls, "Left", new Vector2(-extent - .5f, 0), new Vector2(1, extent * 2 + 2));
        AddWall(walls, "Right", new Vector2(extent + .5f, 0), new Vector2(1, extent * 2 + 2));
        AddWall(walls, "Bottom", new Vector2(0, -extent - .5f), new Vector2(extent * 2 + 2, 1));
        AddWall(walls, "Top", new Vector2(0, extent + .5f), new Vector2(extent * 2 + 2, 1));
        Debug.Log($"MOTE Surface: seed {seed}, {halfSize * 2}x{halfSize * 2}, trees {trees}, bushes {bushes}, grass {grasses}.");
        return true;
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

    private void Plant(Transform parent, Sprite sprite, Vector2Int cell, ResourceKind kind)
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
            RemainingHarvests = tree ? harvestRandom.Next(3, 6) : 1,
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




