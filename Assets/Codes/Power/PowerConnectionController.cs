using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using System.Collections.Generic;

[DefaultExecutionOrder(100)]
public class PowerConnectionController : MonoBehaviour
{
    [Header("Connection")]
    [SerializeField, Min(0.1f)]
    private float maxConnectionDistance = 6f;

    [SerializeField]
    private LayerMask selectableLayers = ~0;


    [Header("Cable")]
    [SerializeField]
    private PowerCable cablePrefab;

    [SerializeField]
    private Transform cableParent;

    [SerializeField]
    private PlayerInventory playerInventory;

    [SerializeField]
    private string cableItemId = "cable";


    [Header("Preview")]
    [SerializeField]
    private LineRenderer previewLine;

    [SerializeField, Min(0.01f)]
    private float previewWidth = 0.06f;

    [SerializeField]
    private Color previewColor = new Color(0.1f, 0.55f, 1f, 1f);

    [SerializeField]
    private Material previewMaterial;

    [SerializeField]
    private int previewSortingOrderOffset = 1;


    [Header("Mode Fade")]
    [SerializeField]
    private ModeBorderUI modeBorderUI;


    [Header("Debug")]
    [SerializeField]
    private bool showDebugLog = true;


    private bool isConnectionMode;
    private PowerNode selectedStartNode;
    private BuildingPlacer buildingPlacer;
    private Grid selectionGrid;
    private InventoryUI ordinaryInventoryUI;
    private string blockingUIName;
    private int modeStartedFrame = -1;
    private readonly List<RaycastResult> uiRaycastResults = new();

    public bool IsConnectionMode => isConnectionMode;
    public PowerNode SelectedStartNode => selectedStartNode;


    private void Awake()
    {
        buildingPlacer = FindFirstObjectByType<BuildingPlacer>();
        selectionGrid = FindFirstObjectByType<Grid>();
        ordinaryInventoryUI = FindFirstObjectByType<InventoryUI>();

        if (modeBorderUI == null)
        {
            modeBorderUI = FindObjectOfType<ModeBorderUI>();
        }

        if (playerInventory == null)
        {
            playerInventory = FindObjectOfType<PlayerInventory>();
        }

        SetupPreviewLine();
        HidePreview();
    }


    private void OnDisable()
    {
        if (isConnectionMode &&
            modeBorderUI != null)
        {
            modeBorderUI.SetMode(
                ModeBorderUI.Mode.None
            );
        }

        selectedStartNode = null;
        isConnectionMode = false;
        HidePreview();
    }


    private void Update()
    {
        if (!isConnectionMode)
            return;

        bool leftClicked = Input.GetMouseButtonDown(0);
        if (leftClicked && showDebugLog)
            Debug.Log("[Power] 좌클릭 입력 감지.");

        if (buildingPlacer != null && buildingPlacer.BlocksPlayerInteraction)
        {
            EndConnectionMode();
            return;
        }

        if (Time.frameCount == modeStartedFrame)
            return;

        if (GameUIState.IsModalOpen ||
            (ordinaryInventoryUI != null && ordinaryInventoryUI.IsOpen) ||
            GameUIState.IsPlayerInteractionBlockedThisFrame)
        {
            if (leftClicked && showDebugLog)
                Debug.Log("[Power] 열린 UI 또는 UI 전환 프레임이라 월드 입력을 차단했어.");

            HidePreview();
            return;
        }

        if (Input.GetKeyDown(KeyCode.Escape) ||
            Input.GetMouseButtonDown(1))
        {
            CancelCurrentSelection();
            return;
        }

        UpdatePreview();

        if (leftClicked)
        {
            if (IsPointerOverUI())
            {
                if (showDebugLog)
                    Debug.Log($"[Power] UI 클릭 차단: {blockingUIName}");

                return;
            }

            TryHandleLeftClick();
        }
    }


    public void BeginConnectionMode()
    {
        if (WorldLayerController.IsSurface) return;
        if (buildingPlacer == null)
            buildingPlacer = FindFirstObjectByType<BuildingPlacer>();

        if (buildingPlacer != null)
            buildingPlacer.CancelCurrentMode();

        isConnectionMode = true;
        selectedStartNode = null;
        modeStartedFrame = Time.frameCount;

        HidePreview();

        if (modeBorderUI != null)
        {
            modeBorderUI.SetMode(
                ModeBorderUI.Mode.Power
            );
        }

        if (showDebugLog)
        {
            Debug.Log(
                "[Power] 전선 연결 모드 시작. 첫 번째 전력 건물을 선택해."
            );
        }
    }


    public void EndConnectionMode()
    {
        isConnectionMode = false;
        selectedStartNode = null;

        HidePreview();

        if (modeBorderUI != null)
        {
            modeBorderUI.SetMode(
                ModeBorderUI.Mode.None
            );
        }

        if (showDebugLog)
        {
            Debug.Log(
                "[Power] 전선 연결 모드 종료."
            );
        }
    }


    public void CancelCurrentSelection()
    {
        if (selectedStartNode != null)
        {
            selectedStartNode = null;
            HidePreview();

            if (showDebugLog)
            {
                Debug.Log(
                    "[Power] 첫 번째 연결 선택을 취소했어."
                );
            }

            return;
        }

        EndConnectionMode();
    }


    private void TryHandleLeftClick()
    {
        if (GameUIState.IsModalOpen || IsPointerOverUI())
            return;

        PowerNode clickedNode = FindNodeUnderMouse();

        if (clickedNode == null)
        {
            if (showDebugLog)
            {
                Debug.Log(
                    "[Power] 클릭한 위치에서 PowerNode를 찾지 못했어."
                );
            }

            return;
        }

        if (selectedStartNode == null)
        {
            if (!clickedNode.HasFreeConnection)
            {
                if (showDebugLog)
                {
                    Debug.Log(
                        "[Power] 이 노드의 연결 슬롯이 가득 찼어."
                    );
                }

                return;
            }

            selectedStartNode = clickedNode;

            ShowPreview();

            if (showDebugLog)
            {
                Debug.Log(
                    "[Power] 첫 번째 노드 선택: " +
                    clickedNode.name
                );
            }

            return;
        }

        TryCompleteConnection(clickedNode);
    }


    private void TryCompleteConnection(PowerNode targetNode)
    {
        if (!PowerConnectionRules.CanConnect(
                selectedStartNode,
                targetNode,
                maxConnectionDistance,
                out string reason))
        {
            if (showDebugLog)
            {
                Debug.Log(
                    "[Power] 연결 실패: " +
                    reason
                );
            }

            return;
        }


        int cableCost =
            PowerConnectionRules.GetCableCost(
                selectedStartNode,
                targetNode,
                maxConnectionDistance
            );


        if (!TryGetCableItem(
                out ItemData cableItem))
        {
            Debug.LogWarning(
                "[Power] 케이블 ItemData를 찾지 못했어. " +
                $"Item ID: {cableItemId}"
            );

            return;
        }


        if (playerInventory == null)
        {
            Debug.LogWarning(
                "[Power] PlayerInventory를 찾지 못했어."
            );

            return;
        }


        int ownedCable =
            playerInventory.GetItemCount(
                cableItem
            );

        if (ownedCable < cableCost)
        {
            Debug.Log(
                "[Power] 케이블이 부족해. " +
                $"필요: {cableCost} / 보유: {ownedCable}"
            );

            return;
        }


        if (PowerNetworkManager.Instance == null)
        {
            Debug.LogWarning(
                "[Power] 씬에 PowerNetworkManager가 없어."
            );

            return;
        }


        PowerNode startNode =
            selectedStartNode;


        bool connected =
            PowerNetworkManager.Instance.Connect(
                startNode,
                targetNode
            );

        if (!connected)
        {
            if (showDebugLog)
            {
                Debug.Log(
                    "[Power] PowerNetworkManager 연결에 실패했어."
                );
            }

            return;
        }


        // 연결 성공 후 실제 비용을 차감해.
        // 예상치 못하게 차감에 실패하면 연결도 되돌려서
        // 무료 전선이 생기지 않게 해.
        bool paid =
            playerInventory.RemoveItem(
                cableItem,
                cableCost
            );

        if (!paid)
        {
            PowerNetworkManager.Instance.Disconnect(
                startNode,
                targetNode
            );

            Debug.LogWarning(
                "[Power] 케이블 비용 차감에 실패해서 " +
                "전력 연결을 취소했어."
            );

            return;
        }


        CreateCable(
            startNode,
            targetNode
        );


        if (showDebugLog)
        {
            Debug.Log(
                $"[Power] 전선 연결 완료: " +
                $"{startNode.name} -> {targetNode.name} " +
                $"(케이블 {cableCost}개 사용 / " +
                $"남은 수량 {playerInventory.GetItemCount(cableItem)})"
            );
        }


        selectedStartNode = null;
        HidePreview();
    }


    private bool TryGetCableItem(
        out ItemData cableItem)
    {
        cableItem = null;

        if (ItemDatabase.Instance == null)
        {
            return false;
        }

        cableItem =
            ItemDatabase.Instance.GetItemData(
                cableItemId
            );

        return cableItem != null;
    }


    private bool IsPointerOverUI()
    {
        blockingUIName = string.Empty;
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null)
            return false;

        // 현재 마우스 위치를 즉시 검사해서 EventSystem의 갱신 순서에 의존하지 않아.
        PointerEventData pointer = new PointerEventData(eventSystem)
        {
            position = Input.mousePosition
        };
        uiRaycastResults.Clear();
        eventSystem.RaycastAll(pointer, uiRaycastResults);

        foreach (RaycastResult result in uiRaycastResults)
        {
            if (!(result.module is GraphicRaycaster) || result.gameObject == null)
                continue;

            // HUD의 글자·장식 이미지가 건물 위를 덮어도 월드 클릭은 허용해.
            // 열린 패널은 모달/인벤토리 상태로 막고, 여기서는 실제 UI 조작부만 막아.
            Selectable control = result.gameObject.GetComponentInParent<Selectable>();
            ScrollRect scroll = result.gameObject.GetComponentInParent<ScrollRect>();
            if ((control != null && control.IsActive()) ||
                (scroll != null && scroll.isActiveAndEnabled))
            {
                blockingUIName = result.gameObject.name;
                return true;
            }
        }

        return false;
    }


    private PowerNode FindNodeUnderMouse()
    {
        Camera cam = Camera.main;
        if (cam == null)
            return null;

        Vector3 point = cam.ScreenToWorldPoint(Input.mousePosition);
        point.z = 0f;
        if (selectionGrid == null)
            selectionGrid = FindFirstObjectByType<Grid>();

        PowerNode bestNode = null;
        int bestPriority = int.MaxValue;
        float bestDistance = float.MaxValue;

        foreach (PowerNode node in FindObjectsByType<PowerNode>(FindObjectsSortMode.None))
        {
#if UNITY_EDITOR
            // The controlled benchmark has its own connection/disconnection UI.
            if (node.IsEditorStressFixture) continue;
#endif

            if (!node.isActiveAndEnabled ||
                (selectableLayers.value & (1 << node.gameObject.layer)) == 0)
                continue;

            int priority = GetPointerSelectionPriority(node, point);
            if (priority < 0)
                continue;

            float distance = Vector2.Distance(point, node.ConnectionPosition);
            if (priority < bestPriority ||
                (priority == bestPriority && distance < bestDistance))
            {
                bestNode = node;
                bestPriority = priority;
                bestDistance = distance;
            }
        }

        return bestNode;
    }


    private int GetPointerSelectionPriority(PowerNode node, Vector3 point)
    {
        BiomassBurnerInteractable burner = node.GetComponent<BiomassBurnerInteractable>();
        if (burner != null)
            return burner.ContainsPointer(point) ? 0 : -1;

        // 루트 건물은 모든 점유 칸에서 선택해. 허브의 자식 발전기는 위에서 따로 처리해.
        BuildingInstance building = node.GetComponent<BuildingInstance>();
        if (building != null && selectionGrid != null)
        {
            Vector3Int pointerCell = selectionGrid.WorldToCell(point);
            foreach (Vector3Int cell in building.OccupiedCells)
            {
                if (cell == pointerCell)
                    return 0;
            }
        }

        // 전신주처럼 그림이 점유 칸보다 큰 건물도 그림 전체에서 선택해.
        foreach (SpriteRenderer renderer in node.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (!renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer.sprite == null)
                continue;

            Bounds bounds = renderer.bounds;
            if (point.x >= bounds.min.x && point.x <= bounds.max.x &&
                point.y >= bounds.min.y && point.y <= bounds.max.y)
                return 1;
        }

        foreach (Collider2D collider in node.GetComponentsInChildren<Collider2D>(true))
        {
            if (collider.enabled && collider.gameObject.activeInHierarchy && collider.OverlapPoint(point))
                return 2;
        }

        return -1;
    }


    private void CreateCable(
        PowerNode nodeA,
        PowerNode nodeB)
    {
        PowerCable cable;

        if (cablePrefab != null)
        {
            cable = Instantiate(
                cablePrefab,
                Vector3.zero,
                Quaternion.identity,
                cableParent
            );
        }
        else
        {
            GameObject cableObject =
                new GameObject(
                    $"PowerCable_{nodeA.name}_{nodeB.name}"
                );

            if (cableParent != null)
            {
                cableObject.transform.SetParent(
                    cableParent
                );
            }

            LineRenderer line =
                cableObject.AddComponent<LineRenderer>();

            line.positionCount = 2;
            line.useWorldSpace = true;
            line.startWidth = previewWidth;
            line.endWidth = previewWidth;

            cable =
                cableObject.AddComponent<PowerCable>();
        }

        cable.Initialize(
            nodeA,
            nodeB
        );
    }


    private void SetupPreviewLine()
    {
        if (previewLine == null)
        {
            GameObject previewObject =
                new GameObject(
                    "PowerCablePreview"
                );

            previewObject.transform.SetParent(
                transform
            );

            previewLine =
                previewObject.AddComponent<LineRenderer>();
        }

        previewLine.positionCount = 2;
        previewLine.useWorldSpace = true;

        previewLine.startWidth =
            previewWidth;

        previewLine.endWidth =
            previewWidth;

        previewLine.startColor =
            previewColor;

        previewLine.endColor =
            previewColor;

        if (previewMaterial != null)
        {
            previewLine.sharedMaterial =
                previewMaterial;
        }
        else
        {
            LineRenderer cableRenderer = null;

            if (cablePrefab != null)
            {
                cableRenderer =
                    cablePrefab.GetComponent<LineRenderer>();

                if (cableRenderer == null)
                {
                    cableRenderer =
                        cablePrefab.GetComponentInChildren<LineRenderer>(
                            true
                        );
                }
            }

            if (cableRenderer != null)
            {
                // 실제 전선과 동일한 Sorting Layer를 사용하고
                // Order만 조금 더 높여 미리보기를 위에 표시해.
                previewLine.sortingLayerID =
                    cableRenderer.sortingLayerID;

                previewLine.sortingOrder =
                    cableRenderer.sortingOrder +
                    previewSortingOrderOffset;

                if (cableRenderer.sharedMaterial != null)
                {
                    previewLine.sharedMaterial =
                        cableRenderer.sharedMaterial;
                }
            }
            else
            {
                previewLine.sortingLayerName =
                    "Default";

                previewLine.sortingOrder =
                    100 + previewSortingOrderOffset;

                Shader shader =
                    Shader.Find(
                        "Universal Render Pipeline/2D/Sprite-Unlit-Default"
                    );

                if (shader == null)
                {
                    shader =
                        Shader.Find(
                            "Sprites/Default"
                        );
                }

                if (shader != null)
                {
                    previewLine.material =
                        new Material(shader);
                }
            }
        }

        // Preview Material을 직접 지정한 경우에도
        // 실제 전선 프리팹의 Sorting Layer는 그대로 따라가.
        if (cablePrefab != null)
        {
            LineRenderer cableRenderer =
                cablePrefab.GetComponent<LineRenderer>();

            if (cableRenderer == null)
            {
                cableRenderer =
                    cablePrefab.GetComponentInChildren<LineRenderer>(
                        true
                    );
            }

            if (cableRenderer != null)
            {
                previewLine.sortingLayerID =
                    cableRenderer.sortingLayerID;

                previewLine.sortingOrder =
                    cableRenderer.sortingOrder +
                    previewSortingOrderOffset;
            }
        }
        else
        {
            previewLine.sortingOrder =
                100 + previewSortingOrderOffset;
        }
    }


    private void UpdatePreview()
    {
        if (selectedStartNode == null)
        {
            HidePreview();
            return;
        }

        Camera cam = Camera.main;

        if (cam == null)
            return;

        Vector3 mouseWorld =
            cam.ScreenToWorldPoint(
                Input.mousePosition
            );

        mouseWorld.z =
            selectedStartNode.ConnectionPosition.z;

        previewLine.SetPosition(
            0,
            selectedStartNode.ConnectionPosition
        );

        previewLine.SetPosition(
            1,
            mouseWorld
        );

        previewLine.startColor =
            previewColor;

        previewLine.endColor =
            previewColor;

        if (!previewLine.enabled)
        {
            previewLine.enabled = true;
        }
    }


    private void ShowPreview()
    {
        if (previewLine != null)
        {
            previewLine.enabled = true;
        }
    }


    private void HidePreview()
    {
        if (previewLine != null)
        {
            previewLine.enabled = false;
        }
    }
}


