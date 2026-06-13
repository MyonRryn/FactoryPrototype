using UnityEngine;

public class SimpleMining : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Grid grid;
    [SerializeField] private ResourceMap resourceMap;

    [Header("Mining Settings")]
    [SerializeField] private int miningRange = 1;
    [SerializeField] private ItemType miningResourceType = ItemType.IronOre;
    [SerializeField] private int miningAmount = 1;

    private PlayerInventory inventory;

    void Awake()
    {
        inventory = GetComponent<PlayerInventory>();
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.E))
        {
            TryMine();
        }

        if (Input.GetKeyDown(KeyCode.I))
        {
            if (inventory != null)
            {
                inventory.PrintInventory();
            }
        }
    }

    private void TryMine()
    {
        if (grid == null)
        {
            Debug.LogWarning("SimpleMining에 Grid가 연결되어 있지 않아.");
            return;
        }

        if (resourceMap == null)
        {
            Debug.LogWarning("SimpleMining에 ResourceMap이 연결되어 있지 않아.");
            return;
        }

        if (inventory == null)
        {
            Debug.LogWarning("PlayerInventory가 Player에 붙어있지 않아.");
            return;
        }

        Vector3Int playerCell = grid.WorldToCell(transform.position);

        bool foundResource = resourceMap.TryFindNearbyResourceCell(
            playerCell,
            miningRange,
            miningResourceType,
            out Vector3Int resourceCell
        );

        if (!foundResource)
        {
            Debug.Log("주변에 채굴 가능한 철광석이 없어.");
            return;
        }

        inventory.AddItem(miningResourceType, miningAmount);

        Debug.Log("수동 채굴 성공: " + miningResourceType + " / 위치: " + resourceCell);
    }
}