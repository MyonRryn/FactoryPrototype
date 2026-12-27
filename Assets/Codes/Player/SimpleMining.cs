using UnityEngine;

/// <summary>
/// 실제 채굴 판정과 보상을 담당해.
/// E 입력과 대상 선택은 PlayerInteractionController가 처리해.
/// </summary>
public class SimpleMining : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Grid grid;
    [SerializeField] private ResourceMap resourceMap;
    [SerializeField] private BuildingPlacer buildingPlacer;

    [Header("Mining Settings")]
    [SerializeField] private int miningAmount = 1;
    [SerializeField] private float miningCooldown = 0.5f;

    [Header("Interaction Controller")]
    [Tooltip("PlayerInteractionController가 없으면 실행 시 자동으로 추가해.")]
    [SerializeField] private bool autoAddInteractionController = true;

    [Header("Debug")]
    [SerializeField] private KeyCode printInventoryKey = KeyCode.None;

    private PlayerInventory inventory;
    private PlayerMovement playerMovement;
    private float nextMiningTime;

    public ResourceMap ResourceMap => resourceMap;

    private void Awake()
    {
        inventory = GetComponent<PlayerInventory>();
        playerMovement = GetComponent<PlayerMovement>();

        if (resourceMap == null)
        {
            resourceMap = FindFirstObjectByType<ResourceMap>();
        }

        if (buildingPlacer == null)
        {
            buildingPlacer = FindFirstObjectByType<BuildingPlacer>();
        }

        if (autoAddInteractionController &&
            GetComponent<PlayerInteractionController>() == null)
        {
            gameObject.AddComponent<PlayerInteractionController>();
        }
    }

    private void Update()
    {
        if (printInventoryKey != KeyCode.None &&
            Input.GetKeyDown(printInventoryKey) &&
            inventory != null)
        {
            inventory.PrintInventory();
        }
    }

    public bool TryGetClosestMineableResource(
        int interactionRange,
        out Vector3Int resourceCell,
        out ItemData resourceType
    )
    {
        resourceCell = Vector3Int.zero;
        resourceType = default;

        if (WorldLayerController.IsSurface || grid == null || resourceMap == null)
        {
            return false;
        }

        Vector3Int playerCell = grid.WorldToCell(transform.position);

        return resourceMap.TryFindClosestResourceCell(
            playerCell,
            Mathf.Max(0, interactionRange),
            IsCellMineable,
            out resourceCell,
            out resourceType
        );
    }

    public bool TryGetMineableResourceAtCell(
        Vector3Int resourceCell,
        out ItemData resourceType
    )
    {
        resourceType = default;

        if (!IsCellMineable(resourceCell) || resourceMap == null)
        {
            return false;
        }

        return resourceMap.TryGetResourceItem(resourceCell, out resourceType);
    }

    public bool IsCellMineable(Vector3Int resourceCell)
    {
        if (WorldLayerController.IsSurface || resourceMap == null || !resourceMap.HasAnyResource(resourceCell))
        {
            return false;
        }

        // 일반 건물뿐 아니라 허브 바닥도 5×3 점유 셀로 등록되므로
        // 그 아래에 있는 광물은 수동 채굴할 수 없어.
        if (buildingPlacer != null && buildingPlacer.IsCellOccupied(resourceCell))
        {
            return false;
        }

        return true;
    }

    public bool TryMineCellWithCooldown(
        Vector3Int resourceCell,
        ItemData expectedResourceType
    )
    {
        if (Time.time < nextMiningTime)
        {
            return false;
        }

        if (!TryMineCell(resourceCell, expectedResourceType))
        {
            return false;
        }

        nextMiningTime = Time.time + miningCooldown;
        return true;
    }

    private bool TryMineCell(
        Vector3Int resourceCell,
        ItemData expectedResourceType
    )
    {
        if (resourceMap == null)
        {
            Debug.LogWarning("SimpleMining에 ResourceMap이 연결되어 있지 않아.");
            return false;
        }

        if (inventory == null)
        {
            Debug.LogWarning("PlayerInventory가 Player에 붙어있지 않아.");
            return false;
        }

        if (!IsCellMineable(resourceCell))
        {
            return false;
        }

        if (!resourceMap.TryGetResourceItem(
            resourceCell,
            out ItemData currentResourceType
        ))
        {
            return false;
        }

        if (!ItemDataIdentity.Same(currentResourceType, expectedResourceType))
        {
            return false;
        }

        inventory.AddItem(currentResourceType, miningAmount);
        AudioManager.Play(SoundType.PlayerMine);

        if (playerMovement != null)
        {
            playerMovement.PlayMiningSprite();
        }

        Debug.Log(
            "수동 채굴 성공: " + currentResourceType +
            " +" + miningAmount +
            " / 위치: " + resourceCell
        );

        return true;
    }
}

