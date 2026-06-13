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

    private Dictionary<Vector3Int, BuildingInstance> placedBuildings = new Dictionary<Vector3Int, BuildingInstance>();

    private Vector3Int lastClickedCell;
    private float lastClickTime = -999f;

    void Update()
    {
        if (Input.GetMouseButtonDown(0))
        {
            HandleLeftClick();
        }

        if (Input.GetMouseButtonDown(1))
        {
            TryDismantleBuilding();
        }
    }

    private void HandleLeftClick()
    {
        if (!HasRequiredReferences())
        {
            return;
        }

        Vector3Int cellPosition = GetMouseCellPosition();

        if (placedBuildings.ContainsKey(cellPosition))
        {
            TryCollectFromBuildingByDoubleClick(cellPosition);
            return;
        }

        TryPlaceMiner(cellPosition);
    }

    private void TryPlaceMiner(Vector3Int cellPosition)
    {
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

        if (!CanPlaceAt(cellPosition))
        {
            return;
        }

        if (!resourceMap.HasResource(cellPosition, ItemType.IronOre))
        {
            Debug.Log("Miner는 철광석 매장지 위에만 설치할 수 있어.");
            return;
        }

        if (!playerInventory.HasItem(minerCostItemType, minerCostAmount))
        {
            Debug.Log("설치 비용 부족: " + minerCostItemType + " " + minerCostAmount + "개 필요");
            return;
        }

        playerInventory.RemoveItem(minerCostItemType, minerCostAmount);

        PlaceBuilding(minerPrefab, cellPosition, minerCostItemType, minerCostAmount);
    }

    private void TryCollectFromBuildingByDoubleClick(Vector3Int cellPosition)
    {
        bool isDoubleClick =
            lastClickedCell == cellPosition &&
            Time.time - lastClickTime <= doubleClickThreshold;

        lastClickedCell = cellPosition;
        lastClickTime = Time.time;

        if (!isDoubleClick)
        {
            BuildingInstance clickedBuilding = placedBuildings[cellPosition];
            MinerBuilding clickedMiner = clickedBuilding.GetComponent<MinerBuilding>();

            if (clickedMiner != null)
            {
                clickedMiner.PrintStorage();
            }

            Debug.Log("한 번 더 빠르게 클릭하면 채굴기 저장물을 회수해.");
            return;
        }

        BuildingInstance buildingInstance = placedBuildings[cellPosition];
        MinerBuilding minerBuilding = buildingInstance.GetComponent<MinerBuilding>();

        if (minerBuilding == null)
        {
            Debug.Log("이 건물에서는 회수할 자원이 없어.");
            return;
        }

        minerBuilding.CollectTo(playerInventory);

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

        placedBuildings.Remove(cellPosition);

        Destroy(buildingInstance.gameObject);

        Debug.Log("건물 해체: " + cellPosition);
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

    private bool CanPlaceAt(Vector3Int cellPosition)
    {
        if (requireGroundTile && groundTilemap != null && !groundTilemap.HasTile(cellPosition))
        {
            Debug.Log("바닥 타일이 없는 곳에는 설치할 수 없어.");
            return false;
        }

        if (placedBuildings.ContainsKey(cellPosition))
        {
            Debug.Log("이미 건물이 있는 칸이야.");
            return false;
        }

        return true;
    }

    private void PlaceBuilding(GameObject buildingPrefab, Vector3Int cellPosition, ItemType costItemType, int costAmount)
    {
        Vector3 placePosition = grid.GetCellCenterWorld(cellPosition);
        placePosition.z = 0f;

        GameObject building = Instantiate(buildingPrefab, placePosition, Quaternion.identity, buildingParent);
        building.name = buildingPrefab.name + " " + cellPosition;

        BuildingInstance buildingInstance = building.GetComponent<BuildingInstance>();

        if (buildingInstance == null)
        {
            buildingInstance = building.AddComponent<BuildingInstance>();
        }

        buildingInstance.Initialize(cellPosition, costItemType, costAmount);

        placedBuildings.Add(cellPosition, buildingInstance);

        Debug.Log("건물 설치: " + building.name);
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
}