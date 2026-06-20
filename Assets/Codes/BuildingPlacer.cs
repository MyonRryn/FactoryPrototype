using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public class BuildingPlacer : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Grid grid;
    [SerializeField] private Tilemap groundTilemap;
    [SerializeField] private Transform buildingParent;
    [SerializeField] private GameObject minerPrefab;
    [SerializeField] private PlayerInventory playerInventory;
    [SerializeField] private ResourceMap resourceMap;

    [Header("Placement Rules")]
    [SerializeField] private bool requireGroundTile = false;

    [Header("Miner Cost")]
    [SerializeField] private ItemType minerCostItemType = ItemType.IronOre;
    [SerializeField] private int minerCostAmount = 5;

    [Header("Dismantle")]
    [SerializeField, Range(0f, 1f)] private float dismantleRefundRate = 1f;

    [Header("Interaction")]
    [SerializeField] private float doubleClickThreshold = 0.3f;

    [Header("Ghost")]
    [SerializeField] private Color validGhostColor = new Color(0.1f, 0.55f, 1f, 0.5f);
    [SerializeField] private Color invalidGhostColor = new Color(1f, 0.15f, 0.15f, 0.5f);

    [Header("Placed Building Collision")]
    [SerializeField] private bool enablePlacedBuildingCollision = true;
    [SerializeField] private bool addColliderIfMissing = true;
    [SerializeField] private Vector2 defaultMinerColliderSize = new Vector2(2f, 1f);
    [SerializeField] private Vector2 defaultMinerColliderOffset = Vector2.zero;

    private Dictionary<Vector3Int, BuildingInstance> placedBuildings = new Dictionary<Vector3Int, BuildingInstance>();

    private bool isPlacingMiner = false;
    private bool isDismantleMode = false;

    private int placementRotationIndex = 0;
    private GameObject ghostObject;

    private Vector3Int currentAnchorCell;
    private List<Vector3Int> currentFootprint = new List<Vector3Int>();
    private bool currentPlacementValid = false;

    private BuildingInstance lastClickedBuilding;
    private float lastClickTime = -999f;

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Alpha1))
        {
            ToggleMinerPlacementMode();
        }

        if (Input.GetKeyDown(KeyCode.F))
        {
            ToggleDismantleMode();
        }

        if (isPlacingMiner)
        {
            HandlePlacementMode();
            return;
        }

        if (isDismantleMode)
        {
            HandleDismantleMode();
            return;
        }

        HandleNormalMode();
    }

    private void ToggleMinerPlacementMode()
    {
        if (isPlacingMiner)
        {
            CancelPlacement();
            return;
        }

        if (isDismantleMode)
        {
            CancelDismantleMode();
        }

        StartMinerPlacement();
    }

    private void ToggleDismantleMode()
    {
        if (isDismantleMode)
        {
            CancelDismantleMode();
            return;
        }

        if (isPlacingMiner)
        {
            CancelPlacement();
        }

        StartDismantleMode();
    }

    private void HandlePlacementMode()
    {
        if (Input.GetKeyDown(KeyCode.R))
        {
            RotatePlacement();
        }

        UpdateGhost();

        if (Input.GetMouseButtonDown(0))
        {
            TryConfirmMinerPlacement();
        }

        if (Input.GetMouseButtonDown(1))
        {
            CancelPlacement();
        }
    }

    private void HandleDismantleMode()
    {
        if (Input.GetMouseButtonDown(0))
        {
            TryDismantleBuilding();
        }

        if (Input.GetMouseButtonDown(1))
        {
            CancelDismantleMode();
        }
    }

    private void HandleNormalMode()
    {
        if (!Input.GetMouseButtonDown(0))
        {
            return;
        }

        TryInteractWithBuilding();
    }

    private void StartMinerPlacement()
    {
        if (!HasRequiredReferences())
        {
            return;
        }

        if (minerPrefab == null)
        {
            Debug.LogWarning("Miner 프리팹이 연결되어 있지 않아.");
            return;
        }

        if (resourceMap == null)
        {
            Debug.LogWarning("ResourceMap이 연결되어 있지 않아.");
            return;
        }

        isDismantleMode = false;
        isPlacingMiner = true;
        placementRotationIndex = 0;

        ghostObject = Instantiate(minerPrefab);
        ghostObject.name = "Miner Ghost";

        DisableGhostGameplayComponents(ghostObject);
        SetupGhostVisuals(ghostObject, invalidGhostColor);

        Debug.Log("Miner 설치 모드 시작");
    }


    private void StartDismantleMode()
    {
        isDismantleMode = true;

        Debug.Log("해체 모드 시작");
    }

    private void CancelPlacement()
    {
        ClearGhost();

        isPlacingMiner = false;

        Debug.Log("설치 취소");
    }

    private void FinishPlacement()
    {
        ClearGhost();

        isPlacingMiner = false;
    }

    private void CancelDismantleMode()
    {
        isDismantleMode = false;

        Debug.Log("해체 모드 취소");
    }

    private void ClearGhost()
    {
        if (ghostObject != null)
        {
            Destroy(ghostObject);
        }

        ghostObject = null;
    }

    private void RotatePlacement()
    {
        placementRotationIndex++;

        if (placementRotationIndex >= 4)
        {
            placementRotationIndex = 0;
        }
    }

    private void UpdateGhost()
    {
        if (ghostObject == null)
        {
            return;
        }

        currentAnchorCell = GetMouseCellPosition();
        currentFootprint = GetMinerFootprint(currentAnchorCell, placementRotationIndex);

        Vector3 centerPosition = GetFootprintCenterWorld(currentFootprint);

        ghostObject.transform.position = centerPosition;
        ghostObject.transform.rotation = Quaternion.Euler(0f, 0f, placementRotationIndex * 90f);

        currentPlacementValid = CanPlaceMinerAt(currentAnchorCell, currentFootprint, false);

        if (currentPlacementValid)
        {
            SetGhostColor(validGhostColor);
        }
        else
        {
            SetGhostColor(invalidGhostColor);
        }
    }

    private void TryConfirmMinerPlacement()
    {
        if (!isPlacingMiner)
        {
            return;
        }

        UpdateGhost();

        if (!currentPlacementValid)
        {
            CanPlaceMinerAt(currentAnchorCell, currentFootprint, true);
            return;
        }

        bool removedCost = playerInventory.RemoveItem(minerCostItemType, minerCostAmount);

        if (!removedCost)
        {
            Debug.Log("설치 비용이 부족해.");
            return;
        }

        PlaceBuilding(
            minerPrefab,
            currentAnchorCell,
            currentFootprint,
            minerCostItemType,
            minerCostAmount,
            placementRotationIndex
        );

        FinishPlacement();
    }

    private bool CanPlaceMinerAt(Vector3Int anchorCell, List<Vector3Int> footprintCells, bool showLog)
    {
        if (resourceMap == null)
        {
            if (showLog)
            {
                Debug.LogWarning("ResourceMap이 연결되어 있지 않아.");
            }

            return false;
        }

        if (playerInventory == null)
        {
            if (showLog)
            {
                Debug.LogWarning("PlayerInventory가 연결되어 있지 않아.");
            }

            return false;
        }

        if (!resourceMap.HasAnyResource(anchorCell))
        {
            if (showLog)
            {
                Debug.Log("마우스가 올라간 칸에 자원 노드가 있어야 설치할 수 있어.");
            }

            return false;
        }

        if (!playerInventory.HasItem(minerCostItemType, minerCostAmount))
        {
            if (showLog)
            {
                Debug.Log("설치 비용 부족: " + minerCostItemType + " " + minerCostAmount + "개 필요");
            }

            return false;
        }

        for (int i = 0; i < footprintCells.Count; i++)
        {
            Vector3Int cell = footprintCells[i];

            if (placedBuildings.ContainsKey(cell))
            {
                if (showLog)
                {
                    Debug.Log("설치 범위에 이미 건물이 있어.");
                }

                return false;
            }

            if (requireGroundTile && groundTilemap != null && !groundTilemap.HasTile(cell))
            {
                if (showLog)
                {
                    Debug.Log("설치 범위에 바닥 타일이 없는 칸이 있어.");
                }

                return false;
            }
        }

        return true;
    }

    private List<Vector3Int> GetMinerFootprint(Vector3Int anchorCell, int rotationIndex)
    {
        List<Vector3Int> cells = new List<Vector3Int>();

        Vector3Int direction = GetDirectionByRotation(rotationIndex);

        cells.Add(anchorCell);
        cells.Add(anchorCell + direction);

        return cells;
    }

    private Vector3Int GetDirectionByRotation(int rotationIndex)
    {
        int normalizedRotation = rotationIndex % 4;

        if (normalizedRotation < 0)
        {
            normalizedRotation += 4;
        }

        switch (normalizedRotation)
        {
            case 0:
                return new Vector3Int(1, 0, 0);

            case 1:
                return new Vector3Int(0, 1, 0);

            case 2:
                return new Vector3Int(-1, 0, 0);

            case 3:
                return new Vector3Int(0, -1, 0);

            default:
                return new Vector3Int(1, 0, 0);
        }
    }

    private Vector3 GetFootprintCenterWorld(List<Vector3Int> footprintCells)
    {
        Vector3 totalPosition = Vector3.zero;

        for (int i = 0; i < footprintCells.Count; i++)
        {
            totalPosition += grid.GetCellCenterWorld(footprintCells[i]);
        }

        Vector3 centerPosition = totalPosition / footprintCells.Count;
        centerPosition.z = 0f;

        return centerPosition;
    }

    private void PlaceBuilding(
        GameObject buildingPrefab,
        Vector3Int anchorCell,
        List<Vector3Int> footprintCells,
        ItemType costItemType,
        int costAmount,
        int rotationIndex
    )
    {
        Vector3 placePosition = GetFootprintCenterWorld(footprintCells);
        Quaternion rotation = Quaternion.Euler(0f, 0f, rotationIndex * 90f);

        GameObject building = Instantiate(buildingPrefab, placePosition, rotation, buildingParent);
        building.name = buildingPrefab.name + " " + anchorCell;

        SetupPlacedBuildingCollision(building);

        MinerBuilding minerBuilding = building.GetComponent<MinerBuilding>();

        if (minerBuilding != null && resourceMap != null)
        {
            if (resourceMap.TryGetResourceType(anchorCell, out ItemType resourceType))
            {
                minerBuilding.SetProducedItemType(resourceType);
            }
        }

        BuildingInstance buildingInstance = building.GetComponent<BuildingInstance>();

        if (buildingInstance == null)
        {
            buildingInstance = building.AddComponent<BuildingInstance>();
        }

        buildingInstance.Initialize(anchorCell, footprintCells, costItemType, costAmount, rotationIndex);

        for (int i = 0; i < footprintCells.Count; i++)
        {
            placedBuildings.Add(footprintCells[i], buildingInstance);
        }

        Debug.Log("건물 설치: " + building.name);
    }

    private void SetupPlacedBuildingCollision(GameObject building)
    {
        if (!enablePlacedBuildingCollision)
        {
            return;
        }

        Collider2D[] colliders = building.GetComponentsInChildren<Collider2D>(true);

        if (colliders.Length == 0 && addColliderIfMissing)
        {
            BoxCollider2D boxCollider = building.AddComponent<BoxCollider2D>();
            boxCollider.size = defaultMinerColliderSize;
            boxCollider.offset = defaultMinerColliderOffset;
            boxCollider.isTrigger = false;

            colliders = building.GetComponentsInChildren<Collider2D>(true);

            Debug.Log("설치된 건물에 Collider2D가 없어서 BoxCollider2D를 자동으로 추가했어.");
        }

        for (int i = 0; i < colliders.Length; i++)
        {
            colliders[i].enabled = true;
            colliders[i].isTrigger = false;
        }
    }

    private void TryInteractWithBuilding()
    {
        Vector3Int cellPosition = GetMouseCellPosition();

        if (!placedBuildings.ContainsKey(cellPosition))
        {
            return;
        }

        TryCollectFromBuildingByDoubleClick(cellPosition);
    }

    private void TryCollectFromBuildingByDoubleClick(Vector3Int cellPosition)
    {
        BuildingInstance clickedBuilding = placedBuildings[cellPosition];

        bool isDoubleClick =
            lastClickedBuilding == clickedBuilding &&
            Time.time - lastClickTime <= doubleClickThreshold;

        lastClickedBuilding = clickedBuilding;
        lastClickTime = Time.time;

        MinerBuilding clickedMiner = clickedBuilding.GetComponent<MinerBuilding>();

        if (!isDoubleClick)
        {
            if (clickedMiner != null)
            {
                clickedMiner.PrintStorage();
            }

            Debug.Log("한 번 더 빠르게 클릭하면 채굴기 저장물을 회수해.");
            return;
        }

        if (clickedMiner == null)
        {
            Debug.Log("이 건물에서는 회수할 자원이 없어.");
            return;
        }

        clickedMiner.CollectTo(playerInventory);

        lastClickedBuilding = null;
        lastClickTime = -999f;
    }

    private void TryDismantleBuilding()
    {
        if (!HasRequiredReferences())
        {
            return;
        }

        Vector3Int cellPosition = GetMouseCellPosition();

        if (!placedBuildings.ContainsKey(cellPosition))
        {
            Debug.Log("해체할 건물이 없는 칸이야.");
            return;
        }

        BuildingInstance buildingInstance = placedBuildings[cellPosition];

        CollectStoredItemsBeforeDismantle(buildingInstance);

        RefundBuildingCost(buildingInstance);

        for (int i = 0; i < buildingInstance.OccupiedCells.Count; i++)
        {
            Vector3Int occupiedCell = buildingInstance.OccupiedCells[i];

            if (placedBuildings.ContainsKey(occupiedCell))
            {
                placedBuildings.Remove(occupiedCell);
            }
        }

        Destroy(buildingInstance.gameObject);

        Debug.Log("건물 해체: " + cellPosition);
    }

    private void CollectStoredItemsBeforeDismantle(BuildingInstance buildingInstance)
    {
        MinerBuilding minerBuilding = buildingInstance.GetComponent<MinerBuilding>();

        if (minerBuilding == null)
        {
            return;
        }

        if (minerBuilding.StoredAmount <= 0)
        {
            return;
        }

        minerBuilding.CollectTo(playerInventory);
    }

    private void RefundBuildingCost(BuildingInstance buildingInstance)
    {
        int refundAmount = Mathf.FloorToInt(buildingInstance.CostAmount * dismantleRefundRate);

        if (refundAmount <= 0)
        {
            Debug.Log("회수된 자원 없음");
            return;
        }

        playerInventory.AddItem(buildingInstance.CostItemType, refundAmount);

        Debug.Log("해체 회수: " + buildingInstance.CostItemType + " +" + refundAmount);
    }

    private bool HasRequiredReferences()
    {
        if (grid == null)
        {
            Debug.LogWarning("Grid가 연결되어 있지 않아.");
            return false;
        }

        if (playerInventory == null)
        {
            Debug.LogWarning("PlayerInventory가 연결되어 있지 않아.");
            return false;
        }

        return true;
    }

    private Vector3Int GetMouseCellPosition()
    {
        Vector3 mouseWorldPosition = Camera.main.ScreenToWorldPoint(Input.mousePosition);
        mouseWorldPosition.z = 0f;

        return grid.WorldToCell(mouseWorldPosition);
    }

    private void DisableGhostGameplayComponents(GameObject ghost)
    {
        MinerBuilding[] minerBuildings = ghost.GetComponentsInChildren<MinerBuilding>(true);

        for (int i = 0; i < minerBuildings.Length; i++)
        {
            minerBuildings[i].enabled = false;
        }

        Collider2D[] colliders2D = ghost.GetComponentsInChildren<Collider2D>(true);

        for (int i = 0; i < colliders2D.Length; i++)
        {
            colliders2D[i].enabled = false;
        }

        Rigidbody2D[] rigidbodies2D = ghost.GetComponentsInChildren<Rigidbody2D>(true);

        for (int i = 0; i < rigidbodies2D.Length; i++)
        {
            rigidbodies2D[i].simulated = false;
        }
    }

    private void SetupGhostVisuals(GameObject ghost, Color color)
    {
        SpriteRenderer[] renderers = ghost.GetComponentsInChildren<SpriteRenderer>(true);

        if (renderers.Length == 0)
        {
            Debug.LogWarning("고스트에 SpriteRenderer가 없어. Miner 프리팹을 확인해야 해.");
            return;
        }

        for (int i = 0; i < renderers.Length; i++)
        {
            renderers[i].enabled = true;
            renderers[i].color = color;
            renderers[i].sortingOrder = 50;
        }
    }

    private void SetGhostColor(Color color)
    {
        if (ghostObject == null)
        {
            return;
        }

        SpriteRenderer[] renderers = ghostObject.GetComponentsInChildren<SpriteRenderer>(true);

        for (int i = 0; i < renderers.Length; i++)
        {
            renderers[i].enabled = true;
            renderers[i].color = color;
            renderers[i].sortingOrder = 50;
        }
    }
}