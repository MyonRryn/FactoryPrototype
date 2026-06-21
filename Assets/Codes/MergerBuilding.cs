using System.Collections.Generic;
using UnityEngine;

public class MergerBuilding : MonoBehaviour, IDirectionalReceiver, IOutputPortProvider
{
    [Header("References")]
    [SerializeField] private Grid grid;

    [Header("Merger Setting")]
    [SerializeField] private Direction outputDirection = Direction.Right;

    [Tooltip("병합기 처리 속도. v1 컨베이어와 동일하게 1초 권장")]
    [SerializeField] private float secondsPerTile = 1f;

    [SerializeField] private float itemTravelDistance = 1f;

    private Vector3Int cell;
    private bool hasInitializedCell;
    private Vector3Int registeredCell;
    private bool isRegistered;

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
        hasInitializedCell = true;

        outputDirection = newOutputDirection;

        Register();
        TryApplyOutputLocks();
    }

    public void SetDirection(Direction newOutputDirection)
    {
        outputDirection = newOutputDirection;
        TryApplyOutputLocks();
    }

    public IEnumerable<OutputPort> GetOutputPorts()
    {
        yield return new OutputPort(cell, outputDirection);
    }

    public bool TryReceive(ItemOnBelt item)
    {
        return TryReceiveInternal(item, 0f);
    }

    public bool TryReceiveFromDirection(ItemOnBelt item, Direction incomingMoveDirection, float initialTimer = 0f)
    {
        Direction blockedDirection = DirectionUtility.Opposite(outputDirection);

        // 병합기 출력 방향의 정면에서 역방향으로 들어오는 아이템은 받지 않음.
        // 예: outputDirection이 Right면, 오른쪽에서 왼쪽으로 들어오는 Left 이동은 막음.
        if (incomingMoveDirection == blockedDirection)
        {
            return false;
        }

        return TryReceiveInternal(item, initialTimer);
    }

    private bool TryReceiveInternal(ItemOnBelt item, float initialTimer)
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

        moveTimer = Mathf.Clamp(initialTimer, 0f, secondsPerTile);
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

        ConveyorOutputLockUtility.TryApplyOutputLockToReceiver(receiver, outputDirection);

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

    private void TryApplyOutputLocks()
    {
        foreach (OutputPort outputPort in GetOutputPorts())
        {
            ConveyorOutputLockUtility.TryApplyOutputLockToCell(
                outputPort.TargetCell,
                outputPort.Direction
            );
        }
    }

    private void Register()
    {
        ResolveGrid();

        if (grid == null)
        {
            return;
        }

        if (!hasInitializedCell)
        {
            cell = grid.WorldToCell(transform.position);
            hasInitializedCell = true;
        }

        if (isRegistered)
        {
            if (registeredCell == cell)
            {
                TryApplyOutputLocks();
                return;
            }

            LogisticsRegistry.Unregister(registeredCell, this);
            isRegistered = false;
        }

        LogisticsRegistry.Register(cell, this);
        registeredCell = cell;
        isRegistered = true;

        TryApplyOutputLocks();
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
    }
}
