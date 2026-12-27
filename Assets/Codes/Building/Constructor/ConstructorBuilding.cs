using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 2x2 제작기야.
///
/// 기본 회전(0도)의 내부 이동 경로는 다음과 같아.
/// (0,0) -> (0,1) -> (1,1) -> (1,0)
///
/// 입력은 (0,0)의 왼쪽에서 Right 방향으로 받고,
/// 출력은 (1,0)의 오른쪽으로 Right 방향으로 내보내.
/// 두 윗칸 사이의 중앙을 지날 때 입력 아이템이 결과 아이템으로 바뀌어.
/// </summary>
public class ConstructorBuilding : MonoBehaviour, IDirectionalReceiver, IOutputPortProvider, IMachineStatusProvider
{
    public MachineStatus GetMachineStatus()
    {
        if (!IsValidRecipe())
            return MachineStatus.Idle("레시피 미설정");
        if (inputInventory == null || outputInventory == null || itemOnBeltPrefab == null)
            return MachineStatus.Idle("설비 초기화 대기");
        // Inputs may already have been consumed by a running craft.
        if (isCrafting)
            return HasPowerForProduction() ? MachineStatus.Running("제작 중")
                : MachineStatus.PowerFailure(powerConsumer);
        if (!CanStoreAllOutputs())
            return MachineStatus.Output("결과물 저장 공간 부족");
        if (!HasRequiredInputs())
            return MachineStatus.Input("제작 재료 부족");
        if (!HasPowerForProduction())
            return MachineStatus.PowerFailure(powerConsumer);
        return MachineStatus.Idle("생산 대기");
    }

    [Header("References")]
    [SerializeField] private Grid grid;
    [SerializeField] private BuildingInventory inputInventory;
    [SerializeField] private BuildingInventory outputInventory;
    [SerializeField] private ItemOnBelt itemOnBeltPrefab;
    [SerializeField] private Transform internalItemParent;
    [SerializeField] private PowerConsumer powerConsumer;

    [Header("Placement Preview")]
    [SerializeField] private Sprite placementPreviewSprite;
    public Sprite PlacementPreviewSprite => placementPreviewSprite;

    [Header("Recipe")]
    [Tooltip("Machine Type이 Constructor인 레시피를 연결해.")]
    [SerializeField] private RecipeData recipe;

    [Header("Internal Item Sorting")]
    [Tooltip("비워두면 ItemOnBelt 프리팹의 Sorting Layer를 유지해.")]
    [SerializeField] private string internalItemSortingLayerName = "";
    [SerializeField] private int internalItemSortingOrder = 5;

    [Header("Debug")]
    [SerializeField] private bool showDebugLog;

    private Vector3Int inputCell;
    private Vector3Int topLeftCell;
    private Vector3Int topRightCell;
    private Vector3Int outputSourceCell;

    private Vector3 inputPoint;
    private Vector3 topLeftPoint;
    private Vector3 topRightPoint;
    private Vector3 outputPoint;

    private Direction inputMoveDirection = Direction.Right;
    private Direction outputDirection = Direction.Right;

    private Vector3Int registeredCell;
    private bool isRegistered;
    private bool hasStarted;
    private bool hasInitialized;

    private float craftProgress;
    private bool isCrafting;
    private bool hasChangedToOutput;
    private ItemOnBelt internalItem;

    public RecipeData Recipe => recipe;
    public BuildingInventory InputInventory => inputInventory;
    public BuildingInventory OutputInventory => outputInventory;
    public bool IsCrafting => isCrafting;
    public float CraftProgress => craftProgress;
    public float NormalizedCraftProgress =>
        recipe == null
            ? 0f
            : Mathf.Clamp01(craftProgress / Mathf.Max(0.05f, recipe.craftTime));

    public Vector3Int InputCell => inputCell;
    public Vector3Int OutputSourceCell => outputSourceCell;
    public Direction InputMoveDirection => inputMoveDirection;
    public Direction OutputDirection => outputDirection;

    private void Awake()
    {
        ResolveReferences();
    }

    private void Start()
    {
        // 설치 고스트는 Start 전에 이 컴포넌트가 비활성화되므로
        // 물류 레지스트리에 잘못 등록되지 않아.
        hasStarted = true;
        Register();
        TryApplyOutputLock();
    }

    private void OnEnable()
    {
        if (hasStarted)
        {
            Register();
            TryApplyOutputLock();
        }
    }

    private void OnDisable()
    {
        SetPowerDemand(false);
        Unregister();
    }

    private void Update()
    {
        TryApplyOutputLock();

        // 완성되어 출력 버퍼에 들어간 아이템의 배출은 전력과 분리해.
        TrySendOneOutput();

        ResolveReferences();

        if (isCrafting)
        {
            SetPowerDemand(true);

            // 정전이면 내부 아이템과 진행도를 현재 위치에서 그대로 멈춰.
            if (HasPowerForProduction())
            {
                UpdateCrafting();
            }
        }

        if (!isCrafting)
        {
            bool canStart = CanStartCraftNow();
            SetPowerDemand(canStart);

            if (canStart && HasPowerForProduction())
            {
                TryStartCraft();
            }
        }
    }

    /// <summary>
    /// BuildingPlacer가 설치 직후 호출해.
    /// anchorCell은 회전 전 로컬 좌표 (0,0)에 해당하는 칀이야.
    /// </summary>
    public void Initialize(
        Vector3Int anchorCell,
        List<Vector3Int> occupiedCells,
        int rotationIndex
    )
    {
        ResolveReferences();
        CalculateCellsAndDirections(anchorCell, rotationIndex);
        CalculatePathPoints();
        hasInitialized = true;

        if (hasStarted && isActiveAndEnabled)
        {
            Register();
            TryApplyOutputLock();
        }

        if (showDebugLog)
        {
            Debug.Log(
                $"{name} 제작기 초기화: " +
                $"입력 {inputCell}({inputMoveDirection}), " +
                $"출력 {outputSourceCell}({outputDirection})"
            );
        }
    }

    public IEnumerable<OutputPort> GetOutputPorts()
    {
        EnsureFallbackSetup();
        yield return new OutputPort(outputSourceCell, outputDirection);
    }

    public bool TryReceive(ItemOnBelt item)
    {
        return TryStoreInput(item);
    }

    public bool TryReceiveFromDirection(
        ItemOnBelt item,
        Direction incomingMoveDirection,
        float initialTimer = 0f
    )
    {
        EnsureFallbackSetup();

        if (incomingMoveDirection != inputMoveDirection)
        {
            return false;
        }

        return TryStoreInput(item);
    }

    private bool TryStoreInput(ItemOnBelt item)
    {
        if (item == null)
        {
            return false;
        }

        ResolveReferences();

        if (inputInventory == null || !IsValidRecipe())
        {
            return false;
        }

        if (!CanAcceptInput(item.Item))
        {
            if (showDebugLog)
            {
                Debug.Log(
                    $"{name}: {item.Item}은(는) " +
                    $"{recipe.recipeName} 레시피의 입력 재료가 아니어서 받지 않아."
                );
            }

            return false;
        }

        int remainingAmount = inputInventory.AddItem(item.Item, 1);

        if (remainingAmount > 0)
        {
            return false;
        }

        Destroy(item.gameObject);
        return true;
    }

    private bool CanStartCraftNow()
    {
        EnsureFallbackSetup();

        if (!IsValidRecipe() ||
            inputInventory == null ||
            outputInventory == null ||
            itemOnBeltPrefab == null)
        {
            return false;
        }

        return HasRequiredInputs() &&
            CanStoreAllOutputs();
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
        // PowerConsumer가 없는 구형 프리팹은 기존 동작을 유지해.
        return powerConsumer == null || powerConsumer.HasPower;
    }

    private void TryStartCraft()
    {
        ResolveReferences();
        EnsureFallbackSetup();

        if (!IsValidRecipe() ||
            inputInventory == null ||
            outputInventory == null ||
            itemOnBeltPrefab == null)
        {
            return;
        }

        if (!HasRequiredInputs() || !CanStoreAllOutputs())
        {
            return;
        }

        if (!ConsumeRequiredInputs())
        {
            return;
        }

        if (!TryGetPrimaryInputType(out ItemData inputType))
        {
            RefundConsumedInputsToBuffer();
            return;
        }

        internalItem = CreateInternalItem(inputType, inputPoint);

        if (internalItem == null)
        {
            RefundConsumedInputsToBuffer();
            return;
        }

        craftProgress = 0f;
        hasChangedToOutput = false;
        isCrafting = true;

        if (showDebugLog)
        {
            Debug.Log($"{name}: {recipe.recipeName} 제작 시작");
        }
    }

    private void UpdateCrafting()
    {
        if (!IsValidRecipe() || internalItem == null)
        {
            CancelCurrentCraftToInputBuffer();
            return;
        }

        float craftTime = Mathf.Max(0.05f, recipe.craftTime);
        craftProgress += Time.deltaTime;

        float normalizedProgress =
            Mathf.Clamp01(craftProgress / craftTime);

        UpdateInternalItemPosition(normalizedProgress);

        // 첫 구간이 1/3, 두 번째 구간의 절반이 추가로 1/6이므로
        // 전체 진행도의 정확히 절반에서 두 윗칸 사이 중앙을 지나.
        if (!hasChangedToOutput && normalizedProgress >= 0.5f)
        {
            ChangeInternalItemToOutput();
        }

        if (craftProgress < craftTime)
        {
            return;
        }

        CompleteCraft();
    }

    private void UpdateInternalItemPosition(float normalizedProgress)
    {
        if (internalItem == null)
        {
            return;
        }

        float pathProgress = Mathf.Clamp01(normalizedProgress) * 3f;
        Vector3 position;

        if (pathProgress < 1f)
        {
            position = Vector3.Lerp(
                inputPoint,
                topLeftPoint,
                pathProgress
            );
        }
        else if (pathProgress < 2f)
        {
            position = Vector3.Lerp(
                topLeftPoint,
                topRightPoint,
                pathProgress - 1f
            );
        }
        else
        {
            position = Vector3.Lerp(
                topRightPoint,
                outputPoint,
                pathProgress - 2f
            );
        }

        position.z = transform.position.z;
        internalItem.transform.position = position;
    }

    private void ChangeInternalItemToOutput()
    {
        if (internalItem == null)
        {
            return;
        }

        if (!TryGetPrimaryOutputType(out ItemData outputType))
        {
            return;
        }

        internalItem.Initialize(outputType, GetIcon(outputType));
        hasChangedToOutput = true;
    }

    private void CompleteCraft()
    {
        if (!hasChangedToOutput)
        {
            ChangeInternalItemToOutput();
        }

        Dictionary<ItemData, int> outputs =
            BuildItemAmountMap(recipe.outputs);

        foreach (KeyValuePair<ItemData, int> output in outputs)
        {
            int remainingAmount = outputInventory.AddItem(
                output.Key,
                output.Value
            );

            if (remainingAmount > 0)
            {
                Debug.LogError(
                    $"{name}: 출력 공간을 미리 확인했지만 " +
                    $"{output.Key} {remainingAmount}개를 저장하지 못했어."
                );
            }
        }

        // internalItem은 제작 경로를 보여주는 미리보기 전용이야.
        // 완성품은 outputInventory가 보관하므로 사이클이 끝나면 제거해서
        // 다음 제작 미리보기 아이템이 바로 새로 흐를 수 있게 해.
        ClearInternalItem();
        hasChangedToOutput = false;

        craftProgress = 0f;
        isCrafting = false;

        if (showDebugLog)
        {
            Debug.Log($"{name}: {recipe.recipeName} 제작 완료");
        }
    }

    private void TrySendOneOutput()
    {
        ResolveReferences();
        EnsureFallbackSetup();

        if (grid == null || outputInventory == null || itemOnBeltPrefab == null)
        {
            return;
        }

        if (!TryGetNextOutputItem(out ItemData outputType))
        {
            return;
        }

        Vector3Int targetCell =
            outputSourceCell + DirectionUtility.ToVector3Int(outputDirection);

        if (!LogisticsRegistry.TryGetReceiver(targetCell, out IBeltReceiver receiver))
        {
            return;
        }

        ConveyorOutputLockUtility.TryApplyOutputLockToReceiver(
            receiver,
            outputDirection
        );

        // 제작 경로 미리보기(internalItem)와 실제 출력 아이템을 분리해.
        // 그래야 출력 버퍼에 완성품이 쌓여 있어도 다음 제작 사이클이 계속돼.
        ItemOnBelt worldItem = Instantiate(itemOnBeltPrefab);
        worldItem.Initialize(outputType, GetIcon(outputType));

        bool received;

        if (receiver is IDirectionalReceiver directionalReceiver)
        {
            received = directionalReceiver.TryReceiveFromDirection(
                worldItem,
                outputDirection,
                0f
            );
        }
        else
        {
            received = receiver.TryReceive(worldItem);
        }

        if (!received)
        {
            Destroy(worldItem.gameObject);
            return;
        }

        if (!outputInventory.RemoveItem(outputType, 1))
        {
            Debug.LogError(
                $"{name}: 출력한 {outputType}을 출력 버퍼에서 제거하지 못했어."
            );
        }
    }

    private ItemOnBelt CreateInternalItem(
        ItemData itemType,
        Vector3 worldPosition
    )
    {
        Transform parent = internalItemParent != null
            ? internalItemParent
            : transform;

        ItemOnBelt newItem = Instantiate(
            itemOnBeltPrefab,
            worldPosition,
            Quaternion.identity,
            parent
        );

        if (newItem == null)
        {
            return null;
        }

        newItem.Initialize(itemType, GetIcon(itemType));
        ApplyInternalSorting(newItem);
        return newItem;
    }

    private void ApplyInternalSorting(ItemOnBelt item)
    {
        if (item == null)
        {
            return;
        }

        SpriteRenderer renderer = item.GetComponent<SpriteRenderer>();

        if (renderer == null)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(internalItemSortingLayerName))
        {
            renderer.sortingLayerName = internalItemSortingLayerName;
        }

        renderer.sortingOrder = internalItemSortingOrder;
    }

    private void ApplyPrefabSorting(ItemOnBelt item)
    {
        if (item == null || itemOnBeltPrefab == null)
        {
            return;
        }

        SpriteRenderer itemRenderer = item.GetComponent<SpriteRenderer>();
        SpriteRenderer prefabRenderer =
            itemOnBeltPrefab.GetComponent<SpriteRenderer>();

        if (itemRenderer == null || prefabRenderer == null)
        {
            return;
        }

        itemRenderer.sortingLayerID = prefabRenderer.sortingLayerID;
        itemRenderer.sortingOrder = prefabRenderer.sortingOrder;
    }

    private bool HasRequiredInputs()
    {
        if (!IsValidRecipe() || inputInventory == null)
        {
            return false;
        }

        Dictionary<ItemData, int> inputs =
            BuildItemAmountMap(recipe.inputs);

        if (inputs.Count == 0)
        {
            return false;
        }

        foreach (KeyValuePair<ItemData, int> input in inputs)
        {
            if (!inputInventory.HasItem(input.Key, input.Value))
            {
                return false;
            }
        }

        return true;
    }

    private bool ConsumeRequiredInputs()
    {
        Dictionary<ItemData, int> inputs =
            BuildItemAmountMap(recipe.inputs);

        Dictionary<ItemData, int> removedInputs =
            new Dictionary<ItemData, int>(ItemDataComparer.Instance);

        foreach (KeyValuePair<ItemData, int> input in inputs)
        {
            if (inputInventory.RemoveItem(input.Key, input.Value))
            {
                removedInputs.Add(input.Key, input.Value);
                continue;
            }

            Debug.LogError(
                $"{name}: 제작 재료 {input.Key} {input.Value}개를 소비하지 못했어."
            );

            // 앞에서 이미 빠진 재료가 있다면 전부 되돌려서
            // 부분 소비 상태가 남지 않게 해.
            foreach (KeyValuePair<ItemData, int> removed in removedInputs)
            {
                inputInventory.AddItem(removed.Key, removed.Value);
            }

            return false;
        }

        return true;
    }

    private void RefundConsumedInputsToBuffer()
    {
        if (!IsValidRecipe() || inputInventory == null)
        {
            return;
        }

        Dictionary<ItemData, int> inputs =
            BuildItemAmountMap(recipe.inputs);

        foreach (KeyValuePair<ItemData, int> input in inputs)
        {
            int remaining = inputInventory.AddItem(input.Key, input.Value);

            if (remaining > 0)
            {
                Debug.LogError(
                    $"{name}: 취소된 제작 재료 {input.Key} {remaining}개를 " +
                    "입력 버퍼에 되돌리지 못했어."
                );
            }
        }
    }

    private void CancelCurrentCraftToInputBuffer()
    {
        if (isCrafting)
        {
            RefundConsumedInputsToBuffer();
        }

        isCrafting = false;
        craftProgress = 0f;
        hasChangedToOutput = false;
        ClearInternalItem();
    }

    private bool CanStoreAllOutputs()
    {
        if (!IsValidRecipe() || outputInventory == null)
        {
            return false;
        }

        Dictionary<ItemData, int> outputs =
            BuildItemAmountMap(recipe.outputs);

        if (outputs.Count == 0)
        {
            return false;
        }

        // 제작기 UI의 출력 슬롯 하나를 실제 아이템 스택 하나처럼 취급해.
        // BuildingInventory에 여분 슬롯이 있더라도 동일 결과물을 스택 최대치보다
        // 더 쌓지 않고, 플레이어나 물류가 비워 주면 다시 제작을 재개해.
        foreach (KeyValuePair<ItemData, int> output in outputs)
        {
            int maxStack = ItemDatabase.Instance != null
                ? Mathf.Max(1, ItemDatabase.Instance.GetMaxStack(output.Key))
                : 999;

            int currentAmount = outputInventory.GetItemCount(output.Key);

            if (currentAmount + output.Value > maxStack)
            {
                return false;
            }
        }

        return outputInventory.CanAddItems(outputs);
    }

    private bool HasPendingOutput()
    {
        if (!IsValidRecipe() || outputInventory == null)
        {
            return false;
        }

        return TryGetNextOutputItem(out _);
    }

    private bool TryGetNextOutputItem(out ItemData itemType)
    {
        itemType = default;

        if (!IsValidRecipe() || outputInventory == null)
        {
            return false;
        }

        for (int i = 0; i < recipe.outputs.Count; i++)
        {
            ItemAmount output = recipe.outputs[i];

            if (!IsUsableItemAmount(output))
            {
                continue;
            }

            ItemData candidate = output.item;

            if (outputInventory.GetItemCount(candidate) <= 0)
            {
                continue;
            }

            itemType = candidate;
            return true;
        }

        return false;
    }

    private bool TryGetPrimaryInputType(out ItemData itemType)
    {
        return TryGetFirstUsableType(recipe.inputs, out itemType);
    }

    private bool TryGetPrimaryOutputType(out ItemData itemType)
    {
        return TryGetFirstUsableType(recipe.outputs, out itemType);
    }

    private bool TryGetFirstUsableType(
        List<ItemAmount> itemAmounts,
        out ItemData itemType
    )
    {
        itemType = default;

        if (itemAmounts == null)
        {
            return false;
        }

        for (int i = 0; i < itemAmounts.Count; i++)
        {
            if (!IsUsableItemAmount(itemAmounts[i]))
            {
                continue;
            }

            itemType = itemAmounts[i].item;
            return true;
        }

        return false;
    }

    /// <summary>
    /// 현재 연결된 레시피가 해당 아이템을 입력 재료로 사용하는지 확인해.
    /// false를 반환하면 컨베이어 아이템은 제거되지 않고 벨트 위에 남아.
    /// </summary>
    public bool CanAcceptInput(ItemData itemType)
    {
        return IsValidRecipe() && recipe.AcceptsInput(itemType);
    }

    private bool IsValidRecipe()
    {
        return recipe != null &&
            recipe.CanCraftAt(MachineType.Constructor) &&
            recipe.inputs != null &&
            recipe.outputs != null;
    }

    /// <summary>
    /// UI에서 제작 레시피를 바꿀 때 사용해.
    /// 진행 중이었다면 소비된 재료를 입력 버퍼로 되돌리고 새 레시피로 전환해.
    /// </summary>
    public void SetRecipe(RecipeData newRecipe)
    {
        if (newRecipe != null && !newRecipe.CanCraftAt(MachineType.Constructor))
        {
            Debug.LogWarning($"{name}: 제작기에서 사용할 수 없는 레시피야.");
            return;
        }

        if (recipe == newRecipe)
        {
            return;
        }

        if (isCrafting)
        {
            CancelCurrentCraftToInputBuffer();
        }

        ClearInternalItem();
        craftProgress = 0f;
        isCrafting = false;
        hasChangedToOutput = false;
        recipe = newRecipe;
    }

    private bool IsUsableItemAmount(ItemAmount itemAmount)
    {
        return itemAmount != null &&
            itemAmount.item != null &&
            itemAmount.amount > 0;
    }

    private Dictionary<ItemData, int> BuildItemAmountMap(
        List<ItemAmount> itemAmounts
    )
    {
        Dictionary<ItemData, int> result =
            new Dictionary<ItemData, int>(ItemDataComparer.Instance);

        if (itemAmounts == null)
        {
            return result;
        }

        for (int i = 0; i < itemAmounts.Count; i++)
        {
            ItemAmount itemAmount = itemAmounts[i];

            if (!IsUsableItemAmount(itemAmount))
            {
                continue;
            }

            ItemData itemType = itemAmount.item;

            if (!result.ContainsKey(itemType))
            {
                result.Add(itemType, 0);
            }

            result[itemType] += itemAmount.amount;
        }

        return result;
    }

    public int CollectAllToInventory(PlayerInventory playerInventory)
    {
        if (playerInventory == null)
        {
            return 0;
        }

        ResolveReferences();

        int collectedAmount = 0;

        // 제작 중에는 재료가 이미 입력 버퍼에서 빠져 있으므로
        // 해체할 때 그 재료도 다시 돌려줘.
        if (isCrafting && IsValidRecipe())
        {
            Dictionary<ItemData, int> consumedInputs =
                BuildItemAmountMap(recipe.inputs);

            foreach (KeyValuePair<ItemData, int> input in consumedInputs)
            {
                playerInventory.AddItem(input.Key, input.Value);
                collectedAmount += input.Value;
            }
        }

        HashSet<BuildingInventory> collectedInventories =
            new HashSet<BuildingInventory>();

        if (inputInventory != null && collectedInventories.Add(inputInventory))
        {
            collectedAmount += inputInventory.CollectAllTo(playerInventory);
        }

        if (outputInventory != null && collectedInventories.Add(outputInventory))
        {
            collectedAmount += outputInventory.CollectAllTo(playerInventory);
        }

        isCrafting = false;
        craftProgress = 0f;
        hasChangedToOutput = false;
        ClearInternalItem();

        return collectedAmount;
    }

    private void CalculateCellsAndDirections(
        Vector3Int anchorCell,
        int rotationIndex
    )
    {
        inputCell = anchorCell + RotateCellOffset(
            new Vector3Int(0, 0, 0),
            rotationIndex
        );

        topLeftCell = anchorCell + RotateCellOffset(
            new Vector3Int(0, 1, 0),
            rotationIndex
        );

        topRightCell = anchorCell + RotateCellOffset(
            new Vector3Int(1, 1, 0),
            rotationIndex
        );

        outputSourceCell = anchorCell + RotateCellOffset(
            new Vector3Int(1, 0, 0),
            rotationIndex
        );

        // 기본 방향에서는 왼쪽 벨트에서 오른쪽으로 들어오고,
        // 오른쪽 벨트로 계속 오른쪽 방향으로 출력해.
        inputMoveDirection = RotateDirection(
            Direction.Right,
            rotationIndex
        );

        outputDirection = RotateDirection(
            Direction.Right,
            rotationIndex
        );
    }

    private Vector3Int RotateCellOffset(
        Vector3Int offset,
        int rotationIndex
    )
    {
        int normalizedRotation = NormalizeRotationIndex(rotationIndex);

        switch (normalizedRotation)
        {
            case 0:
                return new Vector3Int(offset.x, offset.y, 0);

            case 1:
                return new Vector3Int(-offset.y, offset.x, 0);

            case 2:
                return new Vector3Int(-offset.x, -offset.y, 0);

            case 3:
                return new Vector3Int(offset.y, -offset.x, 0);

            default:
                return offset;
        }
    }

    private Direction RotateDirection(
        Direction direction,
        int rotationIndex
    )
    {
        int normalizedRotation = NormalizeRotationIndex(rotationIndex);
        Direction result = direction;

        for (int i = 0; i < normalizedRotation; i++)
        {
            result = DirectionUtility.TurnLeft(result);
        }

        return result;
    }

    private int NormalizeRotationIndex(int rotationIndex)
    {
        int normalizedRotation = rotationIndex % 4;

        if (normalizedRotation < 0)
        {
            normalizedRotation += 4;
        }

        return normalizedRotation;
    }

    private void CalculatePathPoints()
    {
        if (grid != null)
        {
            inputPoint = grid.GetCellCenterWorld(inputCell);
            topLeftPoint = grid.GetCellCenterWorld(topLeftCell);
            topRightPoint = grid.GetCellCenterWorld(topRightCell);
            outputPoint = grid.GetCellCenterWorld(outputSourceCell);
        }
        else
        {
            // Grid 참조가 없는 프리팹 미리보기용 보조 좌표야.
            inputPoint = transform.TransformPoint(new Vector3(-0.5f, -0.5f, 0f));
            topLeftPoint = transform.TransformPoint(new Vector3(-0.5f, 0.5f, 0f));
            topRightPoint = transform.TransformPoint(new Vector3(0.5f, 0.5f, 0f));
            outputPoint = transform.TransformPoint(new Vector3(0.5f, -0.5f, 0f));
        }

        inputPoint.z = transform.position.z;
        topLeftPoint.z = transform.position.z;
        topRightPoint.z = transform.position.z;
        outputPoint.z = transform.position.z;
    }

    private void EnsureFallbackSetup()
    {
        if (hasInitialized)
        {
            return;
        }

        ResolveReferences();

        int rotationIndex = Mathf.RoundToInt(
            transform.eulerAngles.z / 90f
        );

        Vector3 fallbackInputWorld =
            transform.TransformPoint(new Vector3(-0.5f, -0.5f, 0f));

        Vector3Int fallbackAnchor = grid != null
            ? grid.WorldToCell(fallbackInputWorld)
            : Vector3Int.zero;

        CalculateCellsAndDirections(fallbackAnchor, rotationIndex);
        CalculatePathPoints();
    }

    private void Register()
    {
        ResolveReferences();
        EnsureFallbackSetup();

        if (grid == null)
        {
            Debug.LogError(
                $"{name}: Grid를 찾지 못해서 제작기 입력을 등록할 수 없어."
            );
            return;
        }

        if (isRegistered)
        {
            if (registeredCell == inputCell)
            {
                return;
            }

            LogisticsRegistry.Unregister(registeredCell, this);
            isRegistered = false;
        }

        LogisticsRegistry.Register(inputCell, this);
        registeredCell = inputCell;
        isRegistered = true;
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

    private void TryApplyOutputLock()
    {
        EnsureFallbackSetup();

        Vector3Int targetCell =
            outputSourceCell + DirectionUtility.ToVector3Int(outputDirection);

        ConveyorOutputLockUtility.TryApplyOutputLockToCell(
            targetCell,
            outputDirection
        );
    }

    private Sprite GetIcon(ItemData itemType)
    {
        if (ItemDatabase.Instance == null)
        {
            return null;
        }

        return ItemDatabase.Instance.GetIcon(itemType);
    }

    private void ClearInternalItem()
    {
        if (internalItem == null)
        {
            return;
        }

        Destroy(internalItem.gameObject);
        internalItem = null;
    }

    private void ResolveGrid()
    {
        if (grid == null)
        {
            grid = FindFirstObjectByType<Grid>();
        }
    }

    private void ResolveReferences()
    {
        ResolveGrid();

        if (internalItemParent == null)
        {
            internalItemParent = transform;
        }

        if (powerConsumer == null)
        {
            powerConsumer = GetComponent<PowerConsumer>();
        }

        if (powerConsumer == null)
        {
            powerConsumer = GetComponentInParent<PowerConsumer>();
        }

        if (powerConsumer == null)
        {
            powerConsumer = GetComponentInChildren<PowerConsumer>(true);
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        ResolveReferences();

        if (recipe != null && recipe.machineType != MachineType.Constructor)
        {
            Debug.LogWarning(
                $"{name}: 제작기에는 Machine Type이 Constructor인 레시피를 연결해야 해.",
                this
            );
        }

        if (inputInventory != null && inputInventory == outputInventory)
        {
            Debug.LogWarning(
                $"{name}: 입력 버퍼와 출력 버퍼는 서로 다른 BuildingInventory를 연결해야 해.",
                this
            );
        }
    }
#endif
}
