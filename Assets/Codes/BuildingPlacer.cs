using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public class BuildingPlacer : MonoBehaviour
{
    [SerializeField] private Grid grid;
    [SerializeField] private Tilemap groundTilemap;
    [SerializeField] private Transform buildingParent;
    [SerializeField] private GameObject minerPrefab;

    [SerializeField] private bool requireGroundTile = false;

    private HashSet<Vector3Int> occupiedCells = new HashSet<Vector3Int>();

    void Update()
    {
        if (Input.GetMouseButtonDown(0))
        {
            TryPlaceBuilding(minerPrefab);
        }
    }

    private void TryPlaceBuilding(GameObject buildingPrefab)
    {
        if (grid == null)
        {
            Debug.LogWarning("Grid가 연결되어 있지 않습니다.");
            return;
        }

        if (buildingPrefab == null)
        {
            Debug.LogWarning("설치할 건물 프리팹이 연결되어 있지 않습니다.");
            return;
        }

        Vector3 mouseWorldPosition = Camera.main.ScreenToWorldPoint(Input.mousePosition);
        mouseWorldPosition.z = 0f;

        Vector3Int cellPosition = grid.WorldToCell(mouseWorldPosition);

        if (requireGroundTile && groundTilemap != null && !groundTilemap.HasTile(cellPosition))
        {
            Debug.Log("바닥 타일이 없는 곳에는 설치할 수 없습니다.");
            return;
        }

        if (occupiedCells.Contains(cellPosition))
        {
            Debug.Log("이미 건물이 있는 칸입니다.");
            return;
        }

        Vector3 placePosition = grid.GetCellCenterWorld(cellPosition);
        placePosition.z = 0f;

        GameObject building = Instantiate(buildingPrefab, placePosition, Quaternion.identity, buildingParent);
        building.name = buildingPrefab.name + " " + cellPosition;

        occupiedCells.Add(cellPosition);

        Debug.Log("건물 설치: " + building.name);
    }
}