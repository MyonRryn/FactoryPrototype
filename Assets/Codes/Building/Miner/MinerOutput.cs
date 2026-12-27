using System.Collections.Generic;
using UnityEngine;

public class MinerOutput : MonoBehaviour, IOutputPortProvider, IMachineStatusProvider
{
    // Observation of the last attempted output, not a new production rule.
    private bool lastOutputBlocked;

    public MachineStatus GetMachineStatus()
    {
        if (outputItemData == null)
            return MachineStatus.Input("채굴할 광물 없음");
        if (storedAmount >= storageCapacity &&
            (lastOutputBlocked || grid == null ||
             !LogisticsRegistry.TryGetReceiver(GetOutputCell(), out _)))
            return MachineStatus.Output("채굴물 저장 공간 부족 / 배출 막힘");
        if (!HasPowerForProduction())
            return MachineStatus.PowerFailure(powerConsumer);
        return MachineStatus.Running("채굴 중");
    }


    [Header("References")]
    [SerializeField] private Grid grid;

    [Tooltip("예비용 출력 위치. InitializeOutput이 호출되면 이 값보다 계산된 출력 칸을 우선 사용함")]
    [SerializeField] private Transform outputPoint;

    [SerializeField] private ItemOnBelt itemOnBeltPrefab;
    [SerializeField] private PowerConsumer powerConsumer;

    [Header("Output Item")]
    [SerializeField] private ItemData outputItemData;
    [SerializeField] private Sprite fallbackOutputItemIcon;

    [Header("Miner Setting")]
    [SerializeField] private float secondsPerOutput = 2f;
    [SerializeField] private int storageCapacity = 100;
    [SerializeField] private int storedAmount;

    [Header("Debug")]
    [SerializeField] private bool showDebugLog = false;

    private float outputTimer;

    private bool hasCalculatedOutputCell = false;
    private Vector3Int calculatedOutputCell;
    private Direction outputDirection = Direction.Right;

    public ItemData OutputItem => outputItemData;
    public int StoredAmount => storedAmount;
    public int StorageCapacity => storageCapacity;
    public float SecondsPerOutput => Mathf.Max(0.05f, secondsPerOutput);
    public float NormalizedProductionProgress =>
        Mathf.Clamp01(outputTimer / SecondsPerOutput);

    private void Awake()
    {
        ResolveGrid();
        ResolvePowerConsumer();
    }

    private void OnDisable()
    {
        SetPowerDemand(false);
    }

    private void Update()
    {
        ResolvePowerConsumer();

        bool wantsPower = CanProduceNow();
        SetPowerDemand(wantsPower);

        if (!wantsPower || !HasPowerForProduction())
        {
            return;
        }

        outputTimer += Time.deltaTime;

        if (outputTimer < secondsPerOutput)
        {
            return;
        }

        outputTimer -= secondsPerOutput;

        TryApplyOutputLockToOutputBelt();
        TickOutput();
    }

    public void SetOutputItem(ItemData item)
    {
        outputItemData = item;
    }

    /// <summary>
    /// 내부 버퍼에 쌓인 채굴물을 플레이어에게 전부 옮겨.
    /// 실제로 이동한 개수를 반환해.
    /// </summary>
    public int CollectTo(PlayerInventory inventory)
    {
        if (inventory == null || storedAmount <= 0)
        {
            return 0;
        }

        int amount = storedAmount;
        storedAmount = 0;
        inventory.AddItem(outputItemData, amount);
        return amount;
    }

    public void InitializeOutput(
        Vector3Int anchorCell,
        List<Vector3Int> occupiedCells,
        Direction newOutputDirection,
        ItemData newOutputItem
    )
    {
        outputDirection = newOutputDirection;
        outputItemData = newOutputItem;

        calculatedOutputCell = CalculateOutputCell(anchorCell, occupiedCells, outputDirection);
        hasCalculatedOutputCell = true;

        TryApplyOutputLockToOutputBelt();

        if (showDebugLog)
        {
            Debug.Log($"{name} 출력 초기화: {outputItemData}, 방향 {outputDirection}, 출력 칸 {calculatedOutputCell}");
        }
    }

    public IEnumerable<OutputPort> GetOutputPorts()
    {
        ResolveGrid();

        if (grid == null)
        {
            yield break;
        }

        Vector3Int outputCell = GetOutputCell();
        Vector3Int sourceCell = outputCell - DirectionUtility.ToVector3Int(outputDirection);

        yield return new OutputPort(sourceCell, outputDirection);
    }

    private Vector3Int CalculateOutputCell(
        Vector3Int anchorCell,
        List<Vector3Int> occupiedCells,
        Direction direction
    )
    {
        Vector3Int directionOffset = DirectionUtility.ToVector3Int(direction);

        if (occupiedCells == null || occupiedCells.Count == 0)
        {
            return anchorCell + directionOffset;
        }

        Vector3 directionVector = DirectionUtility.ToVector3(direction);

        Vector3Int bestCell = occupiedCells[0];
        float bestDot = Vector3.Dot((Vector3)bestCell, directionVector);

        for (int i = 1; i < occupiedCells.Count; i++)
        {
            Vector3Int cell = occupiedCells[i];
            float dot = Vector3.Dot((Vector3)cell, directionVector);

            if (dot > bestDot)
            {
                bestDot = dot;
                bestCell = cell;
            }
        }

        return bestCell + directionOffset;
    }

    private void TickOutput()
    {
        if (TryPlaceItemOnOutputBelt())
        {
            lastOutputBlocked = false;
            return;
        }

        TryStoreOne();
        lastOutputBlocked = storedAmount >= storageCapacity;
    }

    private bool TryPlaceItemOnOutputBelt()
    {
        using var profile = LogisticsRegistry.OutputProfiler.Auto();
        if (grid == null)
        {
            if (showDebugLog)
            {
                Debug.LogWarning($"{name} 출력 실패: Grid가 없어.");
            }

            return false;
        }

        if (itemOnBeltPrefab == null)
        {
            if (showDebugLog)
            {
                Debug.LogWarning($"{name} 출력 실패: ItemOnBeltPrefab이 없어.");
            }

            return false;
        }

        Vector3Int outputCell = GetOutputCell();

        if (!LogisticsRegistry.TryGetReceiver(outputCell, out IBeltReceiver receiver))
        {
            if (showDebugLog)
            {
                Debug.LogWarning($"{name} 출력 실패: {outputCell} 칸에 받을 수 있는 대상이 없어.");
            }

            return false;
        }

        ConveyorOutputLockUtility.TryApplyOutputLockToReceiver(receiver, outputDirection);

        if (receiver is IBeltReceiverPreview preview && !preview.CanReceiveItem(outputItemData, outputDirection))
            return false;

        ItemOnBelt item = Instantiate(itemOnBeltPrefab);
        item.Initialize(outputItemData, GetIconForItem(outputItemData));

        bool received = false;

        if (receiver is IDirectionalReceiver directionalReceiver)
        {
            received = directionalReceiver.TryReceiveFromDirection(
                item,
                outputDirection,
                0f
            );
        }
        else
        {
            received = receiver.TryReceive(item);
        }

        if (received)
        {
            return true;
        }

        Destroy(item.gameObject);
        return false;
    }

    private void TryApplyOutputLockToOutputBelt()
    {
        ResolveGrid();

        if (grid == null)
        {
            return;
        }

        ConveyorOutputLockUtility.TryApplyOutputLockToCell(
            GetOutputCell(),
            outputDirection
        );
    }

    private Vector3Int GetOutputCell()
    {
        if (hasCalculatedOutputCell)
        {
            return calculatedOutputCell;
        }

        if (outputPoint != null && grid != null)
        {
            return grid.WorldToCell(outputPoint.position);
        }

        if (grid == null)
        {
            return Vector3Int.zero;
        }

        return grid.WorldToCell(transform.position) + DirectionUtility.ToVector3Int(outputDirection);
    }

    private Sprite GetIconForItem(ItemData item)
    {
        if (item != null)
        {
            Sprite directIcon = item.Icon != null ? item.Icon : item.WorldSprite;

            if (directIcon != null)
            {
                return directIcon;
            }
        }

        if (ItemDatabase.Instance != null)
        {
            Sprite databaseIcon = ItemDatabase.Instance.GetIcon(item);

            if (databaseIcon != null)
            {
                return databaseIcon;
            }
        }

        return fallbackOutputItemIcon;
    }

    private void TryStoreOne()
    {
        if (storedAmount >= storageCapacity)
        {
            return;
        }

        storedAmount++;
    }

    private bool CanProduceNow()
    {
        if (outputItemData == null)
        {
            return false;
        }

        if (storedAmount < storageCapacity)
        {
            return true;
        }

        ResolveGrid();

        if (grid == null)
        {
            return false;
        }

        return LogisticsRegistry.TryGetReceiver(
            GetOutputCell(),
            out _
        );
    }

    private void ResolvePowerConsumer()
    {
        if (powerConsumer != null)
        {
            return;
        }

        powerConsumer = GetComponent<PowerConsumer>();

        if (powerConsumer == null)
        {
            powerConsumer = GetComponentInParent<PowerConsumer>();
        }

        if (powerConsumer == null)
        {
            powerConsumer = GetComponentInChildren<PowerConsumer>(true);
        }
    }

    private void SetPowerDemand(bool value)
    {
        if (powerConsumer != null)
        {
            powerConsumer.SetPowerDemand(value);
        }
    }

    private bool HasPowerForProduction()
    {
        // 구형 프리팹에 PowerConsumer가 없으면 기존 동작을 유지해.
        return powerConsumer == null || powerConsumer.HasPower;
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
        ResolvePowerConsumer();

        secondsPerOutput = Mathf.Max(0.05f, secondsPerOutput);
        storageCapacity = Mathf.Max(0, storageCapacity);
        storedAmount = Mathf.Clamp(storedAmount, 0, storageCapacity);
    }

    private void OnDrawGizmosSelected()
    {
        if (!hasCalculatedOutputCell)
        {
            if (outputPoint == null)
            {
                return;
            }

            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(outputPoint.position, Vector3.one * 0.8f);
            return;
        }

        ResolveGrid();

        if (grid == null)
        {
            return;
        }

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(grid.GetCellCenterWorld(calculatedOutputCell), Vector3.one * 0.8f);
    }
}
