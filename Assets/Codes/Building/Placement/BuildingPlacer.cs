using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

public partial class BuildingPlacer : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Grid grid;
    [SerializeField] private Tilemap groundTilemap;
    [SerializeField] private Transform buildingParent;
    [SerializeField] private PlayerInventory playerInventory;
    [SerializeField] private ResourceMap resourceMap;

    [Header("Building Recipes")]
    [SerializeField] private List<BuildingData> buildingRecipes = new List<BuildingData>();

    [Header("Placement Rules")]
    [SerializeField] private bool requireGroundTile = false;

    [Header("Dismantle")]
    [SerializeField, Range(0f, 1f)] private float dismantleRefundRate = 1f;

    [Header("Dismantle Hover")]
    [SerializeField] private Color dismantleHoverColor = new Color(1f, 0.75f, 0.25f, 0.75f);

    [Header("Ghost")]
    [SerializeField] private Color validGhostColor = new Color(0.1f, 0.55f, 1f, 0.5f);
    [SerializeField] private Color invalidGhostColor = new Color(1f, 0.15f, 0.15f, 0.5f);

    [Header("Placed Building Collision")]
    [SerializeField] private bool enablePlacedBuildingCollision = true;
    [SerializeField] private bool addColliderIfMissing = true;
    [SerializeField] private Vector2 defaultBuildingColliderSize = new Vector2(2f, 1f);
    [SerializeField] private Vector2 defaultBuildingColliderOffset = Vector2.zero;

    [Header("Hub Part Collision")]
    [Tooltip("작업대·상자·로봇 좌석에 Collider2D가 없을 때 자동 생성할 크기야.")]
    [SerializeField] private Vector2 defaultHubPartColliderSize = new Vector2(0.9f, 0.9f);
    [SerializeField] private Vector2 defaultHubPartColliderOffset = Vector2.zero;

    [Header("Mode UI")]
    [SerializeField] private ModeBorderUI modeBorderUI;
    [SerializeField] private BuildingCostUI buildingCostUI;

    private readonly Dictionary<Vector3Int, BuildingInstance> placedBuildings = new Dictionary<Vector3Int, BuildingInstance>();

    // 허브는 전체 공정에 하나만 존재할 수 있어.
    private BuildingInstance placedHubInstance;

    private bool isBuildMode = false;
    private bool developerBuildMode;
    private bool isDismantleMode = false;

    private int selectedRecipeIndex = -1;
    private int placementRotationIndex = 0;
    private PipeShape placementPipeShape = PipeShape.Linear;
    private GameObject ghostObject;
    private PowerConnectionController powerConnectionController;
    private InventoryUI ordinaryInventoryUI;

    private Vector3Int currentAnchorCell;
    private List<Vector3Int> currentFootprint = new List<Vector3Int>();
    private bool currentPlacementValid = false;
    private int currentPlacementRotationIndex;
    private PipeShape currentPlacementPipeShape;

    private BuildingInstance hoveredDismantleBuilding;
    private readonly Dictionary<SpriteRenderer, Color> hoveredOriginalColors = new Dictionary<SpriteRenderer, Color>();

    private struct ConveyorPathData
    {
        public Direction inputMoveDirection;
        public Direction outputDirection;
        public ConveyorVisualKind visualKind;
        public ConveyorTurnDirection turnDirection;

        public ConveyorPathData(
            Direction inputMoveDirection,
            Direction outputDirection,
            ConveyorVisualKind visualKind,
            ConveyorTurnDirection turnDirection
        )
        {
            this.inputMoveDirection = inputMoveDirection;
            this.outputDirection = outputDirection;
            this.visualKind = visualKind;
            this.turnDirection = turnDirection;
        }
    }

    public IReadOnlyList<BuildingData> AvailableBuildings => buildingRecipes;
    public bool IsBuildMode => isBuildMode || IsLadderPlacement;
    public bool IsDismantleMode => isDismantleMode;
    public bool BlocksPlayerInteraction => IsBuildMode || isDismantleMode;

    private void Awake()
    {
        LoadCompiledBuildings();
        ResolveModeControllers();
    }

    private void ResolveModeControllers()
    {
        if (modeBorderUI == null)
            modeBorderUI = FindFirstObjectByType<ModeBorderUI>(FindObjectsInactive.Include);

        if (powerConnectionController == null)
            powerConnectionController = FindFirstObjectByType<PowerConnectionController>();

        if (ordinaryInventoryUI == null)
            ordinaryInventoryUI = FindFirstObjectByType<InventoryUI>(FindObjectsInactive.Include);
    }

    private void EndPowerConnectionMode()
    {
        ResolveModeControllers();

        if (powerConnectionController != null && powerConnectionController.IsConnectionMode)
            powerConnectionController.EndConnectionMode();
    }

    private void LoadCompiledBuildings()
    {
        BuildingCatalog catalog = Resources.Load<BuildingCatalog>("MOTE/BuildingCatalog");

        if (catalog == null || catalog.Buildings == null || catalog.Buildings.Count == 0)
        {
            return;
        }

        buildingRecipes = new List<BuildingData>();

        for (int i = 0; i < catalog.Buildings.Count; i++)
        {
            BuildingData building = catalog.Buildings[i];

            if (building != null)
            {
                buildingRecipes.Add(building);
            }
        }
    }

    public void StartBuildMode(BuildingData building)
    {
        if (IsLadderRecipe(building))
        {
            StartLadderMode(building);
            return;
        }
        if (WorldLayerController.IsSurface) return;
        if (building == null)
        {
            return;
        }

        if (!ResearchProgression.IsBuildingUnlocked(building))
        {
            Debug.Log(
                $"아직 해금되지 않은 건물이야: {building.DisplayName}"
            );
            return;
        }

        int recipeIndex = buildingRecipes.IndexOf(building);

        if (recipeIndex < 0)
        {
            buildingRecipes.Add(building);
            recipeIndex = buildingRecipes.Count - 1;
        }

        StartBuildMode(recipeIndex);
    }

    public void CancelCurrentMode()
    {
        CancelLadderPlacement();
        EndFluidMode();
        if (isBuildMode)
        {
            CancelBuildMode();
        }

        EndPowerConnectionMode();

        if (isDismantleMode)
        {
            CancelDismantleMode();
        }
    }

    public bool IsCellOccupied(Vector3Int cellPosition)
    {
        return placedBuildings.ContainsKey(cellPosition) || ladderReservedCells.Contains(cellPosition);
    }

    private void Update()
    {
        if (WorldLayerController.Instance != null && !WorldLayerController.IsReady) return;
        if (WorldLayerController.IsSurface)
        {
            UpdateLadderPlacement();
            return;
        }
        if (GameUIState.IsModalOpen)
        {
            CancelDragGestures();
            return;
        }

        if (HandleFluidModeHotkeys()) return;

        ControlWater();
        HandleModeHotkeys();

        if (isBuildMode)
        {
            HandleBuildMode();
        }
        else if (isDismantleMode)
        {
            HandleDismantleMode();
        }
    }

    private ConveyorPathData CalculateConveyorPathData(Vector3Int cell, Direction outputDirection)
    {
        ConveyorPathData straightFallback = new ConveyorPathData(
            outputDirection,
            outputDirection,
            ConveyorVisualKind.Straight,
            ConveyorTurnDirection.None
        );

        if (TryGetForcedInputMoveDirectionFromOutputBuildings(cell, out Direction forcedInputMoveDirection))
        {
            return CreateConveyorPathData(forcedInputMoveDirection, outputDirection);
        }

        bool hasCornerCandidate = false;
        ConveyorPathData cornerCandidate = straightFallback;

        Direction[] incomingDirections =
        {
            Direction.Up,
            Direction.Right,
            Direction.Down,
            Direction.Left
        };

        for (int i = 0; i < incomingDirections.Length; i++)
        {
            Direction incomingMoveDirection = incomingDirections[i];

            // incomingMoveDirection은 아이템이 이 칸으로 들어올 때 움직이는 방향임.
            // 예: 위에서 내려오는 입력이면 Direction.Down.
            Vector3Int incomingCell = cell - DirectionUtility.ToVector3Int(incomingMoveDirection);

            if (!TryGetConveyorAtCell(incomingCell, out ConveyorBuilding incomingConveyor))
            {
                continue;
            }

            // 그 이웃 컨베이어가 실제로 이 칸을 향해 출력하고 있어야 입력 후보가 됨.
            if (incomingConveyor.OutputDirection != incomingMoveDirection)
            {
                continue;
            }

            // 1순위: 직선 연결
            // 예: 왼쪽에서 들어와 오른쪽으로 나감
            if (incomingMoveDirection == outputDirection)
            {
                return new ConveyorPathData(
                    outputDirection,
                    outputDirection,
                    ConveyorVisualKind.Straight,
                    ConveyorTurnDirection.None
                );
            }

            // 2순위: 코너 연결
            // 예: 위에서 내려와 오른쪽으로 나감
            if (DirectionUtility.IsPerpendicular(incomingMoveDirection, outputDirection))
            {
                if (!hasCornerCandidate)
                {
                    hasCornerCandidate = true;

                    cornerCandidate = new ConveyorPathData(
                        incomingMoveDirection,
                        outputDirection,
                        ConveyorVisualKind.Corner,
                        DirectionUtility.GetTurnDirection(incomingMoveDirection, outputDirection)
                    );
                }
            }
        }

        if (hasCornerCandidate)
        {
            return cornerCandidate;
        }

        return straightFallback;
    }

    private ConveyorPathData CreateConveyorPathData(Direction inputMoveDirection, Direction outputDirection)
    {
        if (outputDirection == DirectionUtility.Opposite(inputMoveDirection))
        {
            // U턴은 아직 지원하지 않으니까 입력 방향 그대로 직선 처리함.
            outputDirection = inputMoveDirection;
        }

        if (inputMoveDirection == outputDirection)
        {
            return new ConveyorPathData(
                inputMoveDirection,
                outputDirection,
                ConveyorVisualKind.Straight,
                ConveyorTurnDirection.None
            );
        }

        if (DirectionUtility.IsPerpendicular(inputMoveDirection, outputDirection))
        {
            return new ConveyorPathData(
                inputMoveDirection,
                outputDirection,
                ConveyorVisualKind.Corner,
                DirectionUtility.GetTurnDirection(inputMoveDirection, outputDirection)
            );
        }

        return new ConveyorPathData(
            outputDirection,
            outputDirection,
            ConveyorVisualKind.Straight,
            ConveyorTurnDirection.None
        );
    }

    private bool HasItemMachineOutput(Vector3Int sourceCell, Vector3Int targetCell, Direction movement)
    {
        if (!placedBuildings.TryGetValue(sourceCell, out var instance) || instance == null)
            return false;

        foreach (var behaviour in instance.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (!(behaviour is IOutputPortProvider provider)) continue;
            foreach (var port in provider.GetOutputPorts())
                if (port.Cell == sourceCell && port.TargetCell == targetCell && port.Direction == movement)
                    return true;
        }
        return false;
    }

    private bool TryGetForcedInputMoveDirectionFromOutputBuildings(
        Vector3Int conveyorCell,
        out Direction forcedInputMoveDirection)
    {
        foreach (var direction in DirectionUtility.AllDirections)
        {
            var sourceCell = conveyorCell - DirectionUtility.ToVector3Int(direction);
            if (!HasItemMachineOutput(sourceCell, conveyorCell, direction)) continue;
            forcedInputMoveDirection = direction;
            return true;
        }
        forcedInputMoveDirection = Direction.Right;
        return false;
    }

    // Geometry only: a full inventory or a temporarily stopped machine is still a valid port.
    // LogisticsRegistry maps the actual input cell, not the whole building footprint.
    private bool HasItemMachineInput(Vector3Int targetCell, Direction movement)
    {
        if (!LogisticsRegistry.TryGetReceiver(targetCell, out var receiver)) return false;
        if (receiver is SmelterBuilding smelter) return smelter.OutputDirection == movement;
        if (receiver is ConstructorBuilding constructor) return constructor.InputMoveDirection == movement;
        if (receiver is StorageInputReceiver storage) return storage.InputMoveDirection == movement;
        if (receiver is MergerBuilding merger) return movement != DirectionUtility.Opposite(merger.OutputDirection);
        if (receiver is SplitterBuilding splitter) return splitter.MainOutputDirection == movement;
        if (receiver is FluidMachine machine) return machine.CanReceiveCoalFrom(movement);
        return false;
    }

    private Direction ResolveConveyorPlacementOutput(Vector3Int cell, Direction preferred, Direction? incoming = null)
    {
        if (!incoming.HasValue && TryGetForcedInputMoveDirectionFromOutputBuildings(cell, out var forced))
            incoming = forced;

        bool Accepts(Direction direction)
        {
            if (incoming.HasValue && direction == DirectionUtility.Opposite(incoming.Value)) return false;
            return HasItemMachineInput(cell + DirectionUtility.ToVector3Int(direction), direction);
        }

        if (Accepts(preferred)) return preferred;
        foreach (var direction in DirectionUtility.AllDirections)
            if (Accepts(direction)) return direction;
        return preferred;
    }

    private bool HasLogisticsBuildingAtCell(Vector3Int cell)
    {
        if (!placedBuildings.TryGetValue(cell, out BuildingInstance buildingInstance))
        {
            return false;
        }

        if (buildingInstance == null)
        {
            return false;
        }

        if (buildingInstance.GetComponent<ConveyorBuilding>() != null)
        {
            return true;
        }

        if (buildingInstance.GetComponent<MergerBuilding>() != null)
        {
            return true;
        }

        if (buildingInstance.GetComponent<SplitterBuilding>() != null)
        {
            return true;
        }

        return false;
    }

    private bool TryGetConveyorAtCell(Vector3Int cell, out ConveyorBuilding conveyor)
    {
        conveyor = null;

        if (!placedBuildings.TryGetValue(cell, out BuildingInstance buildingInstance))
        {
            return false;
        }

        if (buildingInstance == null)
        {
            return false;
        }

        conveyor = buildingInstance.GetComponent<ConveyorBuilding>();

        return conveyor != null;
    }

    private bool TryGetDirectionFromCellToCell(Vector3Int fromCell, Vector3Int toCell, out Direction direction)
    {
        Vector3Int offset = toCell - fromCell;

        if (offset == Vector3Int.up)
        {
            direction = Direction.Up;
            return true;
        }

        if (offset == Vector3Int.right)
        {
            direction = Direction.Right;
            return true;
        }

        if (offset == Vector3Int.down)
        {
            direction = Direction.Down;
            return true;
        }

        if (offset == Vector3Int.left)
        {
            direction = Direction.Left;
            return true;
        }

        direction = Direction.Right;
        return false;
    }

    private void RefreshConveyorsAround(Vector3Int centerCell)
    {
        // 방금 설치한 컨베이어는 무조건 재판정
        RefreshConveyorAt(centerCell, true);

        Direction[] directions =
        {
            Direction.Up,
            Direction.Right,
            Direction.Down,
            Direction.Left
        };

        for (int i = 0; i < directions.Length; i++)
        {
            Vector3Int neighborCell = centerCell + DirectionUtility.ToVector3Int(directions[i]);

            // 주변 컨베이어는 자기 OutputDirection은 유지한 채,
            // 새로 생긴 입력 후보를 반영해서 다시 판정함
            RefreshConveyorAt(neighborCell, false);
        }
    }

    private void RefreshConveyorAt(Vector3Int cell, bool forceRefresh)
    {
        if (!TryGetConveyorAtCell(cell, out ConveyorBuilding conveyorBuilding))
        {
            return;
        }

        // 주변 컨베이어는 이미 코너면 건드리지 않음
        if (!forceRefresh && conveyorBuilding.VisualKind == ConveyorVisualKind.Corner)
        {
            return;
        }

        // 핵심:
        // 주변 컨베이어의 출력 방향은 바꾸지 않음.
        // 기존 OutputDirection을 유지한 채 입력 방향만 다시 계산함.
        Direction outputDirection = conveyorBuilding.OutputDirection;

        ConveyorPathData pathData = CalculateConveyorPathData(cell, outputDirection);

        conveyorBuilding.InitializePath(
            cell,
            pathData.inputMoveDirection,
            pathData.outputDirection,
            pathData.visualKind,
            pathData.turnDirection
        );

        ConveyorTransport conveyorTransport = conveyorBuilding.GetComponent<ConveyorTransport>();

        if (conveyorTransport != null)
        {
            conveyorTransport.SetPath(
                pathData.inputMoveDirection,
                pathData.outputDirection,
                pathData.visualKind
            );
        }
    }

    private void HandleModeHotkeys()
    {
        if (Input.GetKeyDown(KeyCode.Alpha1)) TryStartQuickSlot(1);
        if (Input.GetKeyDown(KeyCode.Alpha2)) TryStartQuickSlot(2);
        if (Input.GetKeyDown(KeyCode.Alpha3)) TryStartQuickSlot(3);
        if (Input.GetKeyDown(KeyCode.Alpha4)) TryStartQuickSlot(4);
        if (Input.GetKeyDown(KeyCode.Alpha5)) TryStartQuickSlot(5);
        if (Input.GetKeyDown(KeyCode.Alpha6)) TryStartQuickSlot(6);
        if (Input.GetKeyDown(KeyCode.Alpha7)) TryStartQuickSlot(7);
        if (Input.GetKeyDown(KeyCode.Alpha8)) TryStartQuickSlot(8);

        if (Input.GetKeyDown(KeyCode.F))
        {
            ToggleDismantleMode();
        }
    }

    private void TryStartQuickSlot(int quickSlot)
    {
        for (int i = 0; i < buildingRecipes.Count; i++)
        {
            BuildingData building = buildingRecipes[i];

            if (building != null && building.QuickSlot == quickSlot)
            {
                if (isBuildMode && selectedRecipeIndex == i)
                {
                    CancelBuildMode();
                }
                else
                {
                    StartBuildMode(i);
                }

                return;
            }
        }
    }

    private void ToggleDismantleMode()
    {
        if (isDismantleMode)
        {
            CancelDismantleMode();
            return;
        }

        StartDismantleMode();
    }

#if UNITY_EDITOR
    public bool StartDeveloperBuildMode(BuildingData building)
    {
        if (!Application.isPlaying || building == null)
            return false;

        int index = buildingRecipes.IndexOf(building);
        return index >= 0 && StartBuildMode(index, true);
    }
#endif

    private bool StartBuildMode(int recipeIndex, bool developer = false)
    {
        if (WorldLayerController.IsSurface) return false;
        if (!HasRequiredReferences())
        {
            return false;
        }

        if (!IsValidRecipeIndex(recipeIndex))
        {
            Debug.LogWarning("유효하지 않은 건물 레시피 번호야: " + recipeIndex);
            return false;
        }

        BuildingData recipe = buildingRecipes[recipeIndex];

        if (!developer && !ResearchProgression.IsBuildingUnlocked(recipe))
        {
            Debug.Log(
                $"아직 해금되지 않은 건물이야: {recipe.DisplayName}"
            );
            return false;
        }

        if (recipe.Prefab == null)
        {
            Debug.LogWarning("건물 프리팹이 연결되어 있지 않아: " + recipe.DisplayName);
            return false;
        }

        if (recipe.RequireResourceOnAnchor && resourceMap == null)
        {
            Debug.LogWarning("이 건물은 자원 노드가 필요한데 ResourceMap이 연결되어 있지 않아.");
            return false;
        }

        if (IsHubRecipe(recipe) && HasPlacedHub())
        {
            Debug.Log("허브는 전체 공정에 하나만 설치할 수 있어. 기존 허브를 해체한 뒤 다시 설치해.");
            AudioManager.Play(SoundType.BuildFail);
            return false;
        }

        EndFluidMode();
        EndPowerConnectionMode();

        if (isDismantleMode)
        {
            CancelDismantleMode();
        }

        ClearGhost();

        developerBuildMode = developer;
        isBuildMode = true;
        isDismantleMode = false;
        selectedRecipeIndex = recipeIndex;
        placementRotationIndex = 0;
        placementPipeShape = PipeShape.Linear;

        ghostObject = Instantiate(recipe.Prefab);
        ghostObject.name = recipe.DisplayName + " Ghost";

        DisableGhostGameplayComponents(ghostObject);
        SetupGhostVisuals(ghostObject, invalidGhostColor);

        UpdateGhost();
        UpdateModeUI();

        if (buildingCostUI != null)
        {
            if (developerBuildMode) buildingCostUI.Hide();
            else buildingCostUI.ShowBuildCost(recipe);
        }

        Debug.Log("설치 모드 시작: " + recipe.DisplayName);
        return true;
    }

    private void StartDismantleMode()
    {
        if (WorldLayerController.IsSurface) return;
        EndFluidMode();
        EndPowerConnectionMode();

        if (isBuildMode)
        {
            CancelBuildMode();
        }

        isDismantleMode = true;

        if (buildingCostUI != null)
        {
            buildingCostUI.Hide();
        }

        UpdateModeUI();

        Debug.Log("해체 모드 시작");
    }

    private void CancelBuildMode()
    {
        ClearGhost();

        isBuildMode = false;
        developerBuildMode = false;
        selectedRecipeIndex = -1;

        if (buildingCostUI != null)
        {
            buildingCostUI.Hide();
        }

        UpdateModeUI();

        Debug.Log("설치 모드 취소");
    }

    private void CancelDismantleMode()
    {
        ResetDismantleDrag();
        ClearDismantleHover();

        isDismantleMode = false;

        if (buildingCostUI != null)
        {
            buildingCostUI.Hide();
        }

        UpdateModeUI();

        Debug.Log("해체 모드 취소");
    }

    private void UpdateModeUI()
    {
        ResolveModeControllers();

        if (modeBorderUI == null)
        {
            return;
        }

        if (IsBuildMode)
        {
            modeBorderUI.SetMode(ModeBorderUI.Mode.Build);
        }
        else if (isDismantleMode)
        {
            modeBorderUI.SetMode(ModeBorderUI.Mode.Dismantle);
        }
        else if (isFluidMode)
        {
            modeBorderUI.SetMode(ModeBorderUI.Mode.Fluid);
        }
        else
        {
            modeBorderUI.SetMode(ModeBorderUI.Mode.None);
        }
    }

    private void HandleBuildMode()
    {
        BuildingData recipe = GetSelectedRecipe();

        if (Input.GetMouseButtonDown(1))
        {
            CancelBuildMode();
            return;
        }

        // R/T still configure a single tile. A drag derives its own shapes.
        if (placementDragActive)
        {
            HandlePlacementDrag(recipe);
            return;
        }

        if (Input.GetKeyDown(KeyCode.T) && IsPipeRecipe(recipe))
        {
            placementPipeShape = (PipeShape)(((int)placementPipeShape + 1) % 4);
        }

        // 허브는 방향이 고정되어 있어서 R 입력을 무시해.
        if (Input.GetKeyDown(KeyCode.R) && recipe != null && recipe.AllowRotation && !IsHubRecipe(recipe))
        {
            RotatePlacementClockwise();
        }

        UpdateGhost();

        if (Input.GetMouseButtonDown(0))
        {
            if (SupportsPlacementDrag(recipe))
                BeginPlacementDrag();
            else
                TryConfirmBuildingPlacement();
        }
    }

    private void HandleDismantleMode()
    {
        if (Input.GetMouseButtonDown(1))
        {
            CancelDismantleMode();
            return;
        }

        if (dismantleDragActive)
        {
            HandleDismantleDrag();
            return;
        }

        UpdateDismantleHover();

        if (Input.GetMouseButtonDown(0))
        {
            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
                BeginDismantleDrag();
            else
                TryDismantleBuilding();
        }
    }

    private void RotatePlacementClockwise()
    {
        // Unity 2D에서 Z +90은 반시계 방향이라,
        // 시계 방향 회전을 위해 -90도에 해당하는 +3을 사용해.
        placementRotationIndex = (placementRotationIndex + 3) % 4;

        UpdateGhost();
    }

    private void UpdateGhost()
    {
        if (ghostObject == null)
        {
            return;
        }

        BuildingData recipe = GetSelectedRecipe();

        if (recipe == null)
        {
            return;
        }

        int appliedRotationIndex = IsHubRecipe(recipe)
            ? 0
            : placementRotationIndex;

        currentAnchorCell = GetMouseCellPosition();
        currentPlacementPipeShape = placementPipeShape;
        if (IsPipeRecipe(recipe))
            ResolvePipeForMachinePorts(currentAnchorCell, 0, ref currentPlacementPipeShape, ref appliedRotationIndex);
        else if (IsConveyorRecipe(recipe))
            appliedRotationIndex = DragRotation(ResolveConveyorPlacementOutput(
                currentAnchorCell, GetDirectionFromRotationIndex(appliedRotationIndex)));
        else if (IsValveRecipe(recipe))
            ResolveValveReplacementRotation(recipe, currentAnchorCell, ref appliedRotationIndex);

        currentPlacementRotationIndex = appliedRotationIndex;
        currentFootprint = GetBuildingFootprint(
            currentAnchorCell,
            recipe.FootprintSize,
            appliedRotationIndex
        );

        Vector3 centerPosition = GetFootprintCenterWorld(currentFootprint);

        ghostObject.transform.position = centerPosition;

        if (IsConveyorRecipe(recipe))
        {
            // 컨베이어는 루트 오브젝트를 돌리지 않고,
            // ConveyorVisual / ConveyorTransport 쪽에서 방향과 코너를 처리함.
            ghostObject.transform.rotation = Quaternion.identity;
        }
        else
        {
            ghostObject.transform.rotation = Quaternion.Euler(
                0f,
                0f,
                appliedRotationIndex * 90f
            );
        }

        ApplyGhostDirectionIfNeeded(ghostObject, appliedRotationIndex);
        if (ghostObject.TryGetComponent<PipeBuilding>(out var pipe))
        {
            pipe.ApplyShape(currentPlacementPipeShape, appliedRotationIndex);
            pipe.SetConnections(PipeTopology.GetConnectionMask(currentAnchorCell, pipe.PortMask, GetPipePortsAt));
        }

        currentPlacementValid = CanPlaceBuildingAt(
            recipe,
            currentAnchorCell,
            currentFootprint,
            false,
            currentPlacementRotationIndex,
            currentPlacementPipeShape
        );

        if (currentPlacementValid)
        {
            SetGhostColor(validGhostColor);
        }
        else
        {
            SetGhostColor(invalidGhostColor);
        }
    }

    private bool IsConveyorRecipe(BuildingData recipe)
    {
        if (recipe == null)
        {
            return false;
        }

        if (recipe.Prefab == null)
        {
            return false;
        }

        return recipe.Prefab.GetComponent<ConveyorBuilding>() != null ||
            recipe.Prefab.GetComponent<ConveyorTransport>() != null;
    }

    private bool IsHubRecipe(BuildingData recipe)
    {
        if (recipe == null || recipe.Prefab == null)
        {
            return false;
        }

        return recipe.Prefab.GetComponentInChildren<HubBuilding>(true) != null;
    }

    private bool HasPlacedHub()
    {
        if (placedHubInstance != null)
        {
            return true;
        }

        if (buildingParent == null)
        {
            return false;
        }

        HubBuilding existingHub =
            buildingParent.GetComponentInChildren<HubBuilding>(true);

        if (existingHub == null)
        {
            return false;
        }

        placedHubInstance = existingHub.GetComponent<BuildingInstance>();
        return placedHubInstance != null;
    }

    private void TryConfirmBuildingPlacement()
    {
        if (!isBuildMode)
        {
            return;
        }

        BuildingData recipe = GetSelectedRecipe();

        if (recipe == null)
        {
            return;
        }

        UpdateGhost();

        if (!currentPlacementValid)
        {
            CanPlaceBuildingAt(recipe, currentAnchorCell, currentFootprint, true,
                currentPlacementRotationIndex, currentPlacementPipeShape);
            AudioManager.Play(SoundType.BuildFail);
            return;
        }

        if (!TryPayBuildingCost(recipe))
        {
            Debug.Log("설치 비용이 부족해.");
            AudioManager.Play(SoundType.BuildFail);
            return;
        }

        // Replacing a pipe with a valve uses normal construction/refund
        // accounting, but transfers the old water queue instead of dumping it.
        WaterNode preservedWater = null;
        if (TryGetValveReplacement(recipe, currentAnchorCell, out var replacedPipe, out _, out var oldNode))
        {
            preservedWater = oldNode;
            if (!DismantleBuilding(replacedPipe))
            {
                if (!developerBuildMode) playerInventory.AddItems(recipe.Costs);
                AudioManager.Play(SoundType.BuildFail);
                return;
            }
            // Destroy is deferred until the end of the frame; hide the old pipe immediately.
            if (replacedPipe != null) replacedPipe.gameObject.SetActive(false);
        }

        PlaceBuilding(
            recipe,
            currentAnchorCell,
            currentFootprint,
            currentPlacementRotationIndex,
            currentPlacementPipeShape
        );

        if (preservedWater != null && waterNodes.TryGetValue(currentAnchorCell, out var installedValve))
        {
            // Both a pipe and a valve hold two half-liter packets.
            foreach (var packet in preservedWater.packets)
                if (installedValve.Space > 0) installedValve.packets.Enqueue(packet);
            installedValve.send = preservedWater.send;
            installedValve.receive = preservedWater.receive;
        }

        AudioManager.Play(SoundType.BuildPlace);

        UpdateGhost();

        if (buildingCostUI != null)
        {
            if (developerBuildMode) buildingCostUI.Hide();
            else buildingCostUI.ShowBuildCost(recipe);
        }
    }

    private bool CanPlaceBuildingAt(BuildingData recipe, Vector3Int anchorCell, List<Vector3Int> footprintCells,
        bool showLog, int rotationIndex, PipeShape pipeShape, bool validateWaterTopology = true, bool checkCost = true)
    {
        if (WorldLayerController.IsSurface) return false;
        if (recipe == null)
        {
            return false;
        }

        if (IsHubRecipe(recipe) && HasPlacedHub())
        {
            if (showLog)
            {
                Debug.Log("허브는 전체 공정에 하나만 설치할 수 있어.");
            }

            return false;
        }

        if (playerInventory == null)
        {
            if (showLog)
            {
                Debug.LogWarning("PlayerInventory가 연결되어 있지 않아.");
            }

            return false;
        }

        if (recipe.RequireResourceOnAnchor)
        {
            if (resourceMap == null)
            {
                if (showLog)
                {
                    Debug.LogWarning("ResourceMap이 연결되어 있지 않아.");
                }

                return false;
            }

            if (!resourceMap.HasAnyResource(anchorCell))
            {
                if (showLog)
                {
                    Debug.Log("마우스가 올라간 칸에 자원 노드가 있어야 설치할 수 있어.");
                }

                return false;
            }
        }

        if (checkCost && !developerBuildMode && !playerInventory.HasItems(recipe.Costs))
        {
            if (showLog)
            {
                Debug.Log("설치 비용이 부족해: " + recipe.DisplayName);
            }

            return false;
        }

        if (requireGroundTile && groundTilemap == null)
        {
            if (showLog)
            {
                Debug.LogWarning("바닥 타일 검사가 켜져 있는데 Ground Tilemap이 연결되어 있지 않아.");
            }

            return false;
        }

        for (int i = 0; i < footprintCells.Count; i++)
        {
            Vector3Int cell = footprintCells[i];

            if (ladderReservedCells.Contains(cell))
            {
                if (showLog) Debug.Log("사다리 출입구를 막을 수 없어.");
                return false;
            }

            if (placedBuildings.ContainsKey(cell))
            {
                // Only a single-cell valve may replace a registered pipe.
                if (cell != anchorCell || footprintCells.Count != 1 ||
                    !TryGetValveReplacement(recipe, cell, out _, out _, out var oldNode))
                {
                    if (showLog) Debug.Log("설치 범위에 이미 건물이 있어.");
                    return false;
                }
                int valvePorts = PipeTopology.GetPortMask(PipeShape.Linear, rotationIndex);
                if ((ConnectedWaterMask(oldNode) & ~valvePorts) != 0)
                {
                    if (showLog) Debug.Log("현재 연결을 유지할 수 없는 파이프에는 밸브를 설치할 수 없어.");
                    return false;
                }
            }

            if (requireGroundTile && !groundTilemap.HasTile(cell))
            {
                if (showLog)
                {
                    Debug.Log("설치 범위에 바닥 타일이 없는 칸이 있어.");
                }

                return false;
            }
        }

        if (InvalidWaterPlacement(recipe, anchorCell, footprintCells, rotationIndex, pipeShape, validateWaterTopology))
        {
            if (showLog) Debug.Log("수면 위치나 배관 순환 연결을 확인해.");
            return false;
        }

        return true;
    }

    private static bool IsPipeRecipe(BuildingData recipe)
    {
        return recipe != null && recipe.Prefab != null &&
            recipe.Prefab.GetComponent<PipeBuilding>() != null;
    }

    private int GetPipePortsAt(Vector3Int cell)
    {
        if (placedBuildings.TryGetValue(cell, out var instance) && instance != null &&
            instance.TryGetComponent<PipeBuilding>(out var pipe))
            return pipe.PortMask;

        int mask = 0;
        for (int i = 0; i < 4; i++)
            if (sockets.ContainsKey((cell, PipeTopology.Directions[i]))) mask |= 1 << i;
        return mask;
    }

    private void RefreshPipesAround(Vector3Int cell)
    {
        RefreshPipe(cell);
        foreach (Vector3Int direction in PipeTopology.Directions)
            RefreshPipe(cell + direction);
    }

    private void RefreshPipe(Vector3Int cell)
    {
        if (placedBuildings.TryGetValue(cell, out var instance) && instance != null &&
            instance.TryGetComponent<PipeBuilding>(out var pipe))
            pipe.SetConnections(PipeTopology.GetConnectionMask(cell, pipe.PortMask, GetPipePortsAt));
    }

    private bool TryPayBuildingCost(BuildingData recipe)
    {
        return developerBuildMode || playerInventory.TryRemoveItems(recipe.Costs);
    }

    private List<Vector3Int> GetBuildingFootprint(Vector3Int anchorCell, Vector2Int footprintSize, int rotationIndex)
    {
        List<Vector3Int> cells = new List<Vector3Int>();

        int width = Mathf.Max(1, footprintSize.x);
        int height = Mathf.Max(1, footprintSize.y);

        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                Vector3Int localOffset = new Vector3Int(x, y, 0);
                Vector3Int rotatedOffset = RotateCellOffset(localOffset, rotationIndex);

                cells.Add(anchorCell + rotatedOffset);
            }
        }

        return cells;
    }

    private Vector3Int RotateCellOffset(Vector3Int offset, int rotationIndex)
    {
        int normalizedRotation = rotationIndex % 4;

        if (normalizedRotation < 0)
        {
            normalizedRotation += 4;
        }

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

    private Vector3 GetFootprintCenterWorld(List<Vector3Int> footprintCells)
    {
        Vector3 totalPosition = Vector3.zero;

        for (int i = 0; i < footprintCells.Count; i++)
        {
            totalPosition += grid.GetCellCenterWorld(footprintCells[i]);
        }

        Vector3 centerPosition = totalPosition / footprintCells.Count;
        centerPosition.z = 0f;

        return centerPosition;
    }

    private void PlaceBuilding(
        BuildingData recipe,
        Vector3Int anchorCell,
        List<Vector3Int> footprintCells,
        int rotationIndex,
        PipeShape pipeShape,
        bool logPlacement = true
    )
    {
        int appliedRotationIndex = IsHubRecipe(recipe)
            ? 0
            : rotationIndex;

        Vector3 placePosition = GetFootprintCenterWorld(footprintCells);

        Quaternion rotation = IsConveyorRecipe(recipe) || IsHubRecipe(recipe)
            ? Quaternion.identity
            : Quaternion.Euler(0f, 0f, appliedRotationIndex * 90f);

        GameObject building = Instantiate(recipe.Prefab, placePosition, rotation, buildingParent);
        building.name = recipe.DisplayName + " " + anchorCell;

        SetupPlacedBuildingCollision(building, recipe.FootprintSize);

        SetupMinerIfNeeded(building, anchorCell, footprintCells, appliedRotationIndex);
        SetupConveyorIfNeeded(building, anchorCell, appliedRotationIndex);
        SetupMergerAndSplitterIfNeeded(building, anchorCell, appliedRotationIndex);
        SetupSmelterIfNeeded(building, anchorCell, footprintCells, appliedRotationIndex);
        SetupConstructorIfNeeded(building, anchorCell, footprintCells, appliedRotationIndex);

        BuildingInstance buildingInstance = building.GetComponent<BuildingInstance>();

        if (buildingInstance == null)
        {
            buildingInstance = building.AddComponent<BuildingInstance>();
        }

        buildingInstance.Initialize(
            anchorCell,
            new List<Vector3Int>(footprintCells),
            recipe,
            appliedRotationIndex,
            !developerBuildMode
        );

        SetupProductionInteractionIfNeeded(building);

        for (int i = 0; i < footprintCells.Count; i++)
        {
            placedBuildings.Add(footprintCells[i], buildingInstance);
        }

        if (IsHubRecipe(recipe))
        {
            placedHubInstance = buildingInstance;
        }

        if (IsConveyorRecipe(recipe))
        {
            RefreshConveyorsAround(anchorCell);
        }

        if (building.TryGetComponent<PipeBuilding>(out var pipe))
        {
            pipe.ApplyShape(pipeShape, appliedRotationIndex);
        }
        InstallWater(buildingInstance);
        MachineStatusIndicator.AttachTo(buildingInstance, grid, this);

        if (logPlacement) Debug.Log("건물 설치: " + building.name);
    }

    private void SetupMinerIfNeeded(GameObject building, Vector3Int anchorCell, List<Vector3Int> footprintCells, int rotationIndex)
    {
        MinerBuilding minerBuilding = building.GetComponent<MinerBuilding>();
        MinerOutput minerOutput = building.GetComponent<MinerOutput>();

        if (minerBuilding == null && minerOutput == null)
        {
            return;
        }

        if (resourceMap == null)
        {
            return;
        }

        if (!resourceMap.TryGetResourceItem(anchorCell, out ItemData resourceType))
        {
            return;
        }

        if (minerBuilding != null)
        {
            minerBuilding.SetProducedItem(resourceType);
        }

        Direction outputDirection = GetDirectionFromRotationIndex(rotationIndex);

        if (minerOutput != null &&
            (minerBuilding == null || minerBuilding.SupportsConveyorOutput))
        {
            minerOutput.InitializeOutput(
                anchorCell,
                new List<Vector3Int>(footprintCells),
                outputDirection,
                resourceType
            );
        }
    }

    private void SetupProductionInteractionIfNeeded(GameObject building)
    {
        if (building == null)
        {
            return;
        }

        bool isProductionBuilding =
            building.GetComponent<MinerBuilding>() != null ||
            building.GetComponent<SmelterBuilding>() != null ||
            building.GetComponent<ConstructorBuilding>() != null;

        if (!isProductionBuilding)
        {
            return;
        }

        if (building.GetComponent<ProductionBuildingInteractable>() == null)
        {
            building.AddComponent<ProductionBuildingInteractable>();
        }
    }

    private void SetupConveyorIfNeeded(GameObject building, Vector3Int anchorCell, int rotationIndex)
    {
        ConveyorBuilding conveyorBuilding = building.GetComponent<ConveyorBuilding>();
        ConveyorTransport conveyorTransport = building.GetComponent<ConveyorTransport>();

        if (conveyorBuilding == null && conveyorTransport == null)
        {
            return;
        }

        Direction outputDirection = GetDirectionFromRotationIndex(rotationIndex);
        ConveyorPathData pathData = CalculateConveyorPathData(anchorCell, outputDirection);

        if (conveyorBuilding != null)
        {
            conveyorBuilding.InitializePath(
                anchorCell,
                pathData.inputMoveDirection,
                pathData.outputDirection,
                pathData.visualKind,
                pathData.turnDirection
            );
        }

        if (conveyorTransport != null)
        {
            conveyorTransport.SetPath(
                pathData.inputMoveDirection,
                pathData.outputDirection,
                pathData.visualKind
            );
        }
    }

    private void SetupMergerAndSplitterIfNeeded(GameObject building, Vector3Int anchorCell, int rotationIndex)
    {
        Direction outputDirection = GetDirectionFromRotationIndex(rotationIndex);

        MergerBuilding mergerBuilding = building.GetComponent<MergerBuilding>();

        if (mergerBuilding != null)
        {
            mergerBuilding.Initialize(anchorCell, outputDirection);
        }

        SplitterBuilding splitterBuilding = building.GetComponent<SplitterBuilding>();

        if (splitterBuilding != null)
        {
            splitterBuilding.Initialize(anchorCell, outputDirection);
        }
    }

    private void SetupSmelterIfNeeded(
        GameObject building,
        Vector3Int anchorCell,
        List<Vector3Int> footprintCells,
        int rotationIndex
    )
    {
        SmelterBuilding smelterBuilding =
            building.GetComponent<SmelterBuilding>();

        if (smelterBuilding == null)
        {
            return;
        }

        Direction outputDirection =
            GetDirectionFromRotationIndex(rotationIndex);

        smelterBuilding.Initialize(
            anchorCell,
            new List<Vector3Int>(footprintCells),
            outputDirection
        );
    }

    private void SetupConstructorIfNeeded(
        GameObject building,
        Vector3Int anchorCell,
        List<Vector3Int> footprintCells,
        int rotationIndex
    )
    {
        ConstructorBuilding constructorBuilding =
            building.GetComponent<ConstructorBuilding>();

        if (constructorBuilding == null)
        {
            return;
        }

        constructorBuilding.Initialize(
            anchorCell,
            new List<Vector3Int>(footprintCells),
            rotationIndex
        );
    }

    private Direction GetDirectionFromRotationIndex(int rotationIndex)
    {
        int normalizedRotation = rotationIndex % 4;

        if (normalizedRotation < 0)
        {
            normalizedRotation += 4;
        }

        // 기본 프리팹 방향을 Right 기준으로 잡은 매핑이야.
        // 0도   = Right
        // 90도  = Up
        // 180도 = Left
        // 270도 = Down
        switch (normalizedRotation)
        {
            case 0:
                return Direction.Right;

            case 1:
                return Direction.Up;

            case 2:
                return Direction.Left;

            case 3:
                return Direction.Down;

            default:
                return Direction.Right;
        }
    }

    private void ApplyGhostDirectionIfNeeded(GameObject ghost, int rotationIndex)
    {
        if (ghost == null)
        {
            return;
        }

        BuildingData recipe = GetSelectedRecipe();

        if (!IsConveyorRecipe(recipe))
        {
            return;
        }

        Direction outputDirection = GetDirectionFromRotationIndex(rotationIndex);
        ConveyorPathData pathData = CalculateConveyorPathData(currentAnchorCell, outputDirection);

        ConveyorBuilding conveyorBuilding = ghost.GetComponent<ConveyorBuilding>();

        if (conveyorBuilding != null)
        {
            conveyorBuilding.InitializePath(
                currentAnchorCell,
                pathData.inputMoveDirection,
                pathData.outputDirection,
                pathData.visualKind,
                pathData.turnDirection
            );
        }

        ConveyorTransport conveyorTransport = ghost.GetComponent<ConveyorTransport>();

        if (conveyorTransport != null)
        {
            conveyorTransport.SetPath(
                pathData.inputMoveDirection,
                pathData.outputDirection,
                pathData.visualKind
            );
        }
    }

    private void SetupPlacedBuildingCollision(GameObject building, Vector2Int footprintSize)
    {
        if (!enablePlacedBuildingCollision || building == null)
        {
            return;
        }

        // 허브는 바닥 전체는 통과할 수 있지만,
        // 작업대·상자·로봇 좌석은 플레이어를 막아야 해.
        if (building.GetComponentInChildren<HubBuilding>(true) != null)
        {
            SetupHubPartCollision(building);
            return;
        }

        // 컨베이어 / 병합기 / 분배기 등은 플레이어를 막지 않게 함
        if (IsPassableLogisticsBuilding(building))
        {
            Collider2D[] passableColliders =
                building.GetComponentsInChildren<Collider2D>(true);

            for (int i = 0; i < passableColliders.Length; i++)
            {
                passableColliders[i].enabled = false;
            }

            return;
        }

        Collider2D[] colliders = building.GetComponentsInChildren<Collider2D>(true);

        if (colliders.Length == 0 && addColliderIfMissing)
        {
            BoxCollider2D boxCollider = building.AddComponent<BoxCollider2D>();
            // The prefab's occupied cells define solid fluid machines, even when artwork
            // is missing or is being reimported. The collider rotates with the building.
            Vector3 cellSize = grid != null ? grid.cellSize : Vector3.one;
            boxCollider.size = building.GetComponent<FluidMachine>() != null
                ? new Vector2(Mathf.Max(1, footprintSize.x) * Mathf.Abs(cellSize.x),
                    Mathf.Max(1, footprintSize.y) * Mathf.Abs(cellSize.y))
                : building.GetComponent<BiomassBurner>() != null
                ? Vector2.one
                : defaultBuildingColliderSize;
            boxCollider.offset = defaultBuildingColliderOffset;
            boxCollider.isTrigger = false;

            colliders = building.GetComponentsInChildren<Collider2D>(true);

            Debug.Log("설치된 건물에 Collider2D가 없어서 BoxCollider2D를 자동으로 추가했어.");
        }

        for (int i = 0; i < colliders.Length; i++)
        {
            colliders[i].enabled = true;
            colliders[i].isTrigger = false;
        }
    }

    private void SetupHubPartCollision(GameObject hubObject)
    {
        Collider2D[] allHubColliders =
            hubObject.GetComponentsInChildren<Collider2D>(true);

        // 허브의 모든 콜라이더를 먼저 꺼.
        for (int i = 0; i < allHubColliders.Length; i++)
        {
            allHubColliders[i].enabled = false;
        }

        HubRobotSeat[] robotSeats =
            hubObject.GetComponentsInChildren<HubRobotSeat>(true);

        HubWorkbench[] workbenches =
            hubObject.GetComponentsInChildren<HubWorkbench>(true);

        HubChest[] chests =
            hubObject.GetComponentsInChildren<HubChest>(true);

        BiomassBurner[] burners =
            hubObject.GetComponentsInChildren<BiomassBurner>(true);

        HubRobotDockZone[] robotDockZones =
            hubObject.GetComponentsInChildren<HubRobotDockZone>(true);

        for (int i = 0; i < robotSeats.Length; i++)
        {
            EnableHubPartColliders(robotSeats[i]);
        }

        for (int i = 0; i < workbenches.Length; i++)
        {
            EnableHubPartColliders(workbenches[i]);
        }

        for (int i = 0; i < chests.Length; i++)
        {
            EnableHubPartColliders(chests[i]);
        }

        // 바닥과 함께 꺼졌던 발전기 콜라이더도 다른 허브 기능물처럼 복구해.
        for (int i = 0; i < burners.Length; i++)
        {
            EnableHubPartColliders(burners[i]);
        }

        // RobotDockZone은 자기 자신에게 붙은 Collider만 켜.
        for (int i = 0; i < robotDockZones.Length; i++)
        {
            Collider2D dockCollider =
                robotDockZones[i].GetComponent<Collider2D>();

            if (dockCollider != null)
            {
                dockCollider.enabled = true;
                dockCollider.isTrigger = true;
            }
        }
    }

    private void EnableHubPartColliders(MonoBehaviour hubPart)
    {
        if (hubPart == null)
        {
            return;
        }

        Collider2D[] colliders =
            hubPart.GetComponentsInChildren<Collider2D>(true);

        if (colliders.Length == 0 && addColliderIfMissing)
        {
            BoxCollider2D collider =
                hubPart.gameObject.AddComponent<BoxCollider2D>();

            // 연소기는 위쪽 경계를 0.2칸 낮추고 아래쪽 경계는 유지해.
            bool isBurner = hubPart is BiomassBurner;
            collider.size = isBurner
                ? new Vector2(0.9f, 0.7f)
                : defaultHubPartColliderSize;
            collider.offset = isBurner
                ? new Vector2(0f, -0.1f)
                : defaultHubPartColliderOffset;
            collider.isTrigger = false;

            colliders = new Collider2D[] { collider };

            Debug.Log(
                hubPart.name +
                "에 Collider2D가 없어서 허브 기능물용 BoxCollider2D를 자동으로 추가했어."
            );
        }

        for (int i = 0; i < colliders.Length; i++)
        {
            colliders[i].enabled = true;
            colliders[i].isTrigger = false;
        }
    }

    private bool IsPassableLogisticsBuilding(GameObject building)
    {
        if (building == null)
        {
            return false;
        }

        if (building.GetComponent<PlayerPassableBuilding>() != null)
        {
            return true;
        }

        if (building.GetComponent<PipeBuilding>() != null || building.GetComponent<ConveyorBuilding>() != null)
        {
            return true;
        }

        if (building.GetComponent<ConveyorTransport>() != null)
        {
            return true;
        }

        if (building.GetComponent<MergerBuilding>() != null)
        {
            return true;
        }

        if (building.GetComponent<SplitterBuilding>() != null)
        {
            return true;
        }

        return false;
    }

    private void UpdateDismantleHover()
    {
        Vector3Int cellPosition = GetMouseCellPosition();

        if (!placedBuildings.TryGetValue(cellPosition, out BuildingInstance targetBuilding))
        {
            ClearDismantleHover();
            return;
        }

        if (hoveredDismantleBuilding == targetBuilding)
        {
            return;
        }

        ClearDismantleHover();

        hoveredDismantleBuilding = targetBuilding;
        ApplyDismantleHover(targetBuilding);

        if (buildingCostUI != null)
        {
            buildingCostUI.ShowDismantleRefund(
                targetBuilding.CreateRefundItems(dismantleRefundRate)
            );
        }
    }

    private void ApplyDismantleHover(BuildingInstance buildingInstance)
    {
        if (buildingInstance == null)
        {
            return;
        }

        if (buildingInstance.TryGetComponent<PipeBuilding>(out var pipe) && pipe.HasMergedVisual)
        {
            pipe.SetMergedDismantleHighlight(true, dismantleHoverColor);
            mergedHighlightedPipes.Add(pipe);
            return;
        }

        SpriteRenderer[] renderers = buildingInstance.GetComponentsInChildren<SpriteRenderer>(true);

        for (int i = 0; i < renderers.Length; i++)
        {
            SpriteRenderer renderer = renderers[i];

            if (renderer == null)
            {
                continue;
            }

            if (!renderer.enabled) continue;

            if (!hoveredOriginalColors.ContainsKey(renderer))
                hoveredOriginalColors.Add(renderer, renderer.color);
            // Keep the original opacity: translucent covers expose the artwork below.
            Color tint = dismantleHoverColor;
            tint.a = renderer.color.a;
            renderer.color = tint;
        }
    }

    private void ClearDismantleHover()
    {
        foreach (var pipe in mergedHighlightedPipes)
            if (pipe != null) pipe.SetMergedDismantleHighlight(false, Color.clear);
        mergedHighlightedPipes.Clear();
        foreach (KeyValuePair<SpriteRenderer, Color> pair in hoveredOriginalColors)
        {
            if (pair.Key != null)
            {
                pair.Key.color = pair.Value;
            }
        }

        hoveredOriginalColors.Clear();
        hoveredDismantleBuilding = null;

        if (isDismantleMode && buildingCostUI != null)
        {
            buildingCostUI.Hide();
        }
    }

    private void TryDismantleBuilding()
    {
        if (!HasRequiredReferences())
        {
            return;
        }

        Vector3Int cellPosition = GetMouseCellPosition();

        if (!placedBuildings.ContainsKey(cellPosition))
        {
            Debug.Log("해체할 건물이 없는 칸이야.");
            return;
        }

        BuildingInstance buildingInstance = placedBuildings[cellPosition];
        ClearDismantleHover();
        if (DismantleBuilding(buildingInstance))
            AudioManager.Play(SoundType.Dismantle);
    }

    private bool DismantleBuilding(BuildingInstance buildingInstance)
    {
        if (buildingInstance == null ||
            !placedBuildings.TryGetValue(buildingInstance.CellPosition, out var registered) ||
            registered != buildingInstance)
            return false;

        CollectStoredItemsBeforeDismantle(buildingInstance);
        RefundBuildingCost(buildingInstance);

        if (buildingInstance == placedHubInstance ||
            buildingInstance.GetComponent<HubBuilding>() != null)
        {
            placedHubInstance = null;
        }

        for (int i = 0; i < buildingInstance.OccupiedCells.Count; i++)
        {
            Vector3Int occupiedCell = buildingInstance.OccupiedCells[i];

            if (placedBuildings.ContainsKey(occupiedCell))
            {
                placedBuildings.Remove(occupiedCell);
            }
        }

        RemoveWater(buildingInstance);

        Debug.Log("건물 해체: " + buildingInstance.CellPosition);
        Destroy(buildingInstance.gameObject);
        return true;
    }

    private void CollectStoredItemsBeforeDismantle(BuildingInstance buildingInstance)
    {
        if (buildingInstance == null)
        {
            return;
        }

        MinerBuilding minerBuilding = buildingInstance.GetComponent<MinerBuilding>();

        if (minerBuilding != null && minerBuilding.StoredAmount > 0)
        {
            minerBuilding.CollectTo(playerInventory);
        }

        ConveyorTransport conveyorTransport = buildingInstance.GetComponent<ConveyorTransport>();

        if (conveyorTransport != null)
        {
            int collectedAmount = conveyorTransport.CollectCurrentItemToInventory(playerInventory);

            if (collectedAmount > 0)
            {
                Debug.Log("컨베이어 위 아이템 회수: " + collectedAmount + "개");
            }
        }

        MergerBuilding mergerBuilding = buildingInstance.GetComponent<MergerBuilding>();

        if (mergerBuilding != null)
        {
            int collectedAmount = mergerBuilding.CollectCurrentItemToInventory(playerInventory);

            if (collectedAmount > 0)
            {
                Debug.Log("병합기 안 아이템 회수: " + collectedAmount + "개");
            }
        }

        SplitterBuilding splitterBuilding = buildingInstance.GetComponent<SplitterBuilding>();

        if (splitterBuilding != null)
        {
            int collectedAmount = splitterBuilding.CollectCurrentItemToInventory(playerInventory);

            if (collectedAmount > 0)
            {
                Debug.Log("분배기 안 아이템 회수: " + collectedAmount + "개");
            }
        }

        SmelterBuilding smelterBuilding =
            buildingInstance.GetComponent<SmelterBuilding>();

        if (smelterBuilding != null)
        {
            int collectedAmount =
                smelterBuilding.CollectAllToInventory(playerInventory);

            if (collectedAmount > 0)
            {
                Debug.Log("제련기 안 아이템 회수: " + collectedAmount + "개");
            }
        }

        ConstructorBuilding constructorBuilding =
            buildingInstance.GetComponent<ConstructorBuilding>();

        if (constructorBuilding != null)
        {
            int collectedAmount =
                constructorBuilding.CollectAllToInventory(playerInventory);

            if (collectedAmount > 0)
            {
                Debug.Log("제작기 안 아이템 회수: " + collectedAmount + "개");
            }
        }

        BuildingInventory buildingInventory = buildingInstance.GetComponent<BuildingInventory>();

        if (buildingInventory != null &&
            smelterBuilding == null &&
            constructorBuilding == null)
        {
            int collectedAmount =
                buildingInventory.CollectAllTo(playerInventory);

            if (collectedAmount > 0)
            {
                Debug.Log(
                    "저장소 안 아이템 회수: " +
                    collectedAmount +
                    "개"
                );
            }
        }
    }

    private void RefundBuildingCost(BuildingInstance buildingInstance)
    {
        if (buildingInstance == null || playerInventory == null)
        {
            return;
        }

        List<ItemAmount> refunds = buildingInstance.CreateRefundItems(dismantleRefundRate);

        if (refunds.Count == 0)
        {
            Debug.Log("회수된 건축 자원 없음");
            return;
        }

        playerInventory.AddItems(refunds);

        for (int i = 0; i < refunds.Count; i++)
        {
            ItemAmount refund = refunds[i];

            if (refund != null && refund.item != null)
            {
                Debug.Log("해체 회수: " + refund.item.DisplayName + " +" + refund.amount);
            }
        }
    }

    private bool HasRequiredReferences()
    {
        if (grid == null)
        {
            Debug.LogWarning("Grid가 연결되어 있지 않아.");
            return false;
        }

        if (playerInventory == null)
        {
            Debug.LogWarning("PlayerInventory가 연결되어 있지 않아.");
            return false;
        }

        return true;
    }

    private bool IsValidRecipeIndex(int recipeIndex)
    {
        if (buildingRecipes == null)
        {
            return false;
        }

        if (recipeIndex < 0 || recipeIndex >= buildingRecipes.Count)
        {
            return false;
        }

        return buildingRecipes[recipeIndex] != null;
    }

    private BuildingData GetSelectedRecipe()
    {
        if (!IsValidRecipeIndex(selectedRecipeIndex))
        {
            return null;
        }

        return buildingRecipes[selectedRecipeIndex];
    }

    private Vector3Int GetMouseCellPosition()
    {
        Vector3 mouseWorldPosition = Camera.main.ScreenToWorldPoint(Input.mousePosition);
        mouseWorldPosition.z = 0f;

        return grid.WorldToCell(mouseWorldPosition);
    }

    private void ClearGhost()
    {
        ResetPlacementDrag();
        if (ghostObject != null)
        {
            Destroy(ghostObject);
        }

        ghostObject = null;
    }

    private void DisableGhostGameplayComponents(GameObject ghost)
    {
        // 설치 미리보기는 전력망에 등록하거나 발전하면 안 돼.
        foreach (PowerNode node in ghost.GetComponentsInChildren<PowerNode>(true))
        {
            node.enabled = false;
        }

        foreach (BiomassBurner burner in ghost.GetComponentsInChildren<BiomassBurner>(true))
        {
            burner.enabled = false;
        }

        MinerBuilding[] minerBuildings = ghost.GetComponentsInChildren<MinerBuilding>(true);

        for (int i = 0; i < minerBuildings.Length; i++)
        {
            minerBuildings[i].enabled = false;
        }

        MinerOutput[] minerOutputs = ghost.GetComponentsInChildren<MinerOutput>(true);

        for (int i = 0; i < minerOutputs.Length; i++)
        {
            minerOutputs[i].enabled = false;
        }

        MergerBuilding[] mergerBuildings = ghost.GetComponentsInChildren<MergerBuilding>(true);

        for (int i = 0; i < mergerBuildings.Length; i++)
        {
            mergerBuildings[i].enabled = false;
        }

        SplitterBuilding[] splitterBuildings = ghost.GetComponentsInChildren<SplitterBuilding>(true);

        for (int i = 0; i < splitterBuildings.Length; i++)
        {
            splitterBuildings[i].enabled = false;
        }

        SmelterBuilding[] smelterBuildings =
            ghost.GetComponentsInChildren<SmelterBuilding>(true);

        for (int i = 0; i < smelterBuildings.Length; i++)
        {
            smelterBuildings[i].enabled = false;
        }

        ConstructorBuilding[] constructorBuildings =
            ghost.GetComponentsInChildren<ConstructorBuilding>(true);

        for (int i = 0; i < constructorBuildings.Length; i++)
        {
            constructorBuildings[i].enabled = false;
        }

        ProximityInteractableBehaviour[] proximityInteractables =
            ghost.GetComponentsInChildren<ProximityInteractableBehaviour>(true);

        for (int i = 0; i < proximityInteractables.Length; i++)
        {
            proximityInteractables[i].enabled = false;
        }

        StorageInputReceiver[] storageInputReceivers =
            ghost.GetComponentsInChildren<StorageInputReceiver>(true);

        for (int i = 0; i < storageInputReceivers.Length; i++)
        {
            storageInputReceivers[i].enabled = false;
        }

        ConveyorTransport[] conveyorTransports = ghost.GetComponentsInChildren<ConveyorTransport>(true);

        for (int i = 0; i < conveyorTransports.Length; i++)
        {
            conveyorTransports[i].enabled = false;
        }

        Collider2D[] colliders2D = ghost.GetComponentsInChildren<Collider2D>(true);

        for (int i = 0; i < colliders2D.Length; i++)
        {
            colliders2D[i].enabled = false;
        }

        Rigidbody2D[] rigidbodies2D = ghost.GetComponentsInChildren<Rigidbody2D>(true);

        for (int i = 0; i < rigidbodies2D.Length; i++)
        {
            rigidbodies2D[i].simulated = false;
        }
    }

    private void SetupGhostVisuals(GameObject ghost, Color color)
    {
        SpriteRenderer[] renderers = ghost.GetComponentsInChildren<SpriteRenderer>(true);

        if (renderers.Length == 0)
        {
            Debug.LogWarning("고스트에 SpriteRenderer가 없어. 건물 프리팹을 확인해야 해.");
            return;
        }

        // Layered constructor artwork must be composited before applying ghost alpha.
        // The static root renderer is reserved for the preview, not the live machine.
        if (ghost.TryGetComponent<ConstructorBuilding>(out var constructor) &&
            constructor.PlacementPreviewSprite != null &&
            ghost.TryGetComponent<SpriteRenderer>(out var previewRenderer))
        {
            foreach (SpriteRenderer renderer in renderers)
                renderer.enabled = false;

            previewRenderer.sprite = constructor.PlacementPreviewSprite;
            previewRenderer.enabled = true;
        }

        foreach (SpriteRenderer renderer in renderers)
        {
            if (!renderer.enabled) continue;
            renderer.color = color;
            // Preserve front/back order, rather than putting every layer at order 50.
            renderer.sortingOrder += 50;
        }
    }

    private void SetGhostColor(Color color)
    {
        if (ghostObject == null)
        {
            return;
        }

        SpriteRenderer[] renderers = ghostObject.GetComponentsInChildren<SpriteRenderer>(true);

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i].enabled)
                renderers[i].color = color;
        }
    }
}



