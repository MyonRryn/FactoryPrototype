using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

public class MinerOutput : MonoBehaviour, IOutputPortProvider
{
    [System.Serializable]
    private class ItemIconEntry
    {
        public ItemData item;

        [FormerlySerializedAs("itemType")]
        [SerializeField, HideInInspector] private ItemType legacyItemType;

        public Sprite icon;

        public ItemData ResolveItem()
        {
            return LegacyItemReference.Resolve(item, legacyItemType);
        }
    }

    [Header("References")]
    [SerializeField] private Grid grid;

    [Tooltip("예비용 출력 위치. InitializeOutput이 호출되면 이 값보다 계산된 출력 칸을 우선 사용함")]
    [SerializeField] private Transform outputPoint;

    [SerializeField] private ItemOnBelt itemOnBeltPrefab;

    [Header("Output Item")]
    [SerializeField] private ItemData outputItem;

    [FormerlySerializedAs("outputItemType")]
    [SerializeField, HideInInspector] private ItemType legacyOutputItemType = ItemType.IronOre;
    [SerializeField] private Sprite fallbackOutputItemIcon;
    [SerializeField] private List<ItemIconEntry> itemIcons = new List<ItemIconEntry>();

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

    private ItemData OutputItem => LegacyItemReference.Resolve(outputItem, legacyOutputItemType);

    private void Awake()
    {
        ResolveGrid();
    }

    private void Update()
    {
        outputTimer += Time.deltaTime;

        if (outputTimer < secondsPerOutput)
        {
            return;
        }

        outputTimer -= secondsPerOutput;

        TryApplyOutputLockToOutputBelt();
        TickOutput();
    }

    public void SetOutputItemType(ItemData itemType)
    {
        outputItem = itemType;
    }

    public void InitializeOutput(
        Vector3Int anchorCell,
        List<Vector3Int> occupiedCells,
        Direction newOutputDirection,
        ItemData newOutputItemType
    )
    {
        outputDirection = newOutputDirection;
        outputItem = newOutputItemType;

        calculatedOutputCell = CalculateOutputCell(anchorCell, occupiedCells, outputDirection);
        hasCalculatedOutputCell = true;

        TryApplyOutputLockToOutputBelt();

        if (showDebugLog)
        {
            Debug.Log($"{name} 출력 초기화: {OutputItem}, 방향 {outputDirection}, 출력 칸 {calculatedOutputCell}");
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
        if (OutputItem == null)
        {
            return;
        }

        if (TryPlaceItemOnOutputBelt())
        {
            return;
        }

        TryStoreOne();
    }

    private bool TryPlaceItemOnOutputBelt()
    {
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

        ItemOnBelt item = Instantiate(itemOnBeltPrefab);
        ItemData itemData = OutputItem;

        if (itemData == null)
        {
            return false;
        }

        item.Initialize(itemData, GetIconForItemType(itemData));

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

    private Sprite GetIconForItemType(ItemData itemType)
    {
        for (int i = 0; i < itemIcons.Count; i++)
        {
            if (itemIcons[i] == null)
            {
                continue;
            }

            if (ItemDataIdentity.Same(itemIcons[i].ResolveItem(), itemType))
            {
                return itemIcons[i].icon;
            }
        }

        if (ItemDatabase.Instance != null)
        {
            Sprite databaseIcon = ItemDatabase.Instance.GetWorldSprite(itemType);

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
