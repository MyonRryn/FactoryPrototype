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

    [Header("Placement Rules")]
    [SerializeField] private bool requireGroundTile = false;

    [Header("Miner Cost")]
    [SerializeField] private ItemType minerCostItemType = ItemType.IronOre;
    [SerializeField] private int minerCostAmount = 5;

    private Dictionary<Vector3Int, BuildingInstance> placedBuildings = new Dictionary<Vector3Int, BuildingInstance>();

    void Update()
    {
        if (Input.GetMouseButtonDown(0))
        {
            TryPlaceMiner();
        }
    }

    private void TryPlaceMiner()
    {
        if (grid == null)
        {
            Debug.LogWarning("Grid가 연결되어 있지 않습니다.");
            return;
        }

        if (minerPrefab == null)
        {
            Debug.LogWarning("Miner 프리팹이 연결되어 있지 않습니다.");
            return;
        }

        if (playerInventory == null)
        {
            Debug.LogWarning("PlayerInventory가 연결되어 있지 않습니다.");
            return;
        }

        Vector3Int cellPosition = GetMouseCellPosition();

        if (!CanPlaceAt(cellPosition))
        {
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
            Debug.Log("바닥 타일이 없는 곳에는 설치할 수 없습니다.");
            return false;
        }

        if (placedBuildings.ContainsKey(cellPosition))
        {
            Debug.Log("이미 건물이 있는 칸입니다.");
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
}