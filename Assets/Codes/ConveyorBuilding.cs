using UnityEngine;

public class ConveyorBuilding : MonoBehaviour
{
    [Header("Conveyor Info")]
    [SerializeField] private Direction inputMoveDirection = Direction.Right;
    [SerializeField] private Direction outputDirection = Direction.Right;
    [SerializeField] private ConveyorVisualKind visualKind = ConveyorVisualKind.Straight;
    [SerializeField] private ConveyorTurnDirection turnDirection = ConveyorTurnDirection.None;

    [Header("References")]
    [SerializeField] private ConveyorVisual conveyorVisual;
    [SerializeField] private ConveyorTransport conveyorTransport;
    [SerializeField] private Transform itemAnchor;

    [Header("Input Lock")]
    [Tooltip("채굴기/병합기/분배기 출력면과 맞닿아 입력 방향이 고정됐는지 여부")]
    [SerializeField] private bool hasFixedInputDirection;

    [Tooltip("아이템이 이 벨트로 들어올 때의 이동 방향. 예: 왼쪽에서 오른쪽으로 들어오면 Right")]
    [SerializeField] private Direction fixedInputDirection = Direction.Right;

    private Vector3Int cellPosition;
    private ConveyorItem currentItem;

    public Vector3Int CellPosition => cellPosition;
    public Direction InputMoveDirection => inputMoveDirection;
    public Direction OutputDirection => outputDirection;
    public ConveyorVisualKind VisualKind => visualKind;
    public ConveyorTurnDirection TurnDirection => turnDirection;
    public bool HasFixedInputDirection => hasFixedInputDirection;
    public Direction FixedInputDirection => fixedInputDirection;
    public bool HasItem => currentItem != null;

    private void Awake()
    {
        AutoAssignReferences();
        ApplyInputLockToCurrentPath();
        RefreshVisual();
        RefreshTransport();
    }

    public void Initialize(Vector3Int cell, Direction direction)
    {
        InitializePath(
            cell,
            direction,
            direction,
            ConveyorVisualKind.Straight,
            ConveyorTurnDirection.None
        );
    }

    public void InitializePath(
        Vector3Int cell,
        Direction newInputMoveDirection,
        Direction newOutputDirection,
        ConveyorVisualKind newVisualKind,
        ConveyorTurnDirection newTurnDirection
    )
    {
        cellPosition = cell;
        inputMoveDirection = newInputMoveDirection;
        outputDirection = newOutputDirection;
        visualKind = newVisualKind;
        turnDirection = newTurnDirection;

        ApplyInputLockToCurrentPath();
        RefreshVisual();
        RefreshTransport();
    }

    public void SetDirection(Direction newDirection)
    {
        Direction newInputDirection = hasFixedInputDirection ? fixedInputDirection : newDirection;

        InitializePath(
            cellPosition,
            newInputDirection,
            newDirection,
            ConveyorVisualKind.Straight,
            ConveyorTurnDirection.None
        );
    }

    public void SetPath(
        Direction newInputMoveDirection,
        Direction newOutputDirection,
        ConveyorVisualKind newVisualKind,
        ConveyorTurnDirection newTurnDirection
    )
    {
        InitializePath(
            cellPosition,
            newInputMoveDirection,
            newOutputDirection,
            newVisualKind,
            newTurnDirection
        );
    }

    public void SetVisualKind(ConveyorVisualKind newVisualKind)
    {
        visualKind = newVisualKind;
        ApplyInputLockToCurrentPath();
        RefreshVisual();
        RefreshTransport();
    }

    public void SetFixedInputDirection(Direction incomingMoveDirection)
    {
        hasFixedInputDirection = true;
        fixedInputDirection = incomingMoveDirection;

        ApplyInputLockToCurrentPath();
        RefreshVisual();
        RefreshTransport();
    }

    public void ClearFixedInputDirection()
    {
        hasFixedInputDirection = false;

        RefreshVisual();
        RefreshTransport();
    }

    public bool CanReceiveFrom(Direction incomingMoveDirection)
    {
        if (hasFixedInputDirection && incomingMoveDirection != fixedInputDirection)
        {
            return false;
        }

        return incomingMoveDirection == inputMoveDirection;
    }

    public Vector3Int GetNextCell()
    {
        return cellPosition + DirectionUtility.ToVector3Int(outputDirection);
    }

    public bool CanAcceptItem()
    {
        return currentItem == null;
    }

    public bool TryAcceptItem(ConveyorItem item)
    {
        return TryAcceptItemFromDirection(item, inputMoveDirection);
    }

    public bool TryAcceptItemFromDirection(ConveyorItem item, Direction incomingMoveDirection)
    {
        if (!CanReceiveFrom(incomingMoveDirection))
        {
            return false;
        }

        if (item == null)
        {
            return false;
        }

        if (currentItem != null)
        {
            return false;
        }

        currentItem = item;

        Transform targetAnchor = itemAnchor != null ? itemAnchor : transform;

        item.transform.SetParent(targetAnchor);
        item.transform.position = targetAnchor.position;

        return true;
    }

    public ConveyorItem TakeItem()
    {
        if (currentItem == null)
        {
            return null;
        }

        ConveyorItem item = currentItem;
        currentItem = null;

        item.transform.SetParent(null);

        return item;
    }

    public ConveyorItem PeekItem()
    {
        return currentItem;
    }

    private void ApplyInputLockToCurrentPath()
    {
        if (!hasFixedInputDirection)
        {
            if (visualKind == ConveyorVisualKind.Corner)
            {
                turnDirection = DirectionUtility.GetTurnDirection(inputMoveDirection, outputDirection);
            }
            else
            {
                turnDirection = ConveyorTurnDirection.None;
            }

            return;
        }

        inputMoveDirection = fixedInputDirection;

        if (outputDirection == inputMoveDirection)
        {
            visualKind = ConveyorVisualKind.Straight;
            turnDirection = ConveyorTurnDirection.None;
            return;
        }

        if (DirectionUtility.IsPerpendicular(inputMoveDirection, outputDirection))
        {
            visualKind = ConveyorVisualKind.Corner;
            turnDirection = DirectionUtility.GetTurnDirection(inputMoveDirection, outputDirection);
            return;
        }

        // 반대 방향 출력은 U턴이라서 막음. 안전하게 직선 벨트로 보정함.
        outputDirection = inputMoveDirection;
        visualKind = ConveyorVisualKind.Straight;
        turnDirection = ConveyorTurnDirection.None;
    }

    private void RefreshVisual()
    {
        AutoAssignReferences();

        if (conveyorVisual == null)
        {
            return;
        }

        conveyorVisual.SetPath(
            visualKind,
            inputMoveDirection,
            outputDirection,
            turnDirection
        );
    }

    private void RefreshTransport()
    {
        AutoAssignReferences();

        if (conveyorTransport == null)
        {
            return;
        }

        conveyorTransport.SetPath(
            inputMoveDirection,
            outputDirection,
            visualKind
        );

        if (hasFixedInputDirection)
        {
            conveyorTransport.SetFixedInputDirection(fixedInputDirection);
        }
        else
        {
            conveyorTransport.ClearFixedInputDirection();
        }
    }

    private void AutoAssignReferences()
    {
        if (conveyorVisual == null)
        {
            conveyorVisual = GetComponentInChildren<ConveyorVisual>();
        }

        if (conveyorTransport == null)
        {
            conveyorTransport = GetComponent<ConveyorTransport>();
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        AutoAssignReferences();
        ApplyInputLockToCurrentPath();
        RefreshVisual();
        RefreshTransport();
    }
#endif
}
