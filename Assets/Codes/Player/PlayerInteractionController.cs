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
        Mining
    }

    public GuideTargetType CurrentGuideTarget { get; private set; } = GuideTargetType.None;

    [Header("References")]
    [SerializeField] private PlayerInventory playerInventory;
    [SerializeField] private SimpleMining simpleMining;
    [SerializeField] private InteractionPromptUI interactionPromptUI;
    [SerializeField] private Grid grid;
    [SerializeField] private Camera worldCamera;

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

    private void Awake()
    {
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

        HideSelectionHighlight();
    }

    private void Update()
    {
        CurrentGuideTarget = GuideTargetType.None;

        if (GameUIState.IsModalOpen)
        {
            HidePrompt();
            HideSelectionHighlight();
            return;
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
                simpleMining.TryMineCellWithCooldown(
                    resourceCell,
                    resourceType
                );
            }

            return;
        }

        HidePrompt();
        HideSelectionHighlight();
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
