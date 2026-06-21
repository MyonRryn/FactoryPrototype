using System.Collections.Generic;
using UnityEngine;

public class SplitterBuilding : MonoBehaviour, IDirectionalReceiver, IOutputPortProvider
{
    [Header("References")]
    [SerializeField] private Grid grid;

    [Header("Splitter Setting")]
    [SerializeField] private Direction mainOutputDirection = Direction.Right;

    [Tooltip("분배기 처리 속도. v1 컨베이어와 동일하게 1초 권장")]
    [SerializeField] private float secondsPerTile = 1f;

    [SerializeField] private float itemTravelDistance = 1f;

    private Vector3Int cell;
    private bool hasInitializedCell;
    private Vector3Int registeredCell;
    private bool isRegistered;

    private ItemOnBelt currentItem;
    private float moveTimer;

    private int nextOutputIndex = 0;
    private Direction plannedOutputDirection = Direction.Right;

    public Direction MainOutputDirection => mainOutputDirection;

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
            TrySendToAnyOutput();
        }

        UpdateItemPosition();
    }

    public void Initialize(Vector3Int newCell, Direction newMainOutputDirection)
    {
        cell = newCell;
        hasInitializedCell = true;

        mainOutputDirection = newMainOutputDirection;
        plannedOutputDirection = mainOutputDirection;

        Register();
        TryApplyOutputLocks();
    }

    public void SetDirection(Direction newMainOutputDirection)
    {
        mainOutputDirection = newMainOutputDirection;
        plannedOutputDirection = mainOutputDirection;

        TryApplyOutputLocks();
    }

    public IEnumerable<OutputPort> GetOutputPorts()
    {
        yield return new OutputPort(cell, mainOutputDirection);
        yield return new OutputPort(cell, DirectionUtility.TurnLeft(mainOutputDirection));
        yield return new OutputPort(cell, DirectionUtility.TurnRight(mainOutputDirection));
    }

    public bool TryReceive(ItemOnBelt item)
    {
        return TryReceiveInternal(item, 0f);
    }

    public bool TryReceiveFromDirection(ItemOnBelt item, Direction incomingMoveDirection, float initialTimer = 0f)
    {
        // 분배기는 mainOutputDirection 방향으로 들어오는 아이템만 받음.
        // 예: mainOutputDirection이 Right면, 왼쪽에서 오른쪽으로 들어오는 아이템만 받음.
        if (incomingMoveDirection != mainOutputDirection)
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

        plannedOutputDirection = GetOutputDirectionByIndex(nextOutputIndex);

        moveTimer = Mathf.Clamp(initialTimer, 0f, secondsPerTile);
        UpdateItemPosition();

        return true;
    }

    private void TrySendToAnyOutput()
    {
        float overflowTime = Mathf.Max(0f, moveTimer - secondsPerTile);

        for (int i = 0; i < 3; i++)
        {
            int outputIndex = (nextOutputIndex + i) % 3;
            Direction outputDirection = GetOutputDirectionByIndex(outputIndex);

            if (TrySendToDirection(outputDirection, overflowTime))
            {
                nextOutputIndex = (outputIndex + 1) % 3;
                currentItem = null;
                moveTimer = 0f;
                return;
            }
        }

        moveTimer = secondsPerTile;
    }

    private bool TrySendToDirection(Direction outputDirection, float overflowTime)
    {
        Vector3Int nextCell = cell + DirectionUtility.ToVector3Int(outputDirection);

        if (!LogisticsRegistry.TryGetReceiver(nextCell, out IBeltReceiver receiver))
        {
            return false;
        }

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
            plannedOutputDirection = outputDirection;
        }

        return sent;
    }

    private Direction GetOutputDirectionByIndex(int index)
    {
        switch (index)
        {
            case 0:
                return mainOutputDirection;

            case 1:
                return DirectionUtility.TurnLeft(mainOutputDirection);

            case 2:
                return DirectionUtility.TurnRight(mainOutputDirection);

            default:
                return mainOutputDirection;
        }
    }

    private void UpdateItemPosition()
    {
        if (currentItem == null)
        {
            return;
        }

        Vector3 center = GetCellCenterWorld();
        Vector3 outputVector = DirectionUtility.ToVector3(plannedOutputDirection);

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
