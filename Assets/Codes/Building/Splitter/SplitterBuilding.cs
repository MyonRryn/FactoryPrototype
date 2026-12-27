using System.Collections.Generic;
using UnityEngine;

public class SplitterBuilding : MonoBehaviour, IDirectionalReceiver, IOutputPortProvider, IBeltReceiverPreview
{
    public bool CanReceiveItem(ItemData item, Direction incomingMoveDirection)
        => item != null && currentItem == null && incomingMoveDirection == mainOutputDirection;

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
    private int plannedOutputIndex = -1;
    private Direction plannedOutputDirection = Direction.Right;
    private bool hasPlannedOutput;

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

        // 연결된 출력이 하나도 없을 때는 아이템을 중앙에 대기시킨다.
        // 이후 출력 벨트가 연결되면 그때 경로를 정하고 이동을 시작한다.
        if (!hasPlannedOutput)
        {
            if (!TryPlanNextConnectedOutput())
            {
                moveTimer = 0f;
                UpdateItemPosition();
                return;
            }

            moveTimer = 0f;
        }

        moveTimer += Time.deltaTime;

        if (moveTimer >= secondsPerTile)
        {
            TrySendToPlannedOutput();
        }

        UpdateItemPosition();
    }

    public void Initialize(Vector3Int newCell, Direction newMainOutputDirection)
    {
        cell = newCell;
        hasInitializedCell = true;

        mainOutputDirection = newMainOutputDirection;
        ResetPlannedOutput();

        Register();
        TryApplyOutputLocks();
    }

    public void SetDirection(Direction newMainOutputDirection)
    {
        mainOutputDirection = newMainOutputDirection;
        ResetPlannedOutput();

        if (currentItem != null)
        {
            TryPlanNextConnectedOutput();
            moveTimer = 0f;
        }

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

        // 실제로 연결된 출력만 대상으로 이번 아이템의 경로를 미리 확정한다.
        // 연결되지 않은 방향을 예정 경로로 잡았다가 전송 순간에 방향이 바뀌는 현상을 막는다.
        ResetPlannedOutput();
        TryPlanNextConnectedOutput();

        moveTimer = hasPlannedOutput
            ? Mathf.Clamp(initialTimer, 0f, secondsPerTile)
            : 0f;
        UpdateItemPosition();

        return true;
    }

    private void TrySendToPlannedOutput()
    {
        if (!hasPlannedOutput || plannedOutputIndex < 0)
        {
            moveTimer = 0f;
            return;
        }

        Vector3Int targetCell = cell + DirectionUtility.ToVector3Int(plannedOutputDirection);

        // 이동 중 출력 벨트가 철거됐다면 중앙으로 돌아가 다음 연결 출력을 다시 찾는다.
        if (!LogisticsRegistry.TryGetReceiver(targetCell, out _))
        {
            ResetPlannedOutput();
            moveTimer = 0f;
            TryPlanNextConnectedOutput();
            return;
        }

        float overflowTime = Mathf.Max(0f, moveTimer - secondsPerTile);

        if (TrySendToDirection(plannedOutputDirection, overflowTime))
        {
            nextOutputIndex = (plannedOutputIndex + 1) % 3;

            currentItem = null;
            moveTimer = 0f;
            ResetPlannedOutput();
            return;
        }

        // 선택된 출력이 잠겨 있으면 그 방향 끝에서 기다린다.
        // 다른 방향으로 즉시 재탐색하지 않아 시각적인 순간 이동이 발생하지 않는다.
        moveTimer = secondsPerTile;
    }

    private bool TryPlanNextConnectedOutput()
    {
        for (int i = 0; i < 3; i++)
        {
            int outputIndex = (nextOutputIndex + i) % 3;
            Direction outputDirection = GetOutputDirectionByIndex(outputIndex);
            Vector3Int targetCell = cell + DirectionUtility.ToVector3Int(outputDirection);

            if (!LogisticsRegistry.TryGetReceiver(
                targetCell,
                out IBeltReceiver receiver
            ))
            {
                continue;
            }

            // 컨베이어가 이미 아이템을 품고 있거나, 이 방향에서 받을 수 없다면
            // 현재 분배 후보에서 건너뛴다.
            // 다른 물류 건물은 기존 수신 로직을 유지하고 실제 전송 때 판정한다.
            if (!IsOutputImmediatelyAvailable(receiver, outputDirection))
            {
                continue;
            }

            plannedOutputIndex = outputIndex;
            plannedOutputDirection = outputDirection;
            hasPlannedOutput = true;
            return true;
        }

        ResetPlannedOutput();
        return false;
    }

    private bool IsOutputImmediatelyAvailable(
        IBeltReceiver receiver,
        Direction outputDirection
    )
    {
        if (receiver == null)
        {
            return false;
        }

        // 이번 버그의 핵심인 '첫 출력 컨베이어가 이미 차 있는가'만
        // 분배기 내부에서 직접 검사한다.
        // 공용 물류 인터페이스를 건드리지 않아 채굴기 등 다른 출력 경로에 영향을 주지 않는다.
        if (receiver is ConveyorTransport directConveyor)
        {
            return !directConveyor.HasItem() &&
                directConveyor.CanReceiveFrom(outputDirection);
        }

        if (receiver is Component component)
        {
            ConveyorTransport conveyor = component.GetComponent<ConveyorTransport>();

            if (conveyor != null)
            {
                return !conveyor.HasItem() &&
                    conveyor.CanReceiveFrom(outputDirection);
            }
        }

        return true;
    }

    private void ResetPlannedOutput()
    {
        plannedOutputIndex = -1;
        plannedOutputDirection = mainOutputDirection;
        hasPlannedOutput = false;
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

        if (!hasPlannedOutput)
        {
            currentItem.transform.position = center;
            return;
        }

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

        ItemData itemType = currentItem.Item;

        inventory.AddItem(itemType, 1);

        Destroy(currentItem.gameObject);
        currentItem = null;
        moveTimer = 0f;
        ResetPlannedOutput();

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
