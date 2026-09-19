using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 레시피의 재료를 입력 버퍼에서 소비하고,
/// 결과물을 출력 버퍼에 만든 뒤 컨베이어로 내보내는 제련기야.
///
/// 기본 프리팹 방향은 Right를 기준으로 해.
/// 2x1 제련기라면 뒤쪽 칸이 입력, 앞쪽 칸이 출력이 돼.
/// </summary>
public class SmelterBuilding : MonoBehaviour, IDirectionalReceiver, IOutputPortProvider
{
    [Header("References")]
    [SerializeField] private Grid grid;
    [SerializeField] private BuildingInventory inputInventory;
    [SerializeField] private BuildingInventory outputInventory;
    [SerializeField] private ItemOnBelt itemOnBeltPrefab;

    [Header("Recipe")]
    [Tooltip("비워두면 첫 입력 아이템을 기준으로 Refiner 레시피를 자동 선택해.")]
    [SerializeField] private RecipeData recipe;

    private RecipeCatalog recipeCatalog;

    [Header("Visual")]
    [SerializeField] private ProductionMachineVisual machineVisual;

    [Header("Debug")]
    [SerializeField] private bool showDebugLog;

    private Vector3Int inputCell;
    private Vector3Int outputSourceCell;
    private Direction outputDirection = Direction.Right;
    private bool hasInitializedCells;

    private Vector3Int registeredCell;
    private bool isRegistered;
    private bool hasStarted;

    private float craftProgress;
    private bool isProducing;

    public RecipeData Recipe => recipe;
    public BuildingInventory InputInventory => inputInventory;
    public BuildingInventory OutputInventory => outputInventory;
    public float CraftProgress => craftProgress;
    public float NormalizedCraftProgress =>
        recipe == null
            ? 0f
            : Mathf.Clamp01(craftProgress / Mathf.Max(0.05f, recipe.craftTime));
    public bool IsProducing => isProducing;
    public Direction OutputDirection => outputDirection;
    public Vector3Int InputCell => inputCell;
    public Vector3Int OutputSourceCell => outputSourceCell;

    private void Awake()
    {
        ResolveReferences();

        SetActiveVisual(false);
    }

    private void Start()
    {
        // 설치 고스트는 Start 전에 컴포넌트가 비활성화되므로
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
        Unregister();
    }

    private void Update()
    {
        TryApplyOutputLock();
        TrySendOneOutput();
        UpdateProduction();
    }

    public void Initialize(
        Vector3Int anchorCell,
        List<Vector3Int> occupiedCells,
        Direction newOutputDirection
    )
    {
        outputDirection = newOutputDirection;
        CalculatePortCells(anchorCell, occupiedCells);
        hasInitializedCells = true;

        if (hasStarted && isActiveAndEnabled)
        {
            Register();
            TryApplyOutputLock();
        }

        if (showDebugLog)
        {
            Debug.Log(
                $"{name} 제련기 초기화: 입력 {inputCell}, " +
                $"출력 원점 {outputSourceCell}, 방향 {outputDirection}"
            );
        }
    }

    public IEnumerable<OutputPort> GetOutputPorts()
    {
        EnsureFallbackCells();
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
        // Right 방향 제련기는 왼쪽 벨트에서 Right 방향으로 들어오는 아이템을 받아.
        if (incomingMoveDirection != outputDirection)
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

        if (inputInventory == null)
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

    private void UpdateProduction()
    {
        ResolveReferences();

        if (!IsValidRecipe() || inputInventory == null || outputInventory == null)
        {
            StopProduction(true);
            return;
        }

        if (!isProducing)
        {
            if (!HasRequiredInputs() || !CanStoreAllOutputs())
            {
                SetActiveVisual(false);
                return;
            }

            isProducing = true;
            craftProgress = 0f;
            SetActiveVisual(true);
        }

        float craftTime = Mathf.Max(0.05f, recipe.craftTime);
        craftProgress += Time.deltaTime;

        if (craftProgress < craftTime)
        {
            return;
        }

        if (!HasRequiredInputs() || !CanStoreAllOutputs())
        {
            StopProduction(true);
            return;
        }

        CompleteCraft();
    }

    private void CompleteCraft()
    {
        Dictionary<ItemData, int> requiredInputs =
            BuildItemAmountMap(recipe.inputs);

        foreach (KeyValuePair<ItemData, int> input in requiredInputs)
        {
            inputInventory.RemoveItem(
                input.Key,
                input.Value
            );
        }

        Dictionary<ItemData, int> producedOutputs =
            BuildItemAmountMap(recipe.outputs);

        foreach (KeyValuePair<ItemData, int> output in producedOutputs)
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

        if (showDebugLog)
        {
            Debug.Log($"{name}: {recipe.recipeName} 제작 완료");
        }

        craftProgress = 0f;

        // 다음 제작도 바로 가능한 경우에는 가동 상태를 유지해.
        if (HasRequiredInputs() && CanStoreAllOutputs())
        {
            isProducing = true;
            SetActiveVisual(true);
        }
        else
        {
            StopProduction(true);
        }
    }

    private void StopProduction(bool resetProgress)
    {
        isProducing = false;

        if (resetProgress)
        {
            craftProgress = 0f;
        }

        SetActiveVisual(false);
    }

    private bool HasRequiredInputs()
    {
        if (!IsValidRecipe() || inputInventory == null)
        {
            return false;
        }

        Dictionary<ItemData, int> requiredInputs =
            BuildItemAmountMap(recipe.inputs);

        if (requiredInputs.Count == 0)
        {
            return false;
        }

        foreach (KeyValuePair<ItemData, int> input in requiredInputs)
        {
            if (!inputInventory.HasItem(
                input.Key,
                input.Value
            ))
            {
                return false;
            }
        }

        return true;
    }

    private bool CanStoreAllOutputs()
    {
        if (!IsValidRecipe() || outputInventory == null)
        {
            return false;
        }

        Dictionary<ItemData, int> requiredSpace =
            BuildItemAmountMap(recipe.outputs);

        if (requiredSpace.Count == 0)
        {
            return false;
        }

        return outputInventory.CanAddItems(requiredSpace);
    }

    /// <summary>
    /// 현재 연결된 레시피가 해당 아이템을 입력 재료로 사용하는지 확인해.
    /// false를 반환하면 컨베이어 아이템은 제거되지 않고 벨트 위에 남아.
    /// </summary>
    public bool CanAcceptInput(ItemData itemType)
    {
        if (itemType == null)
        {
            return false;
        }

        if (IsValidRecipe())
        {
            return recipe.AcceptsInput(itemType);
        }

        if (!TryFindUniqueRecipeForInput(itemType, out RecipeData matchedRecipe))
        {
            return false;
        }

        SetRecipe(matchedRecipe);
        return true;
    }

    /// <summary>
    /// 아직 레시피가 정해지지 않은 제련기에 첫 입력이 들어올 때 사용해.
    /// 현재 해금된 Refiner 레시피 중 해당 아이템을 입력으로 사용하는 레시피가
    /// 정확히 하나일 때만 자동으로 선택해.
    /// </summary>
    private bool TryFindUniqueRecipeForInput(
        ItemData itemType,
        out RecipeData matchedRecipe
    )
    {
        matchedRecipe = null;

        if (itemType == null)
        {
            return false;
        }

        ResolveRecipeCatalog();

        if (recipeCatalog == null || recipeCatalog.Recipes == null)
        {
            return false;
        }

        for (int i = 0; i < recipeCatalog.Recipes.Count; i++)
        {
            RecipeData candidate = recipeCatalog.Recipes[i];

            if (candidate == null ||
                !candidate.CanCraftAt(MachineType.Refiner) ||
                !candidate.AcceptsInput(itemType))
            {
                continue;
            }

            if (candidate.unlockTier > 1 &&
                !ResearchProgression.IsTierUnlocked(candidate.unlockTier))
            {
                continue;
            }

            if (matchedRecipe != null &&
                !AreEquivalentRecipes(matchedRecipe, candidate))
            {
                if (showDebugLog)
                {
                    Debug.Log(
                        $"{name}: {itemType.DisplayName}을(를) 입력으로 쓰는 " +
                        "Refiner 레시피가 둘 이상이라 자동 선택하지 않아."
                    );
                }

                matchedRecipe = null;
                return false;
            }

            matchedRecipe = candidate;
        }

        if (matchedRecipe != null && showDebugLog)
        {
            Debug.Log(
                $"{name}: {itemType.DisplayName} 입력으로 " +
                $"{matchedRecipe.recipeName} 레시피를 자동 선택했어."
            );
        }

        return matchedRecipe != null;
    }

    private void ResolveRecipeCatalog()
    {
        if (recipeCatalog == null)
        {
            recipeCatalog = Resources.Load<RecipeCatalog>("MOTE/RecipeCatalog");
        }
    }

    private static bool AreEquivalentRecipes(RecipeData a, RecipeData b)
    {
        if (a == b)
        {
            return true;
        }

        if (a == null || b == null)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(a.recipeId) &&
            !string.IsNullOrWhiteSpace(b.recipeId))
        {
            return string.Equals(
                a.recipeId.Trim(),
                b.recipeId.Trim(),
                System.StringComparison.OrdinalIgnoreCase
            );
        }

        return false;
    }

    private bool IsValidRecipe()
    {
        return recipe != null &&
            recipe.CanCraftAt(MachineType.Refiner) &&
            recipe.inputs != null &&
            recipe.outputs != null;
    }

    /// <summary>
    /// UI에서 제련 레시피를 바꿀 때 사용해.
    /// 진행 중인 사이클은 취소하고 새 레시피로 전환해.
    /// 입력 버퍼 안의 기존 아이템은 그대로 남겨서 플레이어가 다시 꺼낼 수 있어.
    /// </summary>
    public void SetRecipe(RecipeData newRecipe)
    {
        if (newRecipe != null && !newRecipe.CanCraftAt(MachineType.Refiner))
        {
            Debug.LogWarning($"{name}: 제련기에서 사용할 수 없는 레시피야.");
            return;
        }

        if (recipe == newRecipe)
        {
            return;
        }

        StopProduction(true);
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

    private void TrySendOneOutput()
    {
        ResolveReferences();
        EnsureFallbackCells();

        if (grid == null || outputInventory == null || itemOnBeltPrefab == null)
        {
            return;
        }

        if (!TryGetNextOutputItem(out ItemData itemType))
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

        ItemOnBelt worldItem = Instantiate(itemOnBeltPrefab);
        worldItem.Initialize(itemType, GetIcon(itemType));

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

        if (!outputInventory.RemoveItem(itemType, 1))
        {
            Debug.LogError(
                $"{name}: 출력한 {itemType}을 출력 버퍼에서 제거하지 못했어."
            );
        }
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

    public int CollectAllToInventory(PlayerInventory playerInventory)
    {
        if (playerInventory == null)
        {
            return 0;
        }

        ResolveReferences();

        int collectedAmount = 0;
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

        StopProduction(true);
        return collectedAmount;
    }

    private void CalculatePortCells(
        Vector3Int anchorCell,
        List<Vector3Int> occupiedCells
    )
    {
        if (occupiedCells == null || occupiedCells.Count == 0)
        {
            inputCell = anchorCell;
            outputSourceCell = anchorCell;
            return;
        }

        Vector3 directionVector = DirectionUtility.ToVector3(outputDirection);

        inputCell = occupiedCells[0];
        outputSourceCell = occupiedCells[0];

        float smallestDot = Vector3.Dot((Vector3)occupiedCells[0], directionVector);
        float largestDot = smallestDot;

        for (int i = 1; i < occupiedCells.Count; i++)
        {
            Vector3Int occupiedCell = occupiedCells[i];
            float dot = Vector3.Dot((Vector3)occupiedCell, directionVector);

            if (dot < smallestDot)
            {
                smallestDot = dot;
                inputCell = occupiedCell;
            }

            if (dot > largestDot)
            {
                largestDot = dot;
                outputSourceCell = occupiedCell;
            }
        }
    }

    private void EnsureFallbackCells()
    {
        if (hasInitializedCells)
        {
            return;
        }

        ResolveGrid();

        Vector3Int centerCell = grid != null
            ? grid.WorldToCell(transform.position)
            : Vector3Int.zero;

        inputCell = centerCell;
        outputSourceCell = centerCell;
    }

    private void Register()
    {
        ResolveReferences();
        EnsureFallbackCells();

        if (grid == null)
        {
            Debug.LogError($"{name}: Grid를 찾지 못해서 제련기 입력을 등록할 수 없어.");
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
        EnsureFallbackCells();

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

    private void SetActiveVisual(bool active)
    {
        if (machineVisual == null)
        {
            return;
        }

        machineVisual.SetActive(active);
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

        if (machineVisual == null)
        {
            machineVisual = GetComponentInChildren<ProductionMachineVisual>();
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        ResolveReferences();

        if (recipe != null && recipe.machineType != MachineType.Refiner)
        {
            Debug.LogWarning(
                $"{name}: 제련기에는 Machine Type이 Refiner인 레시피를 연결해야 해.",
                this
            );
        }

        if (inputInventory != null && inputInventory == outputInventory)
        {
            Debug.LogWarning(
                $"{name}: 입력 버퍼와 출력 버퍼는 서로 다른 BuildingInventory를 연결하는 편이 안전해.",
                this
            );
        }
    }
#endif

    private void OnDrawGizmosSelected()
    {
        ResolveGrid();
        EnsureFallbackCells();

        if (grid == null)
        {
            return;
        }

        Gizmos.color = Color.cyan;
        Gizmos.DrawWireCube(
            grid.GetCellCenterWorld(inputCell),
            Vector3.one * 0.8f
        );

        Gizmos.color = Color.yellow;
        Vector3Int outputTargetCell =
            outputSourceCell + DirectionUtility.ToVector3Int(outputDirection);

        Gizmos.DrawWireCube(
            grid.GetCellCenterWorld(outputTargetCell),
            Vector3.one * 0.8f
        );
    }
}
