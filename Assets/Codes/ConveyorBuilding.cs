using UnityEngine;

public class ConveyorBuilding : MonoBehaviour
{
    [Header("Conveyor Info")]
    [SerializeField] private Direction outputDirection = Direction.Right;
    [SerializeField] private ConveyorVisualKind visualKind = ConveyorVisualKind.Straight;

    [Header("References")]
    [SerializeField] private ConveyorVisual conveyorVisual;
    [SerializeField] private ConveyorTransport conveyorTransport;
    [SerializeField] private Transform itemAnchor;

    private Vector3Int cellPosition;
    private ConveyorItem currentItem;

    public Vector3Int CellPosition => cellPosition;
    public Direction OutputDirection => outputDirection;
    public ConveyorVisualKind VisualKind => visualKind;
    public bool HasItem => currentItem != null;

    private void Awake()
    {
        AutoAssignReferences();
        RefreshVisual();
        RefreshTransport();
    }

    public void Initialize(Vector3Int cell, Direction direction)
    {
        cellPosition = cell;
        outputDirection = direction;

        RefreshVisual();
        RefreshTransport();
    }

    public Vector3Int GetNextCell()
    {
        return cellPosition + DirectionUtility.ToVector3Int(outputDirection);
    }

    public void SetDirection(Direction newDirection)
    {
        outputDirection = newDirection;

        RefreshVisual();
        RefreshTransport();
    }

    public void SetVisualKind(ConveyorVisualKind newVisualKind)
    {
        visualKind = newVisualKind;

        RefreshVisual();
        RefreshTransport();
    }

    public bool CanAcceptItem()
    {
        return currentItem == null;
    }

    public bool TryAcceptItem(ConveyorItem item)
    {
        if (item == null)
            return false;

        if (currentItem != null)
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

    private void RefreshVisual()
    {
        AutoAssignReferences();

        if (conveyorVisual == null)
            return;

        conveyorVisual.SetVisual(visualKind);
        conveyorVisual.SetDirection(outputDirection);
    }

    private void RefreshTransport()
    {
        AutoAssignReferences();

        if (conveyorTransport == null)
            return;

        conveyorTransport.SetDirection(outputDirection);
    }

    private void AutoAssignReferences()
    {
        if (conveyorVisual == null)
            conveyorVisual = GetComponentInChildren<ConveyorVisual>();

        if (conveyorTransport == null)
            conveyorTransport = GetComponent<ConveyorTransport>();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        RefreshVisual();
        RefreshTransport();
    }
#endif
}