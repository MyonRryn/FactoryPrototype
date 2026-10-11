using UnityEngine;
using UnityEngine.EventSystems;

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

    public bool IsConnectionMode => isConnectionMode;
    public PowerNode SelectedStartNode => selectedStartNode;


    private void Awake()
    {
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

        if (GameUIState.IsModalOpen ||
            GameUIState.IsPlayerInteractionBlockedThisFrame)
        {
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

        if (Input.GetMouseButtonDown(0))
        {
            if (EventSystem.current != null &&
                EventSystem.current.IsPointerOverGameObject())
            {
                return;
            }

            if (showDebugLog)
            {
                Debug.Log("[Power] 좌클릭 입력 감지.");
            }

            TryHandleLeftClick();
        }
    }


    public void BeginConnectionMode()
    {
        isConnectionMode = true;
        selectedStartNode = null;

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


    private PowerNode FindNodeUnderMouse()
    {
        Camera cam = Camera.main;

        if (cam == null)
        {
            if (showDebugLog)
            {
                Debug.LogWarning(
                    "[Power] Main Camera를 찾지 못했어."
                );
            }

            return null;
        }

        Vector3 mouseWorld =
            cam.ScreenToWorldPoint(
                Input.mousePosition
            );

        Vector2 point =
            new Vector2(
                mouseWorld.x,
                mouseWorld.y
            );


        // 1차:
        // 클릭 위치에 있는 모든 Collider를 검사.
        Collider2D[] hits =
            Physics2D.OverlapPointAll(
                point,
                selectableLayers
            );

        PowerNode bestNode = null;
        float bestDistance = float.MaxValue;

        if (hits != null)
        {
            for (int i = 0; i < hits.Length; i++)
            {
                Collider2D hit = hits[i];

                if (hit == null)
                    continue;

                PowerNode node =
                    FindPowerNodeFromCollider(hit);

                if (node == null || !node.isActiveAndEnabled)
                    continue;

                float distance =
                    Vector2.Distance(
                        point,
                        node.ConnectionPosition
                    );

                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    bestNode = node;
                }
            }
        }


        if (bestNode != null)
        {
            if (showDebugLog)
            {
                Debug.Log(
                    $"[Power] PowerNode 감지(Collider): {bestNode.name}"
                );
            }

            return bestNode;
        }


        // 2차:
        // Collider에 걸리지 않았더라도,
        // PowerNode가 속한 건물의 모든 SpriteRenderer 영역을 검사.
        //
        // 전신주처럼 점유/Collider는 1x1인데
        // 실제 그림은 1x2인 경우에도 그림 아무 곳이나 클릭 가능.
        PowerNode[] allNodes =
            FindObjectsOfType<PowerNode>();

        for (int i = 0; i < allNodes.Length; i++)
        {
            PowerNode node = allNodes[i];

            if (node == null ||
                !node.isActiveAndEnabled)
            {
                continue;
            }

            if (!IsPointInsideNodeVisual(
                    node,
                    point))
            {
                continue;
            }

            float distance =
                Vector2.Distance(
                    point,
                    node.ConnectionPosition
                );

            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestNode = node;
            }
        }


        if (bestNode != null)
        {
            if (showDebugLog)
            {
                Debug.Log(
                    $"[Power] PowerNode 감지(Visual): {bestNode.name}"
                );
            }

            return bestNode;
        }


        if (showDebugLog)
        {
            Debug.Log(
                $"[Power] 클릭 위치 {point}에서 PowerNode를 찾지 못했어."
            );
        }

        return null;
    }


    private bool IsPointInsideNodeVisual(
        PowerNode node,
        Vector2 point)
    {
        if (node == null)
            return false;


        // BuildingInstance가 있다면 해당 건물 전체를 기준으로 보고,
        // 없다면 PowerNode가 붙은 오브젝트 아래를 기준으로 해.
        BuildingInstance building =
            node.GetComponentInParent<BuildingInstance>();

        Transform visualRoot =
            building != null
                ? building.transform
                : node.transform;


        SpriteRenderer[] renderers =
            visualRoot.GetComponentsInChildren<SpriteRenderer>(
                true
            );

        if (renderers == null ||
            renderers.Length == 0)
        {
            return false;
        }


        for (int i = 0; i < renderers.Length; i++)
        {
            SpriteRenderer renderer =
                renderers[i];

            if (renderer == null ||
                !renderer.enabled ||
                renderer.sprite == null)
            {
                continue;
            }

            Bounds bounds =
                renderer.bounds;

            if (point.x >= bounds.min.x &&
                point.x <= bounds.max.x &&
                point.y >= bounds.min.y &&
                point.y <= bounds.max.y)
            {
                return true;
            }
        }

        return false;
    }


    private PowerNode FindPowerNodeFromCollider(Collider2D hit)
    {
        if (hit == null)
            return null;

        // 1. Collider가 붙은 오브젝트 자체
        PowerNode node =
            hit.GetComponent<PowerNode>();

        if (node != null)
            return node;

        // 2. Collider의 부모 계층
        node =
            hit.GetComponentInParent<PowerNode>();

        if (node != null)
            return node;

        // 3. MOTE 건물 루트(BuildingInstance)를 찾은 뒤
        //    그 건물 내부의 PowerNode 탐색.
        //    Collider와 PowerNode가 서로 다른 자식에 있어도 동작해.
        BuildingInstance building =
            hit.GetComponentInParent<BuildingInstance>();

        if (building != null)
        {
            node =
                building.GetComponentInChildren<PowerNode>(true);

            if (node != null)
                return node;
        }

        return null;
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

