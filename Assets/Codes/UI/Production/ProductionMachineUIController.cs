using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 제작기, 제련기, 채굴기의 내부 UI를 하나의 공통 패널로 관리해.
/// 제작기/제련기는 입력 -> 출력 구조를 사용하고,
/// 채굴기는 중앙에 출력 아이템 하나만 보여줘.
/// </summary>
public class ProductionMachineUIController : MonoBehaviour
{
    private enum MachineViewType
    {
        None,
        Constructor,
        Smelter,
        Miner
    }

    private enum MachineStatus
    {
        Running,
        Waiting,
        Blocked
    }
    
    private sealed class SlotBinding
    {
        public ProductionItemSlotUI ui;
        public ItemData itemType;
        public BuildingInventory inventory;
    }

    [Header("Panel")]
    [SerializeField] private GameObject root;
    [SerializeField] private Button closeButton;
    [SerializeField] private TMP_Text machineNameText;

    [Header("Status")]
    [SerializeField] private Image statusLight;
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private Color runningColor =
        new Color(0.20f, 0.85f, 0.32f, 1f);
    [SerializeField] private Color waitingColor =
        new Color(1f, 0.75f, 0.12f, 1f);
    [SerializeField] private Color blockedColor =
        new Color(0.95f, 0.20f, 0.18f, 1f);

    [Header("Recipe")]
    [SerializeField] private TMP_Dropdown recipeDropdown;

    [Header("Constructor / Smelter Flow")]
    [SerializeField] private GameObject processingFlowRoot;
    [SerializeField] private Transform inputSlotParent;
    [SerializeField] private Transform outputSlotParent;
    [SerializeField] private ProductionItemSlotUI productionSlotPrefab;
    [SerializeField] private Image processingProgressFill;
    [SerializeField] private TMP_Text processingTimeText;

    [Header("Miner Flow")]
    [SerializeField] private GameObject minerFlowRoot;
    [SerializeField] private Transform minerSlotParent;
    [SerializeField] private Image minerProgressFill;
    [SerializeField] private TMP_Text minerTimeText;

    [Header("Player Inventory")]
    [SerializeField] private GameObject playerInventoryPanel;
    [SerializeField] private PlayerInventoryGridUI playerGrid;

    [Header("Refresh")]
    [SerializeField, Min(0.02f)] private float amountRefreshInterval = 0.1f;

    private readonly List<SlotBinding> inputSlotBindings =
        new List<SlotBinding>();

    private readonly List<SlotBinding> outputSlotBindings =
        new List<SlotBinding>();

    private readonly List<RecipeData> dropdownRecipes =
        new List<RecipeData>();

    private MachineViewType viewType;
    private ConstructorBuilding constructorBuilding;
    private SmelterBuilding smelterBuilding;
    private MinerBuilding minerBuilding;
    private PlayerInventory playerInventory;
    private GameObject targetBuilding;

    private float nextAmountRefreshTime;
    private bool rebuildingDropdown;
    private RecipeData lastDisplayedRecipe;
    private int openedFrame = -1;

    public bool IsOpen => root != null && root.activeSelf;

    private void Awake()
    {
        if (closeButton != null)
            closeButton.onClick.AddListener(Close);

        if (recipeDropdown != null)
        {
            recipeDropdown.onValueChanged.AddListener(
                HandleRecipeDropdownChanged
            );
        }

        if (root != null)
            root.SetActive(false);

        // 내부 패널의 activeSelf는 건드리지 않아.
        // 생산 UI 전체의 표시/숨김은 root 하나로 관리해.
        SetFlowVisibility(false, false);
    }

    private void Update()
    {
        if (ItemOverlay.Blocking) return;
        if (!IsOpen)
            return;

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            Close();
            return;
        }

        if (Time.frameCount != openedFrame && Input.GetKeyDown(KeyCode.E))
        {
            GameUIState.BlockPlayerInteractionForCurrentFrame();
            Close();
            return;
        }

        RefreshRecipeViewIfChanged();
        RefreshProgressAndStatus();

        if (Time.unscaledTime >= nextAmountRefreshTime)
        {
            nextAmountRefreshTime =
                Time.unscaledTime + amountRefreshInterval;

            RefreshSlotAmounts();
        }
    }

    public void Open(GameObject building, PlayerInventory targetPlayerInventory)
    {
        if (building == null || targetPlayerInventory == null)
            return;

        if (!TryResolveMachine(building))
        {
            Debug.LogWarning(
                $"{building.name}에서 제작기/제련기/채굴기를 찾지 못했어."
            );
            return;
        }

        if (!GameUIState.TryOpenModal(this))
            return;

        InventoryUI ordinaryInventoryUI =
            FindFirstObjectByType<InventoryUI>();

        if (ordinaryInventoryUI != null)
            ordinaryInventoryUI.Close();

        targetBuilding = building;
        playerInventory = targetPlayerInventory;

        SetMachineName();
        SubscribeMachineInventories();
        SetupFlow();
        BuildRecipeDropdown();
        BuildProductionSlots();

        // root를 먼저 켠 뒤 인벤토리 계층을 활성화해.
        // 예전에는 playerGrid 자체만 켜서, 그 위의 PlayerInventoryPanel이
        // 비활성화되어 있으면 제작기/제련기/채굴기 모두 인벤토리가 안 보일 수 있었어.
        if (root != null)
            root.SetActive(true);

        EnsurePlayerInventoryVisible();

        if (playerGrid != null)
        {
            playerGrid.Bind(
                playerInventory,
                viewType == MachineViewType.Miner
                    ? null
                    : MovePlayerStackToMachine
            );
        }

        openedFrame = Time.frameCount;

        nextAmountRefreshTime = 0f;
        RefreshSlotAmounts();
        RefreshProgressAndStatus();
    }

    public void Close()
    {
        UnsubscribeMachineInventories();

        if (playerGrid != null)
            playerGrid.Unbind();

        // 내부 인벤토리 패널은 따로 끄지 않아. root가 전체 UI를 숨겨.
        ClearProductionSlots();

        playerInventory = null;
        targetBuilding = null;
        constructorBuilding = null;
        smelterBuilding = null;
        minerBuilding = null;
        viewType = MachineViewType.None;
        lastDisplayedRecipe = null;

        if (root != null)
            root.SetActive(false);

        GameUIState.CloseModal(this);
    }

    private bool TryResolveMachine(GameObject building)
    {
        constructorBuilding = building.GetComponent<ConstructorBuilding>();
        smelterBuilding = building.GetComponent<SmelterBuilding>();
        minerBuilding = building.GetComponent<MinerBuilding>();

        if (constructorBuilding != null)
        {
            viewType = MachineViewType.Constructor;
            return true;
        }

        if (smelterBuilding != null)
        {
            viewType = MachineViewType.Smelter;
            return true;
        }

        if (minerBuilding != null)
        {
            viewType = MachineViewType.Miner;
            return true;
        }

        viewType = MachineViewType.None;
        return false;
    }

    private void EnsurePlayerInventoryVisible()
    {
        // Inspector에 명시적으로 패널을 연결한 경우 그 계층을 우선 살려.
        if (playerInventoryPanel != null)
            ActivateHierarchyUpToRoot(playerInventoryPanel.transform);

        if (playerGrid == null)
            return;

        // playerGrid만 SetActive(true) 해서는 부모 패널이 꺼져 있을 때 보이지 않아.
        // root 바로 아래까지 경로 전체를 활성화해서 기계 종류와 무관하게 항상 보여줘.
        ActivateHierarchyUpToRoot(playerGrid.transform);
    }

    private void ActivateHierarchyUpToRoot(Transform target)
    {
        if (target == null)
            return;

        Transform rootTransform = root != null ? root.transform : null;

        if (rootTransform != null &&
            target != rootTransform &&
            !target.IsChildOf(rootTransform))
        {
            Debug.LogWarning(
                $"{target.name}이 Production UI root 바깥에 있어. " +
                "Player Inventory UI 계층을 확인해줘."
            );

            target.gameObject.SetActive(true);
            return;
        }

        Transform current = target;

        while (current != null && current != rootTransform)
        {
            if (!current.gameObject.activeSelf)
                current.gameObject.SetActive(true);

            current = current.parent;
        }
    }

    private void SetMachineName()
    {
        if (machineNameText == null)
            return;

        string displayName =
            targetBuilding != null ? targetBuilding.name : "생산 건물";

        if (targetBuilding != null)
        {
            BuildingInstance instance =
                targetBuilding.GetComponent<BuildingInstance>();

            if (instance != null && instance.BuildingData != null)
                displayName = instance.BuildingData.DisplayName;
        }

        machineNameText.text = displayName;
    }

    private void SetupFlow()
    {
        bool isProcessingMachine =
            viewType == MachineViewType.Constructor ||
            viewType == MachineViewType.Smelter;

        bool isMiner = viewType == MachineViewType.Miner;

        SetFlowVisibility(isProcessingMachine, isMiner);

        if (recipeDropdown != null)
            recipeDropdown.gameObject.SetActive(isProcessingMachine);
    }

    private void SetFlowVisibility(bool processingVisible, bool minerVisible)
    {
        if (processingFlowRoot != null)
            processingFlowRoot.SetActive(processingVisible);

        if (minerFlowRoot != null)
            minerFlowRoot.SetActive(minerVisible);
    }

    private void BuildRecipeDropdown()
    {
        if (recipeDropdown == null)
            return;

        dropdownRecipes.Clear();

        if (viewType != MachineViewType.Constructor &&
            viewType != MachineViewType.Smelter)
        {
            recipeDropdown.gameObject.SetActive(false);
            return;
        }

        MachineType machineType =
            viewType == MachineViewType.Constructor
                ? MachineType.Constructor
                : MachineType.Refiner;

        RecipeData currentRecipe = GetCurrentRecipe();

        // 제련기는 첫 입력 재료로 레시피를 자동 선택할 수 있어.
        // null 항목을 드롭다운의 "자동 선택" 상태로 사용해.
        if (viewType == MachineViewType.Smelter)
        {
            dropdownRecipes.Add(null);
        }

        RecipeCatalog catalog =
            Resources.Load<RecipeCatalog>("MOTE/RecipeCatalog");

        if (catalog != null && catalog.Recipes != null)
        {
            for (int i = 0; i < catalog.Recipes.Count; i++)
            {
                RecipeData candidate = catalog.Recipes[i];

                if (candidate == null || !candidate.CanCraftAt(machineType))
                    continue;

                if (candidate.unlockTier > 1 &&
                    !ResearchProgression.IsTierUnlocked(candidate.unlockTier))
                    continue;

                // Catalog 안에 같은 레시피 참조가 중복되어 있거나,
                // 같은 recipeId를 가진 별도 RecipeData가 있어도 한 번만 보여줘.
                if (FindEquivalentRecipeIndex(candidate) >= 0)
                    continue;

                dropdownRecipes.Add(candidate);
            }
        }

        if (currentRecipe != null)
        {
            int equivalentIndex = FindEquivalentRecipeIndex(currentRecipe);

            if (equivalentIndex >= 0)
            {
                // 프리팹이 예전 RecipeData를 들고 있어도 Catalog 쪽 최신 에셋으로 통일해.
                RecipeData catalogRecipe = dropdownRecipes[equivalentIndex];

                if (catalogRecipe != currentRecipe)
                {
                    currentRecipe = catalogRecipe;
                    ApplyRecipeToCurrentMachine(currentRecipe);
                }
            }
            else
            {
                int insertIndex =
                    viewType == MachineViewType.Smelter ? 1 : 0;

                dropdownRecipes.Insert(
                    Mathf.Clamp(insertIndex, 0, dropdownRecipes.Count),
                    currentRecipe
                );
            }
        }

        // 제작기는 기존처럼 첫 사용 가능한 레시피를 기본값으로 사용해.
        // 제련기는 null(자동 선택) 상태를 유지해서 첫 입력 재료가 레시피를 결정하게 해.
        if (viewType == MachineViewType.Constructor &&
            currentRecipe == null &&
            dropdownRecipes.Count > 0)
        {
            currentRecipe = dropdownRecipes[0];
            ApplyRecipeToCurrentMachine(currentRecipe);
        }

        rebuildingDropdown = true;
        recipeDropdown.ClearOptions();

        List<TMP_Dropdown.OptionData> options =
            new List<TMP_Dropdown.OptionData>();

        int selectedIndex = 0;

        for (int i = 0; i < dropdownRecipes.Count; i++)
        {
            RecipeData recipe = dropdownRecipes[i];

            if (recipe == null)
            {
                options.Add(
                    new TMP_Dropdown.OptionData("자동 선택")
                );

                if (currentRecipe == null)
                    selectedIndex = i;

                continue;
            }

            GetPrimaryOutput(recipe, out ItemData outputItem, out int _);

            string optionName = outputItem != null
                ? outputItem.DisplayName
                : recipe.recipeName;

            Sprite optionIcon = outputItem != null
                ? outputItem.Icon
                : null;

            options.Add(
                new TMP_Dropdown.OptionData(optionName, optionIcon, Color.white)
            );

            if (AreEquivalentRecipes(recipe, currentRecipe))
                selectedIndex = i;
        }

        if (options.Count == 0)
        {
            options.Add(
                new TMP_Dropdown.OptionData("사용 가능한 레시피 없음")
            );
        }

        recipeDropdown.AddOptions(options);
        recipeDropdown.value =
            Mathf.Clamp(selectedIndex, 0, options.Count - 1);
        recipeDropdown.RefreshShownValue();
        rebuildingDropdown = false;
    }

    private int FindEquivalentRecipeIndex(RecipeData targetRecipe)
    {
        if (targetRecipe == null)
            return -1;

        for (int i = 0; i < dropdownRecipes.Count; i++)
        {
            if (AreEquivalentRecipes(dropdownRecipes[i], targetRecipe))
                return i;
        }

        return -1;
    }

    private static bool AreEquivalentRecipes(RecipeData a, RecipeData b)
    {
        if (a == b)
            return true;

        if (a == null || b == null)
            return false;

        if (!string.IsNullOrWhiteSpace(a.recipeId) &&
            !string.IsNullOrWhiteSpace(b.recipeId))
        {
            return string.Equals(
                a.recipeId.Trim(),
                b.recipeId.Trim(),
                System.StringComparison.OrdinalIgnoreCase
            );
        }

        // 이전 RecipeData처럼 recipeId가 비어 있는 경우만 이름을 호환 키로 사용해.
        return !string.IsNullOrWhiteSpace(a.recipeName) &&
               !string.IsNullOrWhiteSpace(b.recipeName) &&
               string.Equals(
                   a.recipeName.Trim(),
                   b.recipeName.Trim(),
                   System.StringComparison.Ordinal
               );
    }

    private void HandleRecipeDropdownChanged(int index)
    {
        if (rebuildingDropdown ||
            index < 0 ||
            index >= dropdownRecipes.Count)
            return;

        RecipeData selectedRecipe = dropdownRecipes[index];

        // 같은 레시피를 다시 고른 경우에는 버퍼를 회수하지 않아.
        if (AreEquivalentRecipes(GetCurrentRecipe(), selectedRecipe))
        {
            return;
        }

        // 레시피를 바꾸기 전에 기존 레시피 기준으로
        // 진행 중 재료 + 입력 버퍼 + 완성된 출력물을 전부 플레이어에게 돌려줘.
        CollectCurrentMachineItemsToPlayer();
        ApplyRecipeToCurrentMachine(selectedRecipe);

        BuildProductionSlots();
        RefreshSlotAmounts();
        RefreshProgressAndStatus();
    }

    private void CollectCurrentMachineItemsToPlayer()
    {
        if (playerInventory == null)
        {
            return;
        }

        if (viewType == MachineViewType.Constructor &&
            constructorBuilding != null)
        {
            constructorBuilding.CollectAllToInventory(playerInventory);
        }
        else if (viewType == MachineViewType.Smelter &&
                 smelterBuilding != null)
        {
            smelterBuilding.CollectAllToInventory(playerInventory);
        }
    }

    private void ApplyRecipeToCurrentMachine(RecipeData recipe)
    {
        if (viewType == MachineViewType.Constructor &&
            constructorBuilding != null)
        {
            constructorBuilding.SetRecipe(recipe);
        }
        else if (viewType == MachineViewType.Smelter &&
                 smelterBuilding != null)
        {
            smelterBuilding.SetRecipe(recipe);
        }
    }

    private void BuildProductionSlots()
    {
        ClearProductionSlots();

        if (productionSlotPrefab == null)
            return;

        if (viewType == MachineViewType.Miner)
        {
            BuildMinerSlot();
            return;
        }

        RecipeData recipe = GetCurrentRecipe();
        lastDisplayedRecipe = recipe;

        if (recipe == null)
            return;

        BuildingInventory inputInventory = GetInputInventory();
        BuildingInventory outputInventory = GetOutputInventory();

        if (recipe.inputs != null)
        {
            for (int i = 0; i < recipe.inputs.Count; i++)
            {
                ItemAmount input = recipe.inputs[i];

                if (!TryGetItemAmountData(
                        input,
                        out ItemData item,
                        out ItemData itemType,
                        out int recipeAmount
                    ))
                    continue;

                int internalAmount = inputInventory != null
                    ? inputInventory.GetItemCount(itemType)
                    : 0;

                ProductionItemSlotUI slot =
                    Instantiate(productionSlotPrefab, inputSlotParent);

                ItemData capturedType = itemType;

                slot.Bind(
                    item,
                    recipeAmount,
                    internalAmount,
                    () => MoveMachineItemToPlayer(
                        inputInventory,
                        capturedType
                    )
                );

                inputSlotBindings.Add(
                    new SlotBinding
                    {
                        ui = slot,
                        itemType = itemType,
                        inventory = inputInventory
                    }
                );
            }
        }

        if (recipe.outputs != null)
        {
            for (int i = 0; i < recipe.outputs.Count; i++)
            {
                ItemAmount output = recipe.outputs[i];

                if (!TryGetItemAmountData(
                        output,
                        out ItemData item,
                        out ItemData itemType,
                        out int recipeAmount
                    ))
                    continue;

                int internalAmount = outputInventory != null
                    ? outputInventory.GetItemCount(itemType)
                    : 0;

                ProductionItemSlotUI slot =
                    Instantiate(productionSlotPrefab, outputSlotParent);

                ItemData capturedType = itemType;

                slot.Bind(
                    item,
                    recipeAmount,
                    internalAmount,
                    () => MoveMachineItemToPlayer(
                        outputInventory,
                        capturedType
                    )
                );

                outputSlotBindings.Add(
                    new SlotBinding
                    {
                        ui = slot,
                        itemType = itemType,
                        inventory = outputInventory
                    }
                );
            }
        }

        if (processingTimeText != null)
            processingTimeText.text = $"{Mathf.Max(0f, recipe.craftTime):0.##}s";
    }

    private void BuildMinerSlot()
    {
        if (minerBuilding == null || minerSlotParent == null)
            return;

        ItemData itemType = minerBuilding.ProducedItem;

        ItemData itemData = ItemDatabase.Instance != null
            ? ItemDatabase.Instance.GetItemData(itemType)
            : null;

        ProductionItemSlotUI slot =
            Instantiate(productionSlotPrefab, minerSlotParent);

        slot.Bind(
            itemData,
            minerBuilding.ProductionAmount,
            minerBuilding.StoredAmount,
            CollectMinerToPlayer
        );

        outputSlotBindings.Add(
            new SlotBinding
            {
                ui = slot,
                itemType = itemType,
                inventory = null
            }
        );

        if (minerTimeText != null)
            minerTimeText.text = $"{minerBuilding.ProductionInterval:0.##}s";
    }

    private void ClearProductionSlots()
    {
        DestroyChildren(inputSlotParent);
        DestroyChildren(outputSlotParent);
        DestroyChildren(minerSlotParent);

        inputSlotBindings.Clear();
        outputSlotBindings.Clear();
    }

    private static void DestroyChildren(Transform parent)
    {
        if (parent == null)
            return;

        for (int i = parent.childCount - 1; i >= 0; i--)
            Destroy(parent.GetChild(i).gameObject);
    }

    private void RefreshRecipeViewIfChanged()
    {
        if (viewType != MachineViewType.Constructor &&
            viewType != MachineViewType.Smelter)
        {
            return;
        }

        RecipeData currentRecipe = GetCurrentRecipe();

        if (AreEquivalentRecipes(lastDisplayedRecipe, currentRecipe))
        {
            return;
        }

        BuildRecipeDropdown();
        BuildProductionSlots();
        RefreshSlotAmounts();
    }

    private void RefreshSlotAmounts()
    {
        for (int i = 0; i < inputSlotBindings.Count; i++)
        {
            SlotBinding binding = inputSlotBindings[i];

            if (binding.ui == null)
                continue;

            int amount = binding.inventory != null
                ? binding.inventory.GetItemCount(binding.itemType)
                : 0;

            binding.ui.SetInternalAmount(amount);
        }

        for (int i = 0; i < outputSlotBindings.Count; i++)
        {
            SlotBinding binding = outputSlotBindings[i];

            if (binding.ui == null)
                continue;

            int amount =
                viewType == MachineViewType.Miner && minerBuilding != null
                    ? minerBuilding.StoredAmount
                    : binding.inventory != null
                        ? binding.inventory.GetItemCount(binding.itemType)
                        : 0;

            binding.ui.SetInternalAmount(amount);
        }
    }

    private void RefreshProgressAndStatus()
    {
        float normalizedProgress = 0f;

        if (viewType == MachineViewType.Constructor &&
            constructorBuilding != null)
        {
            normalizedProgress = constructorBuilding.NormalizedCraftProgress;
        }
        else if (viewType == MachineViewType.Smelter &&
                 smelterBuilding != null)
        {
            normalizedProgress = smelterBuilding.NormalizedCraftProgress;
        }
        else if (viewType == MachineViewType.Miner &&
                 minerBuilding != null)
        {
            normalizedProgress = minerBuilding.NormalizedProductionProgress;
        }

        if (processingProgressFill != null)
            processingProgressFill.fillAmount = Mathf.Clamp01(normalizedProgress);

        if (minerProgressFill != null)
            minerProgressFill.fillAmount = Mathf.Clamp01(normalizedProgress);

        ApplyStatus(GetCurrentStatus());
    }

    private MachineStatus GetCurrentStatus()
    {
        PowerConsumer consumer = targetBuilding != null
            ? targetBuilding.GetComponent<PowerConsumer>()
            : null;

        bool isTemporaryMiner = viewType == MachineViewType.Miner &&
            minerBuilding != null && minerBuilding.IsTemporary;

        if (consumer != null && !isTemporaryMiner)
        {
            PowerNode node = consumer.PowerNode;
            if (!consumer.isActiveAndEnabled || node == null ||
                node.ConnectionCount == 0 || node.Network == null)
                return MachineStatus.Blocked;

            if (!consumer.HasPower)
                return consumer.WantsPower ? MachineStatus.Blocked : MachineStatus.Waiting;
        }

        if (viewType == MachineViewType.Miner)
        {
            if (minerBuilding == null || minerBuilding.ProducedItem == null ||
                minerBuilding.MaxStorageAmount <= 0)
                return MachineStatus.Blocked;

            return minerBuilding.StoredAmount >= minerBuilding.MaxStorageAmount
                ? MachineStatus.Waiting
                : MachineStatus.Running;
        }

        RecipeData recipe = GetCurrentRecipe();

        if (recipe == null)
            return MachineStatus.Blocked;

        if (viewType == MachineViewType.Constructor &&
            constructorBuilding != null &&
            constructorBuilding.IsCrafting)
            return MachineStatus.Running;

        if (viewType == MachineViewType.Smelter &&
            smelterBuilding != null &&
            smelterBuilding.IsProducing)
            return MachineStatus.Running;

        return HasRequiredInputs(recipe) && CanStoreOutputs(recipe)
            ? MachineStatus.Running
            : MachineStatus.Waiting;
    }

    private void ApplyStatus(MachineStatus status)
    {
        if (statusText != null)
        {
            statusText.text = status switch
            {
                MachineStatus.Running => "가동 중",
                MachineStatus.Waiting => "대기 중",
                _ => "가동 중단"
            };
        }

        if (statusLight == null)
            return;

        switch (status)
        {
            case MachineStatus.Running:
                statusLight.color = runningColor;
                break;
            case MachineStatus.Waiting:
                statusLight.color = waitingColor;
                break;
            default:
                statusLight.color = blockedColor;
                break;
        }
    }

    private bool HasRequiredInputs(RecipeData recipe)
    {
        BuildingInventory inputInventory = GetInputInventory();

        if (recipe == null ||
            inputInventory == null ||
            recipe.inputs == null ||
            recipe.inputs.Count == 0)
            return false;

        for (int i = 0; i < recipe.inputs.Count; i++)
        {
            ItemAmount input = recipe.inputs[i];

            if (!TryGetItemAmountData(
                    input,
                    out ItemData _,
                    out ItemData itemType,
                    out int amount
                ))
                continue;

            if (!inputInventory.HasItem(itemType, amount))
                return false;
        }

        return true;
    }

    private bool CanStoreOutputs(RecipeData recipe)
    {
        BuildingInventory outputInventory = GetOutputInventory();

        if (recipe == null ||
            outputInventory == null ||
            recipe.outputs == null ||
            recipe.outputs.Count == 0)
            return false;

        Dictionary<ItemData, int> outputs =
            new Dictionary<ItemData, int>(ItemDataComparer.Instance);

        for (int i = 0; i < recipe.outputs.Count; i++)
        {
            ItemAmount output = recipe.outputs[i];

            if (!TryGetItemAmountData(
                    output,
                    out ItemData _,
                    out ItemData itemType,
                    out int amount
                ))
                continue;

            if (!outputs.ContainsKey(itemType))
                outputs[itemType] = 0;

            outputs[itemType] += amount;
        }

        if (viewType == MachineViewType.Constructor)
        {
            foreach (KeyValuePair<ItemData, int> output in outputs)
            {
                int maxStack = ItemDatabase.Instance != null
                    ? Mathf.Max(1, ItemDatabase.Instance.GetMaxStack(output.Key))
                    : 999;

                int currentAmount = outputInventory.GetItemCount(output.Key);

                if (currentAmount + output.Value > maxStack)
                    return false;
            }
        }

        return outputInventory.CanAddItems(outputs);
    }

    private void MovePlayerStackToMachine(ItemData itemType, int amount)
    {
        if (playerInventory == null || amount <= 0)
            return;

        BuildingInventory inputInventory = GetInputInventory();

        if (inputInventory == null)
            return;

        RecipeData recipeBeforeInput = GetCurrentRecipe();

        bool accepted =
            viewType == MachineViewType.Constructor
                ? constructorBuilding != null &&
                  constructorBuilding.CanAcceptInput(itemType)
                : viewType == MachineViewType.Smelter &&
                  smelterBuilding != null &&
                  smelterBuilding.CanAcceptInput(itemType);

        if (!accepted)
            return;

        RecipeData recipeAfterInput = GetCurrentRecipe();

        if (!AreEquivalentRecipes(recipeBeforeInput, recipeAfterInput))
        {
            BuildRecipeDropdown();
            BuildProductionSlots();
        }

        int remaining = inputInventory.AddItem(itemType, amount);
        int movedAmount = amount - remaining;

        if (movedAmount <= 0)
            return;

        if (!playerInventory.RemoveItem(itemType, movedAmount))
            inputInventory.RemoveItem(itemType, movedAmount);

        RefreshSlotAmounts();
    }

    private void MoveMachineItemToPlayer(
        BuildingInventory inventory,
        ItemData itemType
    )
    {
        if (inventory == null || playerInventory == null)
            return;

        int amount = inventory.GetItemCount(itemType);

        if (amount <= 0)
            return;

        if (!inventory.RemoveItem(itemType, amount))
            return;

        playerInventory.AddItem(itemType, amount);
        RefreshSlotAmounts();
    }

    private void CollectMinerToPlayer()
    {
        if (minerBuilding == null || playerInventory == null)
            return;

        minerBuilding.CollectTo(playerInventory);
        RefreshSlotAmounts();
    }

    private RecipeData GetCurrentRecipe()
    {
        if (viewType == MachineViewType.Constructor && constructorBuilding != null)
            return constructorBuilding.Recipe;

        if (viewType == MachineViewType.Smelter && smelterBuilding != null)
            return smelterBuilding.Recipe;

        return null;
    }

    private BuildingInventory GetInputInventory()
    {
        if (viewType == MachineViewType.Constructor && constructorBuilding != null)
            return constructorBuilding.InputInventory;

        if (viewType == MachineViewType.Smelter && smelterBuilding != null)
            return smelterBuilding.InputInventory;

        return null;
    }

    private BuildingInventory GetOutputInventory()
    {
        if (viewType == MachineViewType.Constructor && constructorBuilding != null)
            return constructorBuilding.OutputInventory;

        if (viewType == MachineViewType.Smelter && smelterBuilding != null)
            return smelterBuilding.OutputInventory;

        return null;
    }

    private void SubscribeMachineInventories()
    {
        UnsubscribeMachineInventories();

        BuildingInventory inputInventory = GetInputInventory();
        BuildingInventory outputInventory = GetOutputInventory();

        if (inputInventory != null)
            inputInventory.OnInventoryChanged += RefreshSlotAmounts;

        if (outputInventory != null && outputInventory != inputInventory)
            outputInventory.OnInventoryChanged += RefreshSlotAmounts;
    }

    private void UnsubscribeMachineInventories()
    {
        BuildingInventory inputInventory = GetInputInventory();
        BuildingInventory outputInventory = GetOutputInventory();

        if (inputInventory != null)
            inputInventory.OnInventoryChanged -= RefreshSlotAmounts;

        if (outputInventory != null && outputInventory != inputInventory)
            outputInventory.OnInventoryChanged -= RefreshSlotAmounts;
    }

    private static bool TryGetItemAmountData(
        ItemAmount itemAmount,
        out ItemData itemData,
        out ItemData itemType,
        out int amount
    )
    {
        itemData = null;
        itemType = default;
        amount = 0;

        if (itemAmount == null ||
            itemAmount.item == null ||
            itemAmount.amount <= 0)
            return false;

        itemData = itemAmount.item;
        itemType = itemAmount.item;
        amount = itemAmount.amount;
        return true;
    }

    private static void GetPrimaryOutput(
        RecipeData recipe,
        out ItemData itemData,
        out int amount
    )
    {
        itemData = null;
        amount = 0;

        if (recipe == null || recipe.outputs == null)
            return;

        for (int i = 0; i < recipe.outputs.Count; i++)
        {
            ItemAmount output = recipe.outputs[i];

            if (output == null ||
                output.item == null ||
                output.amount <= 0)
                continue;

            itemData = output.item;
            amount = output.amount;
            return;
        }
    }

    private void OnDisable()
    {
        if (GameUIState.IsOwnedBy(this))
            Close();
    }
}

