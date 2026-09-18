using UnityEngine;
using UnityEngine.Tilemaps;

public class BackgroundTilemapGenerator : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Tilemap backgroundTilemap;
    [SerializeField] private TileBase groundTile;

    [Header("Generation Area")]
    [SerializeField] private Vector2Int minCell =
        new Vector2Int(-50, -50);

    [SerializeField] private Vector2Int maxCell =
        new Vector2Int(49, 49);

    [SerializeField] private bool generateOnStart = true;

    private void Start()
    {
        if (generateOnStart)
        {
            GenerateBackground();
        }
    }

    [ContextMenu("Generate Background")]
    public void GenerateBackground()
    {
        if (backgroundTilemap == null)
        {
            Debug.LogWarning("Background Tilemap이 연결되지 않았어.");
            return;
        }

        if (groundTile == null)
        {
            Debug.LogWarning("Ground Tile이 연결되지 않았어.");
            return;
        }

        backgroundTilemap.ClearAllTiles();

        for (int x = minCell.x; x <= maxCell.x; x++)
        {
            for (int y = minCell.y; y <= maxCell.y; y++)
            {
                backgroundTilemap.SetTile(
                    new Vector3Int(x, y, 0),
                    groundTile
                );
            }
        }

        backgroundTilemap.CompressBounds();

        Debug.Log(
            $"배경 생성 완료: " +
            $"{maxCell.x - minCell.x + 1} × " +
            $"{maxCell.y - minCell.y + 1}"
        );
    }
}