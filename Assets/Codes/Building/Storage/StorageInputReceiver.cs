using UnityEngine;

/// <summary>
/// 저장소 입력 칸에 배치되는 물류 수신기야.
/// 저장 공간이 없으면 false를 반환해서
/// 아이템을 컨베이어 끝에 유지해.
/// </summary>
public class StorageInputReceiver :
    MonoBehaviour,
    IDirectionalReceiver, IBeltReceiverPreview
{
    public bool CanReceiveItem(ItemData item, Direction incomingMoveDirection)
    {
        if (incomingMoveDirection != InputMoveDirection || item == null) return false;
        ResolveBuildingInventory();
        return buildingInventory != null && buildingInventory.CanAddItem(item);
    }

    [Header("References")]
    [SerializeField] private Grid grid;
    [SerializeField] private BuildingInventory buildingInventory;

    [Header("Input Direction")]
    [Tooltip("켜두면 프리팹의 회전 방향으로 입력 방향을 자동 계산해.")]
    [SerializeField] private bool useTransformDirection = true;

    [Tooltip("자동 방향 계산을 끈 경우 사용할 입력 방향이야.")]
    [SerializeField] private Direction fixedInputMoveDirection =
        Direction.Right;

    private Vector3Int registeredCell;
    private bool isRegistered;

    // 고스트가 생성 직후 물류 시스템에 등록되는 것을 막기 위한 값이야.
    private bool hasStarted;

    public Direction InputMoveDirection
    {
        get
        {
            if (useTransformDirection)
            {
                return GetDirectionFromTransform();
            }

            return fixedInputMoveDirection;
        }
    }

    private void Awake()
    {
        ResolveBuildingInventory();
    }

    private void Start()
    {
        hasStarted = true;
        Register();
    }

    private void OnEnable()
    {
        // 최초 생성 시에는 Start에서 등록해.
        // 이후 다시 활성화되는 경우에만 여기서 등록해.
        if (hasStarted)
        {
            Register();
        }
    }

    private void OnDisable()
    {
        Unregister();
    }

    public bool TryReceive(ItemOnBelt item)
    {
        return TryStoreItem(item);
    }

    public bool TryReceiveFromDirection(
        ItemOnBelt item,
        Direction incomingMoveDirection,
        float initialTimer = 0f
    )
    {
        if (incomingMoveDirection != InputMoveDirection)
        {
            return false;
        }

        return TryStoreItem(item);
    }

    private bool TryStoreItem(ItemOnBelt item)
    {
        if (item == null)
        {
            return false;
        }

        if (buildingInventory == null)
        {
            ResolveBuildingInventory();
        }

        if (buildingInventory == null)
        {
            return false;
        }

        int remainingAmount =
            buildingInventory.AddItem(item.Item, 1);

        // 저장할 공간이 없으면 아이템을 건드리지 않아.
        // ConveyorTransport가 false를 받고 벨트 위에 유지해.
        if (remainingAmount > 0)
        {
            return false;
        }

        // 저장에 성공한 경우에만 월드 아이템을 제거해.
        Destroy(item.gameObject);

        return true;
    }

    private Direction GetDirectionFromTransform()
    {
        Vector3 worldRight = transform.right;

        if (Mathf.Abs(worldRight.x) >=
            Mathf.Abs(worldRight.y))
        {
            return worldRight.x >= 0f
                ? Direction.Right
                : Direction.Left;
        }

        return worldRight.y >= 0f
            ? Direction.Up
            : Direction.Down;
    }

    private void Register()
    {
        ResolveReferences();

        if (grid == null)
        {
            Debug.LogError(
                $"{name}의 StorageInputReceiver가 Grid를 찾지 못했어."
            );

            return;
        }

        if (buildingInventory == null)
        {
            Debug.LogError(
                $"{name}의 StorageInputReceiver가 BuildingInventory를 찾지 못했어."
            );

            return;
        }

        Vector3Int newCell =
            grid.WorldToCell(transform.position);

        if (isRegistered)
        {
            if (registeredCell == newCell)
            {
                return;
            }

            LogisticsRegistry.Unregister(
                registeredCell,
                this
            );

            isRegistered = false;
        }

        LogisticsRegistry.Register(newCell, this);

        registeredCell = newCell;
        isRegistered = true;
    }

    private void Unregister()
    {
        if (!isRegistered)
        {
            return;
        }

        LogisticsRegistry.Unregister(
            registeredCell,
            this
        );

        isRegistered = false;
    }

    private void ResolveReferences()
    {
        ResolveBuildingInventory();

        if (grid == null)
        {
            grid = FindFirstObjectByType<Grid>();
        }
    }

    private void ResolveBuildingInventory()
    {
        if (buildingInventory == null)
        {
            buildingInventory =
                GetComponentInParent<BuildingInventory>();
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        ResolveBuildingInventory();
    }
#endif
}