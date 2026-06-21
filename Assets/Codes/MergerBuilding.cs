using UnityEngine;

public class MergerBuilding : MonoBehaviour, IDirectionalReceiver
{
    [Header("References")]
    [SerializeField] private Grid grid;

    [Header("Merger Setting")]
    [SerializeField] private Direction outputDirection = Direction.Right;

    [Tooltip("병합기 처리 속도. v1 컨베이어와 동일하게 1초 권장")]
    [SerializeField] private float secondsPerTile = 1f;

    [SerializeField] private float itemTravelDistance = 1f;

    private Vector3Int cell;
    private ItemOnBelt currentItem;
    private float moveTimer;

    public Direction OutputDirection => outputDirection;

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

    public void Initialize(Vector3Int newCell, Direction newOutputDirection)
    {
        cell = newCell;
        outputDirection = newOutputDirection;

        Register();
    }

    public void SetDirection(Direction newOutputDirection)
    {
        outputDirection = newOutputDirection;
    }

    public bool TryReceive(ItemOnBelt item)
    {
        return TryReceiveInternal(item);
    }

    public bool TryReceiveFromDirection(ItemOnBelt item, Direction incomingMoveDirection, float initialTimer = 0f)
    {
        Direction blockedDirection = DirectionUtility.Opposite(outputDirection);

        if (incomingMoveDirection == blockedDirection)
        {
            return false;
        }

        return TryReceiveInternal(item);
    }

    private bool TryReceiveInternal(ItemOnBelt item)
    {
        if (item == null)
        {
            return false;
        }

        if (currentItem != null)
        {
            return false;
        }

        currentItem = item;
        currentItem.transform.SetParent(transform, true);

        moveTimer = 0f;
        UpdateItemPosition();

        return true;
    }

    private void TrySendForward()
    {
        Vector3Int nextCell = cell + DirectionUtility.ToVector3Int(outputDirection);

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
                outputDirection,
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

        Vector3 center = GetCellCenterWorld();
        Vector3 outputVector = DirectionUtility.ToVector3(outputDirection);

        float halfDistance = itemTravelDistance * 0.5f;

        Vector3 startPosition = center;
        Vector3 endPosition = center + outputVector * halfDistance;

        float t = Mathf.Clamp01(moveTimer / secondsPerTile);

        currentItem.transform.position = Vector3.Lerp(startPosition, endPosition, t);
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

    private Vector3 GetCellCenterWorld()
    {
        if (grid == null)
        {
            return transform.position;
        }

        return grid.GetCellCenterWorld(cell);
    }

    private void Register()
    {
        ResolveGrid();

        if (grid == null)
        {
            return;
        }

        if (cell == Vector3Int.zero)
        {
            cell = grid.WorldToCell(transform.position);
        }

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