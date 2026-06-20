using UnityEngine;

public class MergerBuilding : MonoBehaviour
{
    [Header("Merger Info")]
    [SerializeField] private Direction outputDirection = Direction.Right;

    [Header("References")]
    [SerializeField] private Transform itemAnchor;
    [SerializeField] private DirectionalStaticVisual visual;

    private Vector3Int cellPosition;
    private ConveyorItem currentItem;

    public Vector3Int CellPosition => cellPosition;
    public Direction OutputDirection => outputDirection;
    public bool HasItem => currentItem != null;

    private void Awake()
    {
        AutoAssignReferences();
        RefreshVisual();
    }

    public void Initialize(Vector3Int cell, Direction direction)
    {
        cellPosition = cell;
        outputDirection = direction;

        RefreshVisual();
    }

    public Vector3Int GetNextCell()
    {
        return cellPosition + DirectionUtility.ToVector3Int(outputDirection);
    }

    public bool CanAcceptItem(Direction incomingMoveDirection)
    {
        if (currentItem != null)
            return false;

        // 출력 방향의 반대쪽, 즉 출력구에서 거꾸로 들어오는 경우만 막음
        Direction blockedDirection = DirectionUtility.Opposite(outputDirection);

        if (incomingMoveDirection == blockedDirection)
            return false;

        return true;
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

    public ConveyorItem TakeItem()
    {
        if (currentItem == null)
            return null;

        ConveyorItem item = currentItem;
        currentItem = null;

        item.transform.SetParent(null);

        return item;
    }

    public ConveyorItem PeekItem()
    {
        return currentItem;
    }

    public void SetDirection(Direction newDirection)
    {
        outputDirection = newDirection;
        RefreshVisual();
    }

    private void RefreshVisual()
    {
        AutoAssignReferences();

        if (visual != null)
            visual.SetDirection(outputDirection);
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