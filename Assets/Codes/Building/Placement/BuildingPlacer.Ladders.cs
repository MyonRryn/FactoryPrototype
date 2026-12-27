using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

/// <summary>A single permanent 2x2 surface entrance with a linked underground exit.
/// These endpoints deliberately are not production BuildingInstances.</summary>
public partial class BuildingPlacer
{
    public const string LadderBuildingId = "ladder";
    private static readonly Vector2Int LadderSize = new Vector2Int(2, 2);
    private readonly HashSet<Vector3Int> ladderReservedCells = new HashSet<Vector3Int>();
    private SpriteRenderer ladderGhost;
    private SpriteRenderer surfaceLadder;
    private SpriteRenderer undergroundLadder;
    private MoteSurfaceArt ladderArt;

    public bool HasPlacedLadder => surfaceLadder != null && undergroundLadder != null;
    public bool IsLadderPlacement => ladderGhost != null;

    public static bool IsLadderRecipe(BuildingData building)
        => building != null && building.BuildingId == LadderBuildingId;

    private void StartLadderMode(BuildingData building)
    {
        var world = WorldLayerController.Instance;
        if (!WorldLayerController.IsReady || !WorldLayerController.IsSurface || world == null ||
            world.SurfaceWorld == null || grid == null || HasPlacedLadder || !IsLadderRecipe(building))
            return;

        ladderArt = MoteSurfaceArt.Load();
        if (ladderArt == null || !ladderArt.HasLadders)
        {
            Debug.LogWarning("사다리 이미지 연결이 필요해.");
            AudioManager.Play(SoundType.BuildFail);
            return;
        }

        CancelCurrentMode();
        ladderGhost = CreateLadderVisual("사다리 Ghost", ladderArt.ladderDown,
            world.SurfaceWorld.gameObject.scene, world.SurfaceWorld.transform);
        ladderGhost.color = invalidGhostColor;
        UpdateModeUI();
        if (buildingCostUI != null) buildingCostUI.Hide();
        UpdateLadderGhost(out _, out _, out _, out _);
    }

    private SpriteRenderer CreateLadderVisual(string objectName, Sprite sprite, Scene scene, Transform parent)
    {
        var root = new GameObject(objectName);
        if (root.scene != scene) SceneManager.MoveGameObjectToScene(root, scene);
        if (parent != null) root.transform.SetParent(parent, false);
        if (WorldLayerController.IsSurfaceScene(scene)) WorldLayerController.MarkSurfaceVisual(root);
        var renderer = root.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingLayerName = "Ground";
        renderer.sortingOrder = 3;
        var materialSource = groundTilemap != null ? groundTilemap.GetComponent<TilemapRenderer>() : null;
        if (materialSource != null) renderer.sharedMaterial = materialSource.sharedMaterial;
        // Use sprite bounds so the visual occupies precisely 2x2 world cells.
        Vector3 size = sprite.bounds.size;
        root.transform.localScale = new Vector3(2f / Mathf.Max(.001f, size.x),
            2f / Mathf.Max(.001f, size.y), 1f);
        return renderer;
    }

    private static void SetLadderCenter(SpriteRenderer renderer, Vector3 center)
    {
        Vector3 offset = renderer.transform.TransformVector(renderer.sprite.bounds.center);
        renderer.transform.position = center - offset;
    }

    private void CancelLadderPlacement()
    {
        if (ladderGhost == null) return;
        ladderGhost.gameObject.SetActive(false);
        Destroy(ladderGhost.gameObject);
        ladderGhost = null;
        if (buildingCostUI != null) buildingCostUI.Hide();
        UpdateModeUI();
    }

    private void UpdateLadderPlacement()
    {
        if (ladderGhost == null) return;
        if (!WorldLayerController.IsSurface || HasPlacedLadder || GameUIState.IsModalOpen ||
            Input.GetKeyDown(KeyCode.Escape) || Input.GetMouseButtonDown(1))
        {
            CancelLadderPlacement();
            return;
        }

        bool valid = UpdateLadderGhost(out Vector3 surfaceCenter, out Vector3 undergroundCenter,
            out Vector3Int undergroundAnchor, out Vector2Int surfaceAnchor);
        if (!Input.GetMouseButtonDown(0) || GameUIState.IsPlayerInteractionBlockedThisFrame ||
            (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())) return;

        if (!valid)
        {
            Debug.Log("사다리를 설치하려면 지상과 지하 모두 빈 2×2 공간이 필요해.");
            AudioManager.Play(SoundType.BuildFail);
            return;
        }

        var surface = WorldLayerController.Instance.SurfaceWorld;
        surfaceLadder = CreateLadderVisual("지하로 내려가는 사다리", ladderArt.ladderDown,
            surface.gameObject.scene, surface.transform);
        Scene scene = buildingParent != null ? buildingParent.gameObject.scene : grid.gameObject.scene;
        undergroundLadder = CreateLadderVisual("지상으로 올라가는 사다리", ladderArt.ladderUp,
            scene, buildingParent);
        SetLadderCenter(surfaceLadder, surfaceCenter);
        surface.ReserveLadderFootprint(surfaceAnchor, LadderSize);
        SetLadderCenter(undergroundLadder, undergroundCenter);
        for (int x = 0; x < LadderSize.x; x++)
        for (int y = 0; y < LadderSize.y; y++)
            ladderReservedCells.Add(undergroundAnchor + new Vector3Int(x, y, 0));

        CancelLadderPlacement();
        GameUIState.BlockPlayerInteractionForCurrentFrame();
        AudioManager.Play(SoundType.BuildPlace);
    }

    private bool UpdateLadderGhost(out Vector3 surfaceCenter, out Vector3 undergroundCenter,
        out Vector3Int undergroundAnchor, out Vector2Int surfaceAnchor)
    {
        surfaceCenter = undergroundCenter = Vector3.zero;
        undergroundAnchor = Vector3Int.zero;
        surfaceAnchor = Vector2Int.zero;
        var surface = WorldLayerController.Instance != null ? WorldLayerController.Instance.SurfaceWorld : null;
        Camera camera = Camera.main;
        if (surface == null || grid == null || ladderGhost == null || camera == null) return false;

        Vector3 pointer = camera.ScreenToWorldPoint(Input.mousePosition);
        Vector2Int anchor = surface.WorldToLocalCell(pointer);
        surfaceAnchor = anchor;
        Vector3 firstCenter = surface.LocalCellCenter(anchor);
        surfaceCenter = (firstCenter + surface.LocalCellCenter(anchor + LadderSize - Vector2Int.one)) * .5f;
        // Both endpoints share the same logical XY coordinates.
        undergroundAnchor = grid.WorldToCell(firstCenter);
        undergroundAnchor.z = 0;
        undergroundCenter = (grid.GetCellCenterWorld(undergroundAnchor) +
            grid.GetCellCenterWorld(undergroundAnchor + new Vector3Int(LadderSize.x - 1, LadderSize.y - 1, 0))) * .5f;
        SetLadderCenter(ladderGhost, surfaceCenter);

        bool valid = surface.IsClearForLadder(anchor, LadderSize);
        for (int x = 0; valid && x < LadderSize.x; x++)
        for (int y = 0; valid && y < LadderSize.y; y++)
        {
            Vector3Int cell = undergroundAnchor + new Vector3Int(x, y, 0);
            if (IsCellOccupied(cell) || waterCells.Contains(cell) ||
                (resourceMap != null && resourceMap.HasAnyResource(cell)) ||
                (groundTilemap != null && !groundTilemap.HasTile(cell)))
                valid = false;
        }

        ladderGhost.color = valid ? validGhostColor : invalidGhostColor;
        return valid;
    }

    public bool TryGetLadderPosition(Scene destination, out Vector3 position)
    {
        position = Vector3.zero;
        if (!HasPlacedLadder) return false;
        var endpoint = WorldLayerController.IsSurfaceScene(destination) ? surfaceLadder : undergroundLadder;
        if (endpoint.gameObject.scene != destination) return false;
        position = endpoint.bounds.center;
        return true;
    }

    public bool TryGetNearbyLadder(Vector3 playerPosition, out Vector3 promptPosition)
    {
        promptPosition = Vector3.zero;
        if (!HasPlacedLadder || IsLadderPlacement) return false;
        var endpoint = WorldLayerController.IsSurface ? surfaceLadder : undergroundLadder;
        Bounds bounds = endpoint.bounds;
        Vector3 point = new Vector3(playerPosition.x, playerPosition.y, bounds.center.z);
        if (Vector2.Distance(point, bounds.ClosestPoint(point)) > .8f) return false;
        promptPosition = new Vector3(bounds.center.x, bounds.max.y + .15f, bounds.center.z);
        return true;
    }

    public bool TryUseLadder(Vector3 playerPosition)
    {
        if (!TryGetNearbyLadder(playerPosition, out _)) return false;
        var destination = WorldLayerController.IsSurface ? undergroundLadder : surfaceLadder;
        Vector3 target = destination.bounds.center;
        target.z = playerPosition.z;
        return WorldLayerController.Instance != null && WorldLayerController.Instance.SwitchViaLadder(target);
    }
}


