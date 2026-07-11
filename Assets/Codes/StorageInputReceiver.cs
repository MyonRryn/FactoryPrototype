using UnityEngine;

/// <summary>
/// 컨베이어에서 전달된 아이템을 저장소 인벤토리에 넣는 입력 포트야.
/// 저장 공간이 없으면 false를 반환해 아이템을 벨트 위에 유지해.
/// </summary>
public class StorageInputReceiver : MonoBehaviour, IDirectionalReceiver
{
    [Header("References")]
    [SerializeField] private Grid grid;
    [SerializeField] private BuildingInventory buildingInventory;

    [Header("Input Setting")]
    [Tooltip("아이템이 저장소 안으로 이동하는 방향이야. 왼쪽에서 오른쪽으로 들어오면 Right야.")]
    [SerializeField] private Direction inputMoveDirection = Direction.Right;

    private Vector3Int cell;
    private Vector3Int registeredCell;
    private bool isRegistered;

    public Direction InputMoveDirection => inputMoveDirection;

    private void Awake()
    {
        ResolveReferences();
    }

    private void OnEnable()
    {
        Register();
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
        if (incomingMoveDirection != inputMoveDirection)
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
            return false;
        }

        // 저장소에 아이템 1개를 넣고,
        // 들어가지 못한 수량을 반환받아.
        int remainingAmount =
            buildingInventory.AddItem(item.ItemType, 1);

        // 1개가 남았다는 것은 저장소가 가득 찼다는 뜻이야.
        // false를 반환하면 ConveyorTransport가 아이템을 유지해.
        if (remainingAmount > 0)
        {
            return false;
        }

        // 저장소에 실제로 들어간 경우에만
        // 벨트 위 아이템 오브젝트를 제거해.
        Destroy(item.gameObject);

        return true;
    }

    public void SetInputMoveDirection(Direction newDirection)
    {
        inputMoveDirection = newDirection;
    }

    private void Register()
    {
        ResolveReferences();

        if (grid == null)
        {
            Debug.LogError($"{name}의 StorageInputReceiver에 Grid가 없어.");
            return;
        }

        if (buildingInventory == null)
        {
            Debug.LogError(
                $"{name}의 StorageInputReceiver에 BuildingInventory가 없어."
            );

            return;
        }

        cell = grid.WorldToCell(transform.position);

        if (isRegistered)
        {
            if (registeredCell == cell)
            {
                return;
            }

            LogisticsRegistry.Unregister(
                registeredCell,
                this
            );

            isRegistered = false;
        }

        LogisticsRegistry.Register(cell, this);

        registeredCell = cell;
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
        if (grid == null)
        {
            grid = FindFirstObjectByType<Grid>();
        }

        if (buildingInventory == null)
        {
            buildingInventory =
                GetComponentInParent<BuildingInventory>();
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        ResolveReferences();
    }
#endif
}