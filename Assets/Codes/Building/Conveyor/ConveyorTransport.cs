using UnityEngine;

public class ConveyorTransport : MonoBehaviour, IDirectionalReceiver, IBeltReceiverPreview
{
    public bool CanReceiveItem(ItemData item, Direction incomingMoveDirection)
        => item != null && currentItem == null && CanReceiveFrom(incomingMoveDirection);

    [Header("References")]
    [SerializeField] private Grid grid;

    [Header("Belt Setting")]
    [SerializeField] private Direction inputMoveDirection = Direction.Right;
    [SerializeField] private Direction direction = Direction.Right;
    [SerializeField] private ConveyorVisualKind visualKind = ConveyorVisualKind.Straight;

    [Header("Input Lock")]
    [Tooltip("채굴기/병합기/분배기 출력면과 맞닿아 입력 방향이 고정됐는지 여부")]
    [SerializeField] private bool hasFixedInputDirection;

    [Tooltip("아이템이 이 벨트로 들어올 때의 이동 방향. 예: 왼쪽에서 오른쪽으로 들어오면 Right")]
    [SerializeField] private Direction fixedInputDirection = Direction.Right;

    [Tooltip("컨베이어 v1: 1초당 1칸")]
    [SerializeField] private float secondsPerTile = 1f;

    [Tooltip("아이템이 벨트 한 칸 전체를 이동하는 거리. 1 권장")]
    [SerializeField] private float itemTravelDistance = 1f;

    private Vector3Int cell;
    private Vector3Int registeredCell;
    private bool isRegistered;

    private ConveyorBuilding ownerBuilding;
    public ConveyorBuilding OwnerBuilding
    {
        get
        {
            if (ownerBuilding == null) ownerBuilding = GetComponent<ConveyorBuilding>();
            return ownerBuilding;
        }
    }
    public ConveyorVisualKind VisualKind => visualKind;
    private ItemOnBelt currentItem;
    private float moveTimer;

    public Direction InputMoveDirection => inputMoveDirection;
    public Direction OutputDirection => direction;
    public Direction Direction => direction;
    public bool HasFixedInputDirection => hasFixedInputDirection;
    public Direction FixedInputDirection => fixedInputDirection;

    private void Awake()
    {
        ownerBuilding = GetComponent<ConveyorBuilding>();
        ResolveGrid();
        ApplyInputLockToCurrentPath();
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
        Direction newInputDirection = hasFixedInputDirection ? fixedInputDirection : newDirection;

        SetPath(
            newInputDirection,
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

        ApplyInputLockToCurrentPath();
    }

    public void SetFixedInputDirection(Direction incomingMoveDirection)
    {
        if (hasFixedInputDirection && fixedInputDirection == incomingMoveDirection &&
            inputMoveDirection == incomingMoveDirection) return;
        hasFixedInputDirection = true;
        fixedInputDirection = incomingMoveDirection;

        ApplyInputLockToCurrentPath();
    }

    public void ClearFixedInputDirection()
    {
        hasFixedInputDirection = false;
    }

    public bool CanReceiveFrom(Direction incomingMoveDirection)
    {
        if (hasFixedInputDirection && incomingMoveDirection != fixedInputDirection)
        {
            return false;
        }

        return incomingMoveDirection == inputMoveDirection;
    }

    public bool TryReceive(ItemOnBelt item)
    {
        // 방향 정보 없이 받는 예외 상황용.
        // 채굴기/컨베이어/분배기/병합기에서는 TryReceiveFromDirection을 우선 사용함.
        return TryReceiveInternal(item, 0f);
    }

    public bool TryReceiveFromDirection(ItemOnBelt item, Direction incomingMoveDirection, float initialTimer = 0f)
    {
        if (!CanReceiveFrom(incomingMoveDirection))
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

        ConveyorOutputLockUtility.TryApplyOutputLockToReceiver(receiver, direction);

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

    public ItemData GetCurrentItemData()
    {
        if (currentItem == null)
        {
            return default;
        }

        return currentItem.Item;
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

        ItemData itemType = currentItem.Item;

        inventory.AddItem(itemType, 1);

        Destroy(currentItem.gameObject);
        currentItem = null;
        moveTimer = 0f;

        return 1;
    }

    private void ApplyInputLockToCurrentPath()
    {
        if (!hasFixedInputDirection)
        {
            return;
        }

        inputMoveDirection = fixedInputDirection;

        if (direction == inputMoveDirection)
        {
            visualKind = ConveyorVisualKind.Straight;
            return;
        }

        if (DirectionUtility.IsPerpendicular(inputMoveDirection, direction))
        {
            visualKind = ConveyorVisualKind.Corner;
            return;
        }

        // 반대 방향 출력은 U턴이라서 막음. 안전하게 직선 벨트로 보정함.
        direction = inputMoveDirection;
        visualKind = ConveyorVisualKind.Straight;
    }

    private void TryApplyLockFromAdjacentOutputPorts()
    {
        foreach (Direction searchDirection in DirectionUtility.AllDirections)
        {
            Vector3Int neighborCell = cell + DirectionUtility.ToVector3Int(searchDirection);

            if (!LogisticsRegistry.TryGetReceiver(neighborCell, out IBeltReceiver receiver))
            {
                continue;
            }

            if (!(receiver is Component component))
            {
                continue;
            }

            MonoBehaviour[] behaviours = component.GetComponents<MonoBehaviour>();

            for (int i = 0; i < behaviours.Length; i++)
            {
                if (!(behaviours[i] is IOutputPortProvider outputPortProvider))
                {
                    continue;
                }

                foreach (OutputPort outputPort in outputPortProvider.GetOutputPorts())
                {
                    if (outputPort.TargetCell != cell)
                    {
                        continue;
                    }

                    ApplyFixedInputToThisBelt(outputPort.Direction);
                    return;
                }
            }
        }
    }

    private void ApplyFixedInputToThisBelt(Direction incomingMoveDirection)
    {
        ConveyorBuilding conveyorBuilding = GetComponent<ConveyorBuilding>();

        if (conveyorBuilding != null)
        {
            conveyorBuilding.SetFixedInputDirection(incomingMoveDirection);
            return;
        }

        SetFixedInputDirection(incomingMoveDirection);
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

        if (isRegistered)
        {
            if (registeredCell == cell)
            {
                TryApplyLockFromAdjacentOutputPorts();
                return;
            }

            LogisticsRegistry.Unregister(registeredCell, this);
            isRegistered = false;
        }

        LogisticsRegistry.Register(cell, this);
        registeredCell = cell;
        isRegistered = true;

        TryApplyLockFromAdjacentOutputPorts();
    }

    private void Unregister()
    {
        if (!isRegistered)
        {
            return;
        }

        LogisticsRegistry.Unregister(registeredCell, this);
        isRegistered = false;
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
        ApplyInputLockToCurrentPath();
    }
}
