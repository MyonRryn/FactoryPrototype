using System.Collections.Generic;
using UnityEngine;

public class MergerBuilding : MonoBehaviour, IDirectionalReceiver, IOutputPortProvider, IBeltReceiverPreview
{
    public bool CanReceiveItem(ItemData item, Direction incomingMoveDirection)
    {
        int index = GetInputIndex(incomingMoveDirection);
        return item != null && index >= 0 && index < inputBuffers.Length && !inputBuffers[index].HasItem;
    }

    [Header("References")]
    [SerializeField] private Grid grid;

    [Header("Merger Setting")]
    [SerializeField] private Direction outputDirection = Direction.Right;

    [Tooltip("병합기 처리 속도. v1 컨베이어와 동일하게 1초 권장")]
    [SerializeField] private float secondsPerTile = 1f;

    [SerializeField] private float itemTravelDistance = 1f;

    private struct BufferedInputItem
    {
        public ItemOnBelt Item;
        public float InitialTimer;
        public Direction IncomingMoveDirection;

        public bool HasItem => Item != null;
    }

    private readonly BufferedInputItem[] inputBuffers = new BufferedInputItem[3];

    private Vector3Int cell;
    private bool hasInitializedCell;
    private Vector3Int registeredCell;
    private bool isRegistered;

    private ItemOnBelt currentItem;
    private float moveTimer;

    private int nextInputIndex = 0;
    private Direction currentInputDirection = Direction.Right;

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
            TryTakeNextBufferedItem();
        }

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
        currentInputDirection = outputDirection;

        Register();
        TryApplyOutputLocks();
    }

    public void SetDirection(Direction newOutputDirection)
    {
        outputDirection = newOutputDirection;
        currentInputDirection = outputDirection;

        TryApplyOutputLocks();
    }

    public IEnumerable<OutputPort> GetOutputPorts()
    {
        yield return new OutputPort(cell, outputDirection);
    }

    public bool TryReceive(ItemOnBelt item)
    {
        // 방향 정보를 받지 못하는 구형 호출용 fallback.
        // 가능한 입력 버퍼 중 nextInputIndex부터 가장 가까운 빈 슬롯에 넣는다.
        return TryReceiveWithoutDirection(item, 0f);
    }

    public bool TryReceiveFromDirection(ItemOnBelt item, Direction incomingMoveDirection, float initialTimer = 0f)
    {
        int inputIndex = GetInputIndex(incomingMoveDirection);

        if (inputIndex < 0)
        {
            return false;
        }

        return TryReceiveToBuffer(item, inputIndex, incomingMoveDirection, initialTimer);
    }

    private bool TryReceiveWithoutDirection(ItemOnBelt item, float initialTimer)
    {
        if (item == null)
        {
            return false;
        }

        for (int i = 0; i < inputBuffers.Length; i++)
        {
            int inputIndex = (nextInputIndex + i) % inputBuffers.Length;

            if (inputBuffers[inputIndex].HasItem)
            {
                continue;
            }

            Direction fallbackDirection = GetInputDirectionByIndex(inputIndex);
            return TryReceiveToBuffer(item, inputIndex, fallbackDirection, initialTimer);
        }

        return false;
    }

    private bool TryReceiveToBuffer(ItemOnBelt item, int inputIndex, Direction incomingMoveDirection, float initialTimer)
    {
        if (item == null)
        {
            return false;
        }

        if (inputIndex < 0 || inputIndex >= inputBuffers.Length)
        {
            return false;
        }

        if (inputBuffers[inputIndex].HasItem)
        {
            return false;
        }

        inputBuffers[inputIndex] = new BufferedInputItem
        {
            Item = item,
            InitialTimer = Mathf.Clamp(initialTimer, 0f, secondsPerTile),
            IncomingMoveDirection = incomingMoveDirection
        };

        item.transform.SetParent(transform, true);

        if (currentItem == null)
        {
            TryTakeNextBufferedItem();
        }
        else
        {
            UpdateBufferedItemPosition(inputIndex);
        }

        return true;
    }

    private bool TryTakeNextBufferedItem()
    {
        for (int i = 0; i < inputBuffers.Length; i++)
        {
            int inputIndex = (nextInputIndex + i) % inputBuffers.Length;

            if (!inputBuffers[inputIndex].HasItem)
            {
                continue;
            }

            BufferedInputItem bufferedItem = inputBuffers[inputIndex];

            currentItem = bufferedItem.Item;
            moveTimer = bufferedItem.InitialTimer;
            currentInputDirection = bufferedItem.IncomingMoveDirection;

            inputBuffers[inputIndex] = default;
            nextInputIndex = (inputIndex + 1) % inputBuffers.Length;

            UpdateItemPosition();
            return true;
        }

        return false;
    }

    private int GetInputIndex(Direction incomingMoveDirection)
    {
        for (int i = 0; i < inputBuffers.Length; i++)
        {
            if (GetInputDirectionByIndex(i) == incomingMoveDirection)
            {
                return i;
            }
        }

        return -1;
    }

    private Direction GetInputDirectionByIndex(int index)
    {
        switch (index)
        {
            case 0:
                return outputDirection;

            case 1:
                return DirectionUtility.TurnLeft(outputDirection);

            case 2:
                return DirectionUtility.TurnRight(outputDirection);

            default:
                return outputDirection;
        }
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

            TryTakeNextBufferedItem();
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
        Vector3 inputVector = DirectionUtility.ToVector3(currentInputDirection);
        Vector3 outputVector = DirectionUtility.ToVector3(outputDirection);

        float halfDistance = itemTravelDistance * 0.5f;

        Vector3 startPosition = center - inputVector * halfDistance;
        Vector3 middlePosition = center;
        Vector3 endPosition = center + outputVector * halfDistance;

        float t = Mathf.Clamp01(moveTimer / secondsPerTile);

        if (t < 0.5f)
        {
            currentItem.transform.position = Vector3.Lerp(startPosition, middlePosition, t * 2f);
        }
        else
        {
            currentItem.transform.position = Vector3.Lerp(middlePosition, endPosition, (t - 0.5f) * 2f);
        }
    }

    private void UpdateBufferedItemPosition(int inputIndex)
    {
        if (inputIndex < 0 || inputIndex >= inputBuffers.Length)
        {
            return;
        }

        if (!inputBuffers[inputIndex].HasItem)
        {
            return;
        }

        Vector3 center = GetCellCenterWorld();
        Direction inputDirection = inputBuffers[inputIndex].IncomingMoveDirection;
        Vector3 inputVector = DirectionUtility.ToVector3(inputDirection);

        float halfDistance = itemTravelDistance * 0.5f;
        inputBuffers[inputIndex].Item.transform.position = center - inputVector * halfDistance;
    }

    public int CollectCurrentItemToInventory(PlayerInventory inventory)
    {
        if (inventory == null)
        {
            return 0;
        }

        int collectedCount = 0;

        if (currentItem != null)
        {
            ItemData itemType = currentItem.Item;

            inventory.AddItem(itemType, 1);

            Destroy(currentItem.gameObject);
            currentItem = null;
            moveTimer = 0f;
            collectedCount++;
        }

        for (int i = 0; i < inputBuffers.Length; i++)
        {
            if (!inputBuffers[i].HasItem)
            {
                continue;
            }

            ItemData itemType = inputBuffers[i].Item.Item;

            inventory.AddItem(itemType, 1);

            Destroy(inputBuffers[i].Item.gameObject);
            inputBuffers[i] = default;
            collectedCount++;
        }

        return collectedCount;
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
