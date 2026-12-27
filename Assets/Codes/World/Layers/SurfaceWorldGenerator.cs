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
    private const int ChunkSize = 16;
    private const int SpawnClearance = 5;
    private Transform generated;
    private Material worldMaterial;
    private MoteSurfaceArt art;

    public Vector3 LocalCellCenter(Vector2Int cell) =>
        transform.TransformPoint(new Vector3(cell.x + .5f, cell.y + .5f, 0));
    public Vector2Int WorldToLocalCell(Vector3 position)
    {
        Vector3 local = transform.InverseTransformPoint(position);
        return new Vector2Int(Mathf.FloorToInt(local.x), Mathf.FloorToInt(local.y));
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
            Plant(foliage, art.tree, cell, "Tree", true);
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
                Plant(foliage, art.bush, cell, "Bush", false);
                bushes++;
            }
            else if (sample < bushChance + grassChance)
            {
                Plant(foliage, art.grass, cell, "Grass", false);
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
        var sr = target.gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingLayerName = sortingLayer;
        sr.sortingOrder = order;
        if (worldMaterial != null) sr.sharedMaterial = worldMaterial;
        return sr;
    }

    private void Plant(Transform parent, Sprite sprite, Vector2Int cell, string name, bool tree)
    {
        Transform plant = NewChild(name, parent);
        plant.localPosition = new Vector3(cell.x + .5f, cell.y + .5f, 0);
        Transform visual = NewChild("Visual", plant);
        // Aseprite sprites are trimmed, with a bottom-center pivot. Respect
        // an edited pivot rather than assuming it never changes.
        float ppu = Mathf.Max(1, sprite.pixelsPerUnit);
        visual.localPosition = new Vector3((sprite.pivot.x - sprite.rect.width * .5f) / ppu,
            sprite.pivot.y / ppu, 0);
        MakeRenderer(visual, sprite, tree ? "Player" : "Ground", tree ? -Mathf.FloorToInt((cell.y + .5f) * 16f) : 1);
        if (tree)
        {
            var trunk = plant.gameObject.AddComponent<BoxCollider2D>();
            trunk.size = new Vector2(.55f, .42f);
            trunk.offset = new Vector2(0, .21f);
            int obstacleLayer = LayerMask.NameToLayer("Building");
            if (obstacleLayer >= 0) plant.gameObject.layer = obstacleLayer;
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
