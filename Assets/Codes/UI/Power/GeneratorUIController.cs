using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 발전기 전용 UI.
/// 왼쪽: 연료 슬롯 + 연소 진행도
/// 중앙: 전력망 실시간 그래프
/// 오른쪽: 플레이어 인벤토리
/// </summary>
public class GeneratorUIController : MonoBehaviour
{
    [Header("Panel")]
    [SerializeField] private GameObject root;
    [SerializeField] private Button closeButton;
    [SerializeField] private TMP_Text generatorNameText;

    [Header("Header Status")]
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private Image statusLight;

    [SerializeField] private Color runningColor =
        new Color(0.20f, 0.85f, 0.32f, 1f);

    [SerializeField] private Color standbyColor =
        new Color(1f, 0.75f, 0.12f, 1f);

    [SerializeField] private Color stoppedColor =
        new Color(0.95f, 0.20f, 0.18f, 1f);

    [Header("Left - Fuel")]
    [SerializeField] private BuildingInventoryGridUI fuelGrid;

    [Tooltip("연료 슬롯 바로 아래의 Filled Image.")]
    [SerializeField] private Image fuelSlotProgressFill;

    [Tooltip("선택 사항. 100% → 0%를 숫자로도 표시해.")]
    [SerializeField] private TMP_Text fuelProgressText;

    [SerializeField] private TMP_Text fuelHintText;

    [Header("Center - Power Graph")]
    [SerializeField] private PowerGraphUI powerGraph;

    [Header("Right - Player Inventory")]
    [SerializeField] private PlayerInventoryGridUI playerGrid;

    private BiomassBurner burner;
    private BuildingInventory fuelInventory;
    private PlayerInventory playerInventory;
    private GameObject targetBuilding;
    private float fuelMessageUntil;
    private int openedFrame = -1;

    public bool IsOpen =>
        root != null &&
        root.activeSelf;


    private void Awake()
    {
        if (closeButton != null)
        {
            closeButton.onClick.AddListener(Close);
        }

        if (root != null)
        {
            root.SetActive(false);
        }

        ResetFuelProgress();

        if (fuelHintText != null)
        {
            fuelHintText.text =
                "연료만 투입할 수 있어.";
        }
    }


    private void Update()
    {
        if (ItemOverlay.Blocking) return;
        if (!IsOpen)
        {
            return;
        }

        if (Time.frameCount == openedFrame)
        {
            return;
        }

        if (Input.GetKeyDown(KeyCode.Escape) ||
            Input.GetKeyDown(KeyCode.E))
        {
            Close();
            return;
        }

        if (Input.GetKeyDown(KeyCode.R) && burner != null &&
            burner.PowerNode != null && burner.PowerNode.Network != null)
        {
            burner.PowerNode.Network.TryRestart();
        }

        RefreshGeneratorState();
        RefreshFuelProgress();
    }


    public void Open(
        GameObject building,
        PlayerInventory targetPlayerInventory)
    {
        if (building == null ||
            targetPlayerInventory == null)
        {
            return;
        }

        BiomassBurner targetBurner =
            building.GetComponent<BiomassBurner>();

        if (targetBurner == null)
        {
            targetBurner =
                building.GetComponentInChildren<
                    BiomassBurner
                >(true);
        }

        if (targetBurner == null)
        {
            Debug.LogWarning(
                $"{building.name}에서 BiomassBurner를 찾지 못했어."
            );

            return;
        }

        if (!GameUIState.TryOpenModal(this))
        {
            return;
        }

        InventoryUI ordinaryInventoryUI =
            FindFirstObjectByType<InventoryUI>();

        if (ordinaryInventoryUI != null)
        {
            ordinaryInventoryUI.Close();
        }

        fuelMessageUntil = 0f;
        burner = targetBurner;
        targetBuilding = building;
        playerInventory = targetPlayerInventory;
        fuelInventory = burner.FuelInventory;

        if (fuelInventory == null)
        {
            Debug.LogWarning(
                $"{building.name}의 연료 BuildingInventory를 찾지 못했어."
            );

            GameUIState.CloseModal(this);

            burner = null;
            targetBuilding = null;
            playerInventory = null;

            return;
        }

        SetGeneratorName();

        if (fuelGrid != null)
        {
            fuelGrid.Bind(
                fuelInventory,
                MoveFuelStackToPlayer
            );
        }

        if (playerGrid != null)
        {
            playerGrid.Bind(
                playerInventory,
                MovePlayerStackToFuel
            );
        }

        if (powerGraph != null)
        {
            powerGraph.Bind(
                burner.PowerNode
            );
        }

        if (root != null)
        {
            root.SetActive(true);
        }

        openedFrame = Time.frameCount;

        RefreshGeneratorState();
        RefreshFuelProgress();
    }


    public void Close()
    {
        if (GameUIState.IsOwnedBy(this))
        {
            GameUIState.BlockPlayerInteractionForCurrentFrame();
        }

        if (fuelGrid != null)
        {
            fuelGrid.Unbind();
        }

        if (playerGrid != null)
        {
            playerGrid.Unbind();
        }

        if (powerGraph != null)
        {
            powerGraph.Unbind();
        }

        burner = null;
        fuelInventory = null;
        playerInventory = null;
        targetBuilding = null;

        ResetFuelProgress();

        if (root != null)
        {
            root.SetActive(false);
        }

        GameUIState.CloseModal(this);
    }


    private void SetGeneratorName()
    {
        if (generatorNameText == null)
        {
            return;
        }

        string displayName = "바이오매스 연소기";

        if (targetBuilding != null)
        {
            BuildingInstance instance =
                targetBuilding.GetComponent<
                    BuildingInstance
                >();

            if (instance != null &&
                instance.BuildingData != null)
            {
                displayName =
                    instance.BuildingData.DisplayName;
            }
        }

        generatorNameText.text = displayName;
    }


    private void RefreshGeneratorState()
    {
        if (burner == null)
        {
            return;
        }

        PowerNode node =
            burner.PowerNode;

        PowerNetwork network =
            node != null
                ? node.Network
                : null;

        string stateText;
        Color stateColor;

        if (node == null ||
            node.ConnectionCount <= 0)
        {
            stateText = "전력망 연결 안 됨";
            stateColor = stoppedColor;
        }
        else if (network != null && network.IsTripped)
        {
            stateText = "과부하 정지 · [R] 재가동";
            stateColor = stoppedColor;
        }
        else if (burner.IsBurning)
        {
            stateText = "발전 중";
            stateColor = runningColor;
        }
        else if (network != null &&
                 network.CurrentConsumption <= 0.001f)
        {
            stateText = "대기 중";
            stateColor = standbyColor;
        }
        else
        {
            stateText = "연료 없음";
            stateColor = stoppedColor;
        }

        if (fuelHintText != null && Time.unscaledTime >= fuelMessageUntil)
        {
            fuelHintText.text = network != null && network.IsTripped
                ? "부하를 줄이거나 발전 용량·연료를 확보한 뒤 R로 재가동해."
                : "연료만 투입할 수 있어.";
        }

        if (statusText != null)
        {
            statusText.color = stateColor;
            statusText.text =
                stateText;
        }

        if (statusLight != null)
        {
            statusLight.color =
                stateColor;
        }
    }


    private void RefreshFuelProgress()
    {
        if (burner == null)
        {
            ResetFuelProgress();
            return;
        }

        ItemData currentFuel =
            burner.CurrentFuelItem;

        float remaining =
            burner.RemainingBurnTime;

        float total =
            burner.CurrentFuelBurnDuration;

        float normalized =
            currentFuel != null &&
            total > 0f
                ? Mathf.Clamp01(
                    remaining / total
                )
                : 0f;

        if (fuelSlotProgressFill != null)
        {
            fuelSlotProgressFill.fillAmount =
                normalized;
        }

        if (fuelProgressText != null)
        {
            fuelProgressText.text =
                currentFuel != null
                    ? $"{Mathf.RoundToInt(normalized * 100f)}%"
                    : "";
        }
    }


    private void ResetFuelProgress()
    {
        if (fuelSlotProgressFill != null)
        {
            fuelSlotProgressFill.fillAmount = 0f;
        }

        if (fuelProgressText != null)
        {
            fuelProgressText.text = "";
        }
    }


    private void MoveFuelStackToPlayer(
        int slotIndex,
        ItemData itemType,
        int amount)
    {
        if (fuelInventory == null ||
            playerInventory == null ||
            amount <= 0)
        {
            return;
        }

        int removedAmount =
            fuelInventory.RemoveFromSlot(
                slotIndex,
                amount
            );

        if (removedAmount <= 0)
        {
            return;
        }

        playerInventory.AddItem(
            itemType,
            removedAmount
        );
    }


    private void MovePlayerStackToFuel(
        ItemData itemType,
        int amount)
    {
        if (burner == null ||
            fuelInventory == null ||
            playerInventory == null ||
            itemType == null ||
            amount <= 0)
        {
            return;
        }

        if (!burner.IsFuel(itemType))
        {
            if (fuelHintText != null)
            {
                fuelMessageUntil = Time.unscaledTime + 2f;
                fuelHintText.text =
                    $"{itemType.DisplayName}은(는) 연료로 사용할 수 없어.";
            }

            return;
        }

        int remainingAmount =
            fuelInventory.AddItem(
                itemType,
                amount
            );

        int movedAmount =
            amount - remainingAmount;

        if (movedAmount <= 0)
        {
            return;
        }

        if (!playerInventory.RemoveItem(
                itemType,
                movedAmount))
        {
            fuelInventory.RemoveItem(
                itemType,
                movedAmount
            );

            return;
        }

        if (fuelHintText != null)
        {
            fuelMessageUntil = Time.unscaledTime + 2f;
            float burnSeconds =
                burner.GetFuelBurnSeconds(
                    itemType
                );

            fuelHintText.text =
                $"{itemType.DisplayName} " +
                $"{movedAmount}개 투입 " +
                $"({burnSeconds:0.#}초/개)";
        }
    }


    private void OnDisable()
    {
        if (GameUIState.IsOwnedBy(this))
        {
            Close();
        }
    }
}

