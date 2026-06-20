using UnityEngine;

public class SplitterBuilding : MonoBehaviour
{
    [Header("Splitter Info")]
    [SerializeField] private Direction inputDirection = Direction.Right;

    [Header("References")]
    [SerializeField] private Transform itemAnchor;
    [SerializeField] private DirectionalStaticVisual visual;

    private Vector3Int cellPosition;
    private ConveyorItem currentItem;

    private int nextOutputIndex;

    public Vector3Int CellPosition => cellPosition;
    public Direction InputDirection => inputDirection;
    public bool HasItem => currentItem != null;

    private void Awake()
    {
        AutoAssignReferences();
        RefreshVisual();
    }

    public void Initialize(Vector3Int cell, Direction direction)
    {
        cellPosition = cell;
        inputDirection = direction;

        RefreshVisual();
    }

    public void SetDirection(Direction newDirection)
    {
        inputDirection = newDirection;
        nextOutputIndex = 0;

        RefreshVisual();
    }

    public bool CanAcceptItem(Direction incomingMoveDirection)
    {
        if (currentItem != null)
            return false;

        // 분배기는 정해진 입력 방향으로 들어오는 아이템만 받음
        return incomingMoveDirection == inputDirection;
    }

    public bool TryAcceptItem(ConveyorItem item, Direction incomingMoveDirection)
    {
        if (item == null)
            return false;

        if (!CanAcceptItem(incomingMoveDirection))
            return false;

        currentItem = item;

        Transform targetAnchor = itemAnchor != null ? itemAnchor : transform;

        item.transform.SetParent(targetAnchor);
        item.transform.position = targetAnchor.position;

        return true;
    }

    public ConveyorItem PeekItem()
    {
        return currentItem;
    }

    public ConveyorItem TakeItem()
    {
        if (currentItem == null)
            return null;

        ConveyorItem item = currentItem;
        currentItem = null;

        item.transform.SetParent(null);

        return item;
    }

    public Direction[] GetOutputDirections()
    {
        Direction blockedDirection = DirectionUtility.Opposite(inputDirection);

        Direction[] result = new Direction[3];
        int index = 0;

        Direction[] allDirections =
        {
            Direction.Up,
            Direction.Right,
            Direction.Down,
            Direction.Left
        };

        for (int i = 0; i < allDirections.Length; i++)
        {
            if (allDirections[i] == blockedDirection)
                continue;

            result[index] = allDirections[i];
            index++;
        }

        return result;
    }

    public Direction GetNextOutputDirection()
    {
        Direction[] outputDirections = GetOutputDirections();

        if (outputDirections.Length == 0)
            return inputDirection;

        int index = nextOutputIndex % outputDirections.Length;
        return outputDirections[index];
    }

    public Vector3Int GetNextOutputCell()
    {
        Direction outputDirection = GetNextOutputDirection();
        return cellPosition + DirectionUtility.ToVector3Int(outputDirection);
    }

    public Vector3Int GetOutputCell(Direction outputDirection)
    {
        return cellPosition + DirectionUtility.ToVector3Int(outputDirection);
    }

    public void AdvanceOutputDirection()
    {
        nextOutputIndex++;

        if (nextOutputIndex >= 3)
            nextOutputIndex = 0;
    }

    private void RefreshVisual()
    {
        AutoAssignReferences();

        if (visual != null)
            visual.SetDirection(inputDirection);
    }

    private void AutoAssignReferences()
    {
        if (visual == null)
            visual = GetComponentInChildren<DirectionalStaticVisual>();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        RefreshVisual();
    }
#endif
}