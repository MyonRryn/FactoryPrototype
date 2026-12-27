using UnityEngine;

/// <summary>
/// 플레이어 주변의 작업대·상자·광물을 고르고 E 입력과 안내 UI를 처리해.
/// 마우스 아래의 실제 오브젝트를 우선하고, 선택된 Grid 셀에 하이라이트를 표시해.
/// </summary>
[RequireComponent(typeof(PlayerInventory))]
[RequireComponent(typeof(SimpleMining))]
public class PlayerInteractionController : MonoBehaviour
{
    public enum GuideTargetType
    {
        None,
        Object,
        Mining,
        Gathering
    }

    public GuideTargetType CurrentGuideTarget { get; private set; } = GuideTargetType.None;

    [Header("References")]
    [SerializeField] private PlayerInventory playerInventory;
    [SerializeField] private SimpleMining simpleMining;
    [SerializeField] private InteractionPromptUI interactionPromptUI;
    [SerializeField] private Grid grid;
    [SerializeField] private Camera worldCamera;
    [SerializeField] private BuildingPlacer buildingPlacer;
    private PowerConnectionController powerConnectionController;

    [Header("Interaction")]
    [SerializeField] private KeyCode interactionKey = KeyCode.E;

    [Tooltip("마우스로 대상을 고르지 않았을 때 사용하는 근접 상호작용 거리야. Grid 칸 수 기준이야.")]
    [Min(0)]
    [SerializeField] private int objectInteractionRange = 1;

    [Tooltip("마우스로 직접 가리킨 대상을 선택할 수 있는 거리야. Grid 칸 수 기준이야.")]
    [Min(0)]
    [SerializeField] private int mouseInteractionRange = 2;

    [Header("Selection Highlight")]
    [Tooltip("하이어라키에 미리 만들어 둔 하이라이트 오브젝트를 연결해. SpriteRenderer 설정은 해당 오브젝트에서 직접 조절해.")]
    [SerializeField] private Transform selectionHighlight;

    [Header("Auto Mining")]
    [Tooltip("E를 이 시간 이상 계속 누르면 자동 채굴로 전환해.")]
    [Min(0f)]
    [SerializeField] private float autoMiningHoldTime = 2f;

    [Tooltip("자동 채굴 중 플레이어 아래에 표시할 오브젝트야. TextMeshPro를 넣어도 되고, 원하는 월드 오브젝트를 넣어도 돼.")]
    [SerializeField] private GameObject autoMiningIndicator;

    [Tooltip("플레이어 월드 위치를 기준으로 자동 채굴 표시를 띄울 오프셋이야.")]
    [SerializeField] private Vector3 autoMiningIndicatorOffset = new Vector3(0f, -0.75f, 0f);

    private RectTransform autoMiningIndicatorRect;
    private RectTransform autoMiningIndicatorParentRect;
    private Canvas autoMiningCanvas;

    private float miningHoldTimer;
    private Vector3Int miningHoldCell;
    private bool hasMiningHoldCell;

    private bool autoMiningActive;
    private Vector3Int autoMiningCell;
    private ItemData autoMiningResourceType;
    private int autoMiningRange;

    public bool IsAutoMining => autoMiningActive;
    private SurfaceWorldGenerator.GatherTarget gatheringTarget;
    private float gatherProgress;
    private int gatheringRange;

    private void Awake()
    {
        powerConnectionController = FindFirstObjectByType<PowerConnectionController>();

        if (playerInventory == null)
        {
            playerInventory = GetComponent<PlayerInventory>();
        }

        if (simpleMining == null)
        {
            simpleMining = GetComponent<SimpleMining>();
        }

        if (interactionPromptUI == null)
        {
            interactionPromptUI = FindFirstObjectByType<InteractionPromptUI>();
        }

        if (grid == null)
        {
            grid = FindFirstObjectByType<Grid>();
        }

        if (worldCamera == null)
        {
            worldCamera = Camera.main;
        }

        if (buildingPlacer == null)
        {
            buildingPlacer = FindFirstObjectByType<BuildingPlacer>();
        }

        if (selectionHighlight == null)
        {
            Transform child = transform.Find("InteractionHighlight");

            if (child != null)
            {
                selectionHighlight = child;
            }
        }

        if (selectionHighlight != null &&
            selectionHighlight.GetComponentInChildren<SpriteRenderer>(true) == null)
        {
            Debug.LogWarning(
                "InteractionHighlight에 SpriteRenderer가 없어. 하이라이트 이미지를 표시하려면 SpriteRenderer를 추가해.",
                selectionHighlight
            );
        }

        if (autoMiningIndicator != null)
        {
            autoMiningIndicatorRect = autoMiningIndicator.GetComponent<RectTransform>();
            autoMiningCanvas = autoMiningIndicator.GetComponentInParent<Canvas>();

            if (autoMiningIndicatorRect != null)
            {
                autoMiningIndicatorParentRect = autoMiningIndicatorRect.parent as RectTransform;
            }

            autoMiningIndicator.SetActive(false);
        }

        HideSelectionHighlight();
    }

    public void CancelForLayerChange()
    {
        CurrentGuideTarget = GuideTargetType.None;
        CancelAutoMining();
        ResetMiningHold();
        ResetGathering();
        HidePrompt();
        HideSelectionHighlight();
    }

    private void Update()
    {
        CurrentGuideTarget = GuideTargetType.None;
        var world = WorldLayerController.Instance;
        if (world != null && !WorldLayerController.IsReady) return;
        if (WorldLayerController.IsReady && buildingPlacer != null &&
            !buildingPlacer.BlocksPlayerInteraction && !GameUIState.IsModalOpen &&
            !GameUIState.IsPlayerInteractionBlockedThisFrame && world != null &&
            !world.IsInventoryOpen &&
            (powerConnectionController == null || !powerConnectionController.IsConnectionMode) &&
            buildingPlacer.TryGetNearbyLadder(transform.position, out Vector3 ladderPrompt))
        {
            CancelAutoMining();
            ResetMiningHold();
            ResetGathering();
            HideSelectionHighlight();
            CurrentGuideTarget = GuideTargetType.Object;
            ShowPrompt(ladderPrompt, $"[{interactionKey}] {(WorldLayerController.IsSurface ? "지하로 내려가기" : "지상으로 올라가기")}");
            if (Input.GetKeyDown(interactionKey))
                buildingPlacer.TryUseLadder(transform.position);
            return;
        }
        // Surface collection never scans or modifies underground registries.
        if (WorldLayerController.IsSurface)
        {
            UpdateSurfaceGathering();
            return;
        }

        // 건물 UI를 E로 닫은 프레임에는 같은 E 입력으로
        // 바로 다시 건물을 여는 일이 없도록 상호작용을 한 프레임 막아.
        if (GameUIState.IsPlayerInteractionBlockedThisFrame)
        {
            ResetMiningHold();
            HidePrompt();
            HideSelectionHighlight();
            return;
        }

        if (GameUIState.IsModalOpen)
        {
            CancelAutoMining();
            ResetMiningHold();
            HidePrompt();
            HideSelectionHighlight();
            return;
        }

        // 건축/해체 모드에서는 E 상호작용과 채굴을 완전히 막아.
        // 모드 중 기존 자동 채굴이 남아 있었다면 즉시 해제해.
        if ((buildingPlacer != null && buildingPlacer.BlocksPlayerInteraction) ||
            (powerConnectionController != null && powerConnectionController.IsConnectionMode))
        {
            CancelAutoMining();
            ResetMiningHold();
            HidePrompt();
            HideSelectionHighlight();
            return;
        }

        // 자동 채굴 중에는 잠근 광물을 계속 캐.
        // E를 다시 누르거나 대상이 범위를 벗어나면 해제해.
        if (autoMiningActive)
        {
            if (Input.GetKeyDown(interactionKey))
            {
                CancelAutoMining();
                HidePrompt();
                HideSelectionHighlight();
                return;
            }

            if (TryUpdateAutoMining())
            {
                return;
            }

            // 대상이 사라졌거나 범위를 벗어났으면 일반 상호작용으로 복귀해.
            CancelAutoMining();
        }

        Vector3 mouseWorldPosition = GetMouseWorldPosition();
        bool canUseMouseSelection = grid != null && worldCamera != null;
        Vector3Int mouseCell = canUseMouseSelection
            ? grid.WorldToCell(mouseWorldPosition)
            : Vector3Int.zero;

        // 1. 실제로 마우스가 올라간 상호작용 대상을 가장 먼저 선택해.
        ProximityInteractableBehaviour objectTarget = null;
        bool selectedByMouse = false;

        if (canUseMouseSelection)
        {
            objectTarget = ProximityInteractableRegistry.FindUnderPointer(
                mouseWorldPosition,
                transform.position,
                mouseInteractionRange,
                grid,
                playerInventory
            );

            selectedByMouse = objectTarget != null;
        }

        // 2. 마우스로 선택한 대상이 없으면 기존 근접 자동 선택을 사용해.
        if (objectTarget == null)
        {
            objectTarget = ProximityInteractableRegistry.FindClosest(
                transform.position,
                objectInteractionRange,
                grid,
                playerInventory
            );
        }

        if (objectTarget != null)
        {
            ResetMiningHold();
            CurrentGuideTarget = GuideTargetType.Object;

            ShowPrompt(
                objectTarget.PromptWorldPosition,
                "[" + interactionKey + "] " + objectTarget.InteractionName
            );

            if (selectedByMouse)
            {
                // 마우스로 고른 경우에는 마우스가 올라간 바로 그 칸을 표시해.
                ShowSelectionHighlightAtCell(mouseCell);
            }
            else
            {
                ShowSelectionHighlightAtWorldPosition(
                    objectTarget.InteractionWorldPosition
                );
            }

            if (Input.GetKeyDown(interactionKey))
            {
                objectTarget.Interact(playerInventory);
            }

            return;
        }

        // 광물도 동일한 Interaction Range 규칙을 사용해. 마우스 셀을 우선해.
        Vector3Int resourceCell = Vector3Int.zero;
        ItemData resourceType = default;
        bool hasResourceTarget = false;
        bool resourceSelectedByMouse = false;

        if (canUseMouseSelection &&
            IsWithinMouseInteractionRange(mouseWorldPosition) &&
            simpleMining != null)
        {
            hasResourceTarget = simpleMining.TryGetMineableResourceAtCell(
                mouseCell,
                out resourceType
            );

            if (hasResourceTarget)
            {
                resourceCell = mouseCell;
                resourceSelectedByMouse = true;
            }
        }

        if (!hasResourceTarget &&
            simpleMining != null &&
            simpleMining.TryGetClosestMineableResource(
                objectInteractionRange,
                out resourceCell,
                out resourceType
            ))
        {
            hasResourceTarget = true;
            resourceSelectedByMouse = false;
        }

        if (hasResourceTarget)
        {
            CurrentGuideTarget = GuideTargetType.Mining;

            ResourceMap resourceMap = simpleMining.ResourceMap;
            Vector3 promptPosition = transform.position + Vector3.up;

            if (resourceMap != null &&
                resourceMap.TryGetResourcePromptWorldPosition(
                    resourceCell,
                    out Vector3 resourcePromptPosition
                ))
            {
                promptPosition = resourcePromptPosition;
            }

            ShowPrompt(
                promptPosition,
                "[" + interactionKey + "] 길게 눌러 채굴"
            );

            ShowSelectionHighlightAtCell(resourceCell);

            if (Input.GetKey(interactionKey))
            {
                UpdateMiningHold(resourceCell);

                simpleMining.TryMineCellWithCooldown(
                    resourceCell,
                    resourceType
                );

                if (miningHoldTimer >= autoMiningHoldTime)
                {
                    int range = resourceSelectedByMouse
                        ? mouseInteractionRange
                        : objectInteractionRange;

                    BeginAutoMining(resourceCell, resourceType, range);
                }
            }
            else
            {
                ResetMiningHold();
            }

            return;
        }

        ResetMiningHold();
        HidePrompt();
        HideSelectionHighlight();
    }

    private void UpdateSurfaceGathering()
    {
        var world = WorldLayerController.Instance;
        var surface = world != null ? world.SurfaceWorld : null;
        if (surface == null || playerInventory == null || GameUIState.IsModalOpen ||
            GameUIState.IsPlayerInteractionBlockedThisFrame || world.IsInventoryOpen ||
            (buildingPlacer != null && buildingPlacer.BlocksPlayerInteraction))
        {
            ResetGathering();
            HidePrompt();
            HideSelectionHighlight();
            return;
        }

        bool held = Input.GetKey(interactionKey);
        if (!held || !surface.CanGather(gatheringTarget, transform.position, gatheringRange))
            ResetGathering();
        // Keep a valid target locked while holding E. Releasing the key or
        // walking out of reach cancels the unfinished harvest.
        var target = gatheringTarget;
        int range = gatheringRange;
        if (target == null)
            target = surface.FindGatherTarget(transform.position, GetMouseWorldPosition(), worldCamera != null,
                objectInteractionRange, mouseInteractionRange, out range);
        if (target == null)
        {
            ResetGathering();
            HidePrompt();
            HideSelectionHighlight();
            return;
        }

        CurrentGuideTarget = GuideTargetType.Gathering;
        // Use the surface's own logical cell and not the underground Grid.
        if (selectionHighlight != null)
        {
            Vector3 position = surface.LocalCellCenter(target.Cell);
            position.z = selectionHighlight.position.z;
            selectionHighlight.position = position;
            if (!selectionHighlight.gameObject.activeSelf) selectionHighlight.gameObject.SetActive(true);
        }

        // Grass and bushes are single-press interactions, with no hold timer.
        if (target.IsInstant)
        {
            ShowPrompt(target.PromptPosition, $"[{interactionKey}] {target.DisplayName} 채집");
            if (!Input.GetKeyDown(interactionKey)) return;

            if (surface.TryGather(target, playerInventory, range, out _))
            {
                PlayGatherFeedback();
                HidePrompt();
                HideSelectionHighlight();
            }
            else ShowPrompt(target.PromptPosition, "채집 실패: 아이템 데이터 확인");
            ResetGathering();
            return;
        }

        if (!held)
        {
            ShowPrompt(target.PromptPosition, $"[{interactionKey} 길게] 나무 채집");
            return;
        }

        if (!ReferenceEquals(gatheringTarget, target))
        {
            gatheringTarget = target;
            gatheringRange = range;
            gatherProgress = 0f;
        }

        gatherProgress += Time.deltaTime;
        if (gatherProgress < target.GatherSeconds)
        {
            int percent = Mathf.Clamp(Mathf.FloorToInt(gatherProgress / target.GatherSeconds * 100), 0, 100);
            ShowPrompt(target.PromptPosition, $"나무 채집 {percent}%");
            return;
        }

        // Award one harvest each second, keeping completed harvests on the
        // resource when the player releases E or temporarily leaves the surface.
        if (!surface.TryGather(target, playerInventory, gatheringRange, out _))
        {
            ShowPrompt(target.PromptPosition, "채집 실패: 아이템 데이터 확인");
            ResetGathering();
            return;
        }

        PlayGatherFeedback();
        if (target.RemainingHarvests > 0)
        {
            gatherProgress = Mathf.Max(0f, gatherProgress - target.GatherSeconds);
            ShowPrompt(target.PromptPosition, "나무 채집 0%");
        }
        else
        {
            HidePrompt();
            HideSelectionHighlight();
            ResetGathering();
        }
    }

    private void PlayGatherFeedback()
    {
        GetComponent<PlayerMovement>()?.PlayMiningSprite();
        AudioManager.Play(SoundType.PlayerMine);
    }

    private void ResetGathering()
    {
        gatheringTarget = null;
        gatherProgress = 0f;
        gatheringRange = 0;
    }

    private void UpdateMiningHold(Vector3Int resourceCell)
    {
        if (!hasMiningHoldCell || miningHoldCell != resourceCell)
        {
            miningHoldCell = resourceCell;
            hasMiningHoldCell = true;
            miningHoldTimer = 0f;
        }

        miningHoldTimer += Time.deltaTime;
    }

    private void ResetMiningHold()
    {
        miningHoldTimer = 0f;
        hasMiningHoldCell = false;
    }

    private void BeginAutoMining(
        Vector3Int resourceCell,
        ItemData resourceType,
        int interactionRange
    )
    {
        if (autoMiningActive)
        {
            return;
        }

        autoMiningActive = true;
        autoMiningCell = resourceCell;
        autoMiningResourceType = resourceType;
        autoMiningRange = Mathf.Max(0, interactionRange);
        ResetMiningHold();
        SetAutoMiningIndicatorVisible(true);
    }

    private void CancelAutoMining()
    {
        if (!autoMiningActive &&
            (autoMiningIndicator == null || !autoMiningIndicator.activeSelf))
        {
            return;
        }

        autoMiningActive = false;
        ResetMiningHold();
        SetAutoMiningIndicatorVisible(false);
    }

    private bool TryUpdateAutoMining()
    {
        if (simpleMining == null || grid == null)
        {
            return false;
        }

        if (!IsCellWithinInteractionRange(autoMiningCell, autoMiningRange))
        {
            return false;
        }

        if (!simpleMining.TryGetMineableResourceAtCell(
                autoMiningCell,
                out ItemData currentResourceType
            ))
        {
            return false;
        }

        if (!ItemDataIdentity.Same(currentResourceType, autoMiningResourceType))
        {
            return false;
        }

        CurrentGuideTarget = GuideTargetType.Mining;

        ResourceMap resourceMap = simpleMining.ResourceMap;
        Vector3 promptPosition = transform.position + Vector3.up;

        if (resourceMap != null &&
            resourceMap.TryGetResourcePromptWorldPosition(
                autoMiningCell,
                out Vector3 resourcePromptPosition
            ))
        {
            promptPosition = resourcePromptPosition;
        }

        ShowPrompt(
            promptPosition,
            "[" + interactionKey + "] 자동 채굴 해제"
        );

        ShowSelectionHighlightAtCell(autoMiningCell);
        SetAutoMiningIndicatorVisible(true);

        simpleMining.TryMineCellWithCooldown(
            autoMiningCell,
            autoMiningResourceType
        );

        return true;
    }

    private bool IsCellWithinInteractionRange(
        Vector3Int targetCell,
        int interactionRange
    )
    {
        if (grid == null)
        {
            return false;
        }

        Vector3Int playerCell = grid.WorldToCell(transform.position);
        int dx = Mathf.Abs(targetCell.x - playerCell.x);
        int dy = Mathf.Abs(targetCell.y - playerCell.y);

        return dx <= interactionRange && dy <= interactionRange;
    }

    private void SetAutoMiningIndicatorVisible(bool visible)
    {
        if (autoMiningIndicator == null)
        {
            return;
        }

        if (visible)
        {
            UpdateAutoMiningIndicatorPosition();
        }

        if (autoMiningIndicator.activeSelf != visible)
        {
            autoMiningIndicator.SetActive(visible);
        }
    }

    private void UpdateAutoMiningIndicatorPosition()
    {
        Vector3 targetWorldPosition = transform.position + autoMiningIndicatorOffset;

        // Canvas 안의 UI라면 월드 좌표를 Canvas 좌표로 변환해.
        if (autoMiningIndicatorRect != null &&
            autoMiningCanvas != null &&
            autoMiningIndicatorParentRect != null &&
            worldCamera != null)
        {
            Vector3 screenPosition = worldCamera.WorldToScreenPoint(targetWorldPosition);

            Camera uiCamera = autoMiningCanvas.renderMode == RenderMode.ScreenSpaceOverlay
                ? null
                : autoMiningCanvas.worldCamera;

            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
                    autoMiningIndicatorParentRect,
                    screenPosition,
                    uiCamera,
                    out Vector2 localPoint
                ))
            {
                Vector3 localPosition = autoMiningIndicatorRect.localPosition;
                localPosition.x = localPoint.x;
                localPosition.y = localPoint.y;
                autoMiningIndicatorRect.localPosition = localPosition;
            }

            return;
        }

        // Canvas 밖의 월드 오브젝트로 쓰는 경우에는 기존 방식도 지원해.
        autoMiningIndicator.transform.position = targetWorldPosition;
    }

    private Vector3 GetMouseWorldPosition()
    {
        if (worldCamera == null)
        {
            return transform.position;
        }

        Vector3 screenPosition = Input.mousePosition;
        Vector3 worldPosition = worldCamera.ScreenToWorldPoint(screenPosition);
        worldPosition.z = 0f;
        return worldPosition;
    }

    private bool IsWithinMouseInteractionRange(Vector3 worldPosition)
    {
        if (grid == null)
        {
            return false;
        }

        Vector3Int playerCell = grid.WorldToCell(transform.position);
        Vector3Int targetCell = grid.WorldToCell(worldPosition);

        int dx = Mathf.Abs(targetCell.x - playerCell.x);
        int dy = Mathf.Abs(targetCell.y - playerCell.y);

        return dx <= mouseInteractionRange && dy <= mouseInteractionRange;
    }

    private void ShowSelectionHighlightAtWorldPosition(Vector3 worldPosition)
    {
        if (grid == null)
        {
            HideSelectionHighlight();
            return;
        }

        Vector3Int cell = grid.WorldToCell(worldPosition);
        ShowSelectionHighlightAtCell(cell);
    }

    private void ShowSelectionHighlightAtCell(Vector3Int cell)
    {
        if (grid == null || selectionHighlight == null)
        {
            HideSelectionHighlight();
            return;
        }

        Vector3 cellCenter = grid.GetCellCenterWorld(cell);

        // 하이라이트 오브젝트 자체의 Z는 Hierarchy에서 정한 값을 유지해.
        cellCenter.z = selectionHighlight.position.z;
        selectionHighlight.position = cellCenter;

        if (!selectionHighlight.gameObject.activeSelf)
        {
            selectionHighlight.gameObject.SetActive(true);
        }
    }

    private void HideSelectionHighlight()
    {
        if (selectionHighlight != null && selectionHighlight.gameObject.activeSelf)
        {
            selectionHighlight.gameObject.SetActive(false);
        }
    }

    private void ShowPrompt(Vector3 worldPosition, string message)
    {
        if (interactionPromptUI != null)
        {
            interactionPromptUI.Show(worldPosition, message);
        }
    }

    private void HidePrompt()
    {
        if (interactionPromptUI != null)
        {
            interactionPromptUI.Hide();
        }
    }
}





