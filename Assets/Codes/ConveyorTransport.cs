using UnityEngine;

public class ConveyorTransport : MonoBehaviour, IDirectionalReceiver
{
    [Header("References")]
    [SerializeField] private Grid grid;

    [Header("Belt Setting")]
    [SerializeField] private Direction inputMoveDirection = Direction.Right;
    [SerializeField] private Direction direction = Direction.Right;
    [SerializeField] private ConveyorVisualKind visualKind = ConveyorVisualKind.Straight;

    [Tooltip("컨베이어 v1: 1초당 1칸")]
    [SerializeField] private float secondsPerTile = 1f;

    [Tooltip("아이템이 벨트 한 칸 전체를 이동하는 거리. 1 권장")]
    [SerializeField] private float itemTravelDistance = 1f;

    private Vector3Int cell;
    private ItemOnBelt currentItem;
    private float moveTimer;

    public Direction InputMoveDirection => inputMoveDirection;
    public Direction OutputDirection => direction;
    public Direction Direction => direction;

    private void Awake()
    {
        ResolveGrid();
    }

    private void OnEnable()
    {
        Register();
    }

    private void OnDisable()
    {
        Unregister();
    }

    private void Update()
    {
        if (currentItem == null)
        {
            return;
        }

        moveTimer += Time.deltaTime;

        if (moveTimer >= secondsPerTile)
        {
            TrySendForward();
        }

        UpdateItemPosition();
    }

    public void SetDirection(Direction newDirection)
    {
        SetPath(
            newDirection,
            newDirection,
            ConveyorVisualKind.Straight
        );
    }

    public void SetPath(
        Direction newInputMoveDirection,
        Direction newOutputDirection,
        ConveyorVisualKind newVisualKind
    )
    {
        inputMoveDirection = newInputMoveDirection;
        direction = newOutputDirection;
        visualKind = newVisualKind;
    }

    public bool TryReceive(ItemOnBelt item)
    {
        // 방향 정보 없이 받는 예외 상황용.
        // 채굴기/컨베이어/분배기/병합기에서는 TryReceiveFromDirection을 우선 사용함.
        return TryReceiveInternal(item, 0f);
    }

    public bool TryReceiveFromDirection(ItemOnBelt item, Direction incomingMoveDirection, float initialTimer = 0f)
    {
        if (incomingMoveDirection != inputMoveDirection)
        {
            return false;
        }

        return TryReceiveInternal(item, initialTimer);
    }

    public bool TryReceiveWithTimer(ItemOnBelt item, float initialTimer)
    {
        return TryReceiveInternal(item, initialTimer);
    }

    private bool TryReceiveInternal(ItemOnBelt item, float initialTimer)
    {
        if (currentItem != null)
        {
            return false;
        }

        if (item == null)
        {
            return false;
        }

        currentItem = item;
        currentItem.transform.SetParent(transform, true);

        moveTimer = Mathf.Clamp(initialTimer, 0f, secondsPerTile);

        UpdateItemPosition();

        return true;
    }

    private void TrySendForward()
    {
        Vector3Int nextCell = cell + DirectionUtility.ToVector3Int(direction);

        if (!LogisticsRegistry.TryGetReceiver(nextCell, out IBeltReceiver receiver))
        {
            moveTimer = secondsPerTile;
            return;
        }

        float overflowTime = Mathf.Max(0f, moveTimer - secondsPerTile);

        bool sent = false;

        if (receiver is IDirectionalReceiver directionalReceiver)
        {
            sent = directionalReceiver.TryReceiveFromDirection(
                currentItem,
                direction,
                overflowTime
            );
        }
        else
        {
            sent = receiver.TryReceive(currentItem);
        }

        if (sent)
        {
            currentItem = null;
            moveTimer = 0f;
            return;
        }

        moveTimer = secondsPerTile;
    }

    private void UpdateItemPosition()
    {
        if (currentItem == null)
        {
            return;
        }

        if (visualKind == ConveyorVisualKind.Corner)
        {
            UpdateCornerItemPosition();
        }
        else
        {
            UpdateStraightItemPosition();
        }
    }

    private void UpdateStraightItemPosition()
    {
        Vector3 center = GetCellCenterWorld();
        Vector3 directionVector = DirectionUtility.ToVector3(direction);

        float halfDistance = itemTravelDistance * 0.5f;

        Vector3 startPosition = center - directionVector * halfDistance;
        Vector3 endPosition = center + directionVector * halfDistance;

        float t = Mathf.Clamp01(moveTimer / secondsPerTile);

        currentItem.transform.position = Vector3.Lerp(startPosition, endPosition, t);
    }

    private void UpdateCornerItemPosition()
    {
        Vector3 center = GetCellCenterWorld();

        Vector3 inputVector = DirectionUtility.ToVector3(inputMoveDirection);
        Vector3 outputVector = DirectionUtility.ToVector3(direction);

        float halfDistance = itemTravelDistance * 0.5f;

        Vector3 startPosition = center - inputVector * halfDistance;
        Vector3 middlePosition = center;
        Vector3 endPosition = center + outputVector * halfDistance;

        float t = Mathf.Clamp01(moveTimer / secondsPerTile);

        if (t < 0.5f)
        {
            float firstHalfT = t / 0.5f;
            currentItem.transform.position = Vector3.Lerp(startPosition, middlePosition, firstHalfT);
        }
        else
        {
            float secondHalfT = (t - 0.5f) / 0.5f;
            currentItem.transform.position = Vector3.Lerp(middlePosition, endPosition, secondHalfT);
        }
    }

    private Vector3 GetCellCenterWorld()
    {
        if (grid == null)
        {
            return transform.position;
        }

        return grid.GetCellCenterWorld(cell);
    }

    public bool HasItem()
    {
        return currentItem != null;
    }

    public ItemType GetCurrentItemType()
    {
        if (currentItem == null)
        {
            return default;
        }

        return currentItem.ItemType;
    }

    public int CollectCurrentItemToInventory(PlayerInventory inventory)
    {
        if (currentItem == null)
        {
            return 0;
        }

        if (inventory == null)
        {
            return 0;
        }

        ItemType itemType = currentItem.ItemType;

        inventory.AddItem(itemType, 1);

        Destroy(currentItem.gameObject);
        currentItem = null;
        moveTimer = 0f;

        return 1;
    }

    private void Register()
    {
        ResolveGrid();

        if (grid == null)
        {
            Debug.LogError($"{name}에 Grid 참조가 없어.");
            return;
        }

        cell = grid.WorldToCell(transform.position);
        LogisticsRegistry.Register(cell, this);
    }

    private void Unregister()
    {
        LogisticsRegistry.Unregister(cell, this);
    }

    private void ResolveGrid()
    {
        if (grid != null)
        {
            return;
        }

        grid = FindFirstObjectByType<Grid>();
    }

    private void OnValidate()
    {
        secondsPerTile = Mathf.Max(0.05f, secondsPerTile);
        itemTravelDistance = Mathf.Clamp(itemTravelDistance, 0.1f, 1f);
    }
}