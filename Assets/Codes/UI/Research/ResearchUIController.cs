using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class ResearchUIController : MonoBehaviour
{
    [Header("Panel")]
    [SerializeField] private GameObject root;
    [SerializeField] private Button closeButton;

    [Header("Left Tier List")]
    [SerializeField] private Transform tierContainer;
    [SerializeField] private ResearchTierButtonUI tierButtonPrefab;

    [Header("Top Research List")]
    [SerializeField] private Transform researchContainer;
    [SerializeField] private ResearchEntryButtonUI researchButtonPrefab;

    [Header("Research Detail")]
    [SerializeField] private Image researchIcon;
    [SerializeField] private TMP_Text researchNameText;
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private TMP_Text rechargeTimeText;
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private Transform requirementContainer;
    [SerializeField] private ResearchRequirementSlotUI requirementSlotPrefab;
    [SerializeField] private Button researchButton;
    [SerializeField] private TMP_Text researchButtonText;

    [Header("Player Inventory")]
    [SerializeField] private PlayerInventoryGridUI playerGrid;

    [Header("Debug")]
    [SerializeField] private bool resetResearchProgressOnPlay;

    private readonly List<ResearchTierButtonUI> tierButtons =
        new List<ResearchTierButtonUI>();
    private readonly List<ResearchEntryButtonUI> researchButtons =
        new List<ResearchEntryButtonUI>();
    private readonly List<ResearchRequirementSlotUI> requirementSlots =
        new List<ResearchRequirementSlotUI>();

    private ResearchStation station;
    private PlayerInventory playerInventory;
    private ResearchData selectedResearch;
    private int selectedTier = 1;
    private float nextTimerRefresh;
    private int openedFrame = -1;

    public bool IsOpen => root != null && root.activeSelf;

    private void Awake()
    {
        #if UNITY_EDITOR
            if (resetResearchProgressOnPlay)
            {
                ResearchProgression.ResetProgressForDebug();
            }
        #endif
        if (closeButton != null)
        {
            closeButton.onClick.AddListener(Close);
        }

        if (researchButton != null)
        {
            researchButton.onClick.AddListener(HandleResearchButton);
        }

        if (root != null)
        {
            root.SetActive(false);
        }

        ClearDetail();
    }

    private void Update()
    {
        if (ItemOverlay.Blocking) return;
        if (!IsOpen)
        {
            return;
        }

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

        if (Time.unscaledTime >= nextTimerRefresh)
        {
            nextTimerRefresh = Time.unscaledTime + 0.2f;
            RefreshStatusOnly();
        }
    }

    public void Open(
        ResearchStation targetStation,
        PlayerInventory targetPlayerInventory
    )
    {
        if (targetStation == null || targetPlayerInventory == null)
        {
            return;
        }

        if (!GameUIState.TryOpenModal(this))
        {
            return;
        }

        openedFrame = Time.frameCount;

        InventoryUI ordinaryInventoryUI =
            FindFirstObjectByType<InventoryUI>();

        if (ordinaryInventoryUI != null)
        {
            ordinaryInventoryUI.Close();
        }

        Unsubscribe();

        station = targetStation;
        playerInventory = targetPlayerInventory;
        station.OnStationChanged += RefreshAll;
        playerInventory.OnInventoryChanged += RefreshAll;
        ResearchProgression.OnProgressChanged += RefreshAll;

        if (playerGrid != null)
        {
            playerGrid.Bind(
                playerInventory,
                HandlePlayerInventoryStackClicked
            );
        }

        if (root != null)
        {
            root.SetActive(true);
        }

        BuildTierButtons();

        List<int> tiers = station.GetAvailableTiers();

        if (tiers.Count > 0 && !tiers.Contains(selectedTier))
        {
            selectedTier = tiers[0];
        }

        SelectTier(selectedTier);
        nextTimerRefresh = 0f;
    }

    public void Close()
    {
        Unsubscribe();

        if (playerGrid != null)
        {
            playerGrid.Unbind();
        }

        station = null;
        playerInventory = null;
        selectedResearch = null;

        ClearTierButtons();
        ClearResearchButtons();
        ClearRequirementSlots();
        ClearDetail();

        if (root != null)
        {
            root.SetActive(false);
        }

        GameUIState.CloseModal(this);
    }

    private void SelectTier(int tier)
    {
        if (station == null || !ResearchProgression.IsTierUnlocked(tier))
        {
            return;
        }

        selectedTier = tier;
        RefreshTierButtonStates();
        BuildResearchButtons();

        IReadOnlyList<ResearchData> researches =
            station.GetResearchesForTier(selectedTier);

        SelectResearch(researches.Count > 0 ? researches[0] : null);
    }

    private void SelectResearch(ResearchData research)
    {
        selectedResearch = research;
        RefreshResearchButtonStates();
        RefreshDetail();
    }

    private void BuildTierButtons()
    {
        ClearTierButtons();

        if (station == null ||
            tierContainer == null ||
            tierButtonPrefab == null)
        {
            return;
        }

        List<int> tiers = station.GetAvailableTiers();

        for (int i = 0; i < tiers.Count; i++)
        {
            ResearchTierButtonUI button =
                Instantiate(tierButtonPrefab, tierContainer);

            button.Bind(tiers[i], SelectTier);
            tierButtons.Add(button);
        }

        RefreshTierButtonStates();
    }

    private void BuildResearchButtons()
    {
        ClearResearchButtons();

        if (station == null ||
            researchContainer == null ||
            researchButtonPrefab == null)
        {
            return;
        }

        IReadOnlyList<ResearchData> researches =
            station.GetResearchesForTier(selectedTier);

        for (int i = 0; i < researches.Count; i++)
        {
            ResearchEntryButtonUI button =
                Instantiate(researchButtonPrefab, researchContainer);

            button.Bind(researches[i], SelectResearch);
            researchButtons.Add(button);
        }

        RefreshResearchButtonStates();
    }

    private void RefreshAll()
    {
        if (!IsOpen)
        {
            return;
        }

        BuildTierButtons();
        BuildResearchButtons();
        RefreshDetail();
    }

    private void RefreshDetail()
    {
        ClearRequirementSlots();

        if (selectedResearch == null || station == null)
        {
            ClearDetail();
            return;
        }

        if (researchIcon != null)
        {
            researchIcon.sprite = selectedResearch.Icon;
            researchIcon.gameObject.SetActive(
                selectedResearch.Icon != null
            );
        }

        if (researchNameText != null)
        {
            researchNameText.text = selectedResearch.DisplayName;
        }

        if (descriptionText != null)
        {
            descriptionText.text = selectedResearch.Description;
        }

        if (requirementContainer != null &&
            requirementSlotPrefab != null &&
            selectedResearch.Requirements != null)
        {
            for (int i = 0;
                 i < selectedResearch.Requirements.Count;
                 i++)
            {
                ItemAmount requirement =
                    selectedResearch.Requirements[i];

                if (requirement == null ||
                    requirement.item == null ||
                    requirement.amount <= 0)
                {
                    continue;
                }

                ItemData item = requirement.item;
                ItemData itemType = item;
                int deposited = station.GetDepositedAmount(
                    selectedResearch,
                    itemType
                );

                ResearchRequirementSlotUI slot = Instantiate(
                    requirementSlotPrefab,
                    requirementContainer
                );

                slot.Bind(
                    item,
                    deposited,
                    requirement.amount,
                    () => HandleRequirementClicked(itemType)
                );

                requirementSlots.Add(slot);
            }
        }

        RefreshStatusOnly();
    }

    private void RefreshStatusOnly()
    {
        if (station == null || selectedResearch == null)
        {
            return;
        }

        if (rechargeTimeText != null)
        {
            if (station.IsMovingToRechargeDock)
            {
                rechargeTimeText.text = "재충전 위치로 이동 중";
            }
            else if (station.IsRecharging)
            {
                rechargeTimeText.text =
                    "재충전 남은 시간: " +
                    ResearchStation.FormatTime(
                        station.RechargeRemaining
                    );
            }
            else
            {
                rechargeTimeText.text =
                    "연구 후 재충전: " +
                    ResearchStation.FormatTime(
                        selectedResearch.RechargeSeconds
                    );
            }
        }

        if (statusText != null)
        {
            statusText.text = station.GetResearchStatus(
                selectedResearch
            );
        }

        bool completed = ResearchProgression.IsCompleted(
            selectedResearch.ResearchId
        );
        bool canResearch = station.CanResearch(selectedResearch);

        if (researchButton != null)
        {
            researchButton.interactable = canResearch;
        }

        if (researchButtonText != null)
        {
            if (completed)
            {
                researchButtonText.text = "연구 완료";
            }
            else if (station.IsRecharging)
            {
                researchButtonText.text = "재충전 중";
            }
            else
            {
                researchButtonText.text = "연구";
            }
        }

        RefreshResearchButtonStates();
    }

    private void HandlePlayerInventoryStackClicked(
        ItemData itemType,
        int stackAmount
    )
    {
        if (station == null || selectedResearch == null)
        {
            return;
        }

        if (station.TryDepositFromPlayer(
                selectedResearch,
                itemType,
                stackAmount,
                playerInventory
            ))
        {
            RefreshDetail();
        }
    }

    private void HandleRequirementClicked(ItemData itemType)
    {
        if (station == null || selectedResearch == null)
        {
            return;
        }

        if (station.TryWithdrawToPlayer(
                selectedResearch,
                itemType,
                playerInventory
            ))
        {
            RefreshDetail();
        }
    }

    private void HandleResearchButton()
    {
        if (station == null || selectedResearch == null)
        {
            return;
        }

        if (station.TryCompleteResearch(selectedResearch))
        {
            BuildTierButtons();
            BuildResearchButtons();
            RefreshDetail();
        }
    }

    private void RefreshTierButtonStates()
    {
        for (int i = 0; i < tierButtons.Count; i++)
        {
            ResearchTierButtonUI button = tierButtons[i];

            if (button != null)
            {
                button.RefreshState(button.Tier == selectedTier);
            }
        }
    }

    private void RefreshResearchButtonStates()
    {
        for (int i = 0; i < researchButtons.Count; i++)
        {
            ResearchEntryButtonUI button = researchButtons[i];

            if (button != null)
            {
                button.RefreshState(
                    button.Research == selectedResearch
                );
            }
        }
    }

    private void ClearTierButtons()
    {
        for (int i = tierButtons.Count - 1; i >= 0; i--)
        {
            if (tierButtons[i] != null)
            {
                Destroy(tierButtons[i].gameObject);
            }
        }

        tierButtons.Clear();
    }

    private void ClearResearchButtons()
    {
        for (int i = researchButtons.Count - 1; i >= 0; i--)
        {
            if (researchButtons[i] != null)
            {
                Destroy(researchButtons[i].gameObject);
            }
        }

        researchButtons.Clear();
    }

    private void ClearRequirementSlots()
    {
        for (int i = requirementSlots.Count - 1; i >= 0; i--)
        {
            if (requirementSlots[i] != null)
            {
                Destroy(requirementSlots[i].gameObject);
            }
        }

        requirementSlots.Clear();
    }

    private void ClearDetail()
    {
        ClearRequirementSlots();

        if (researchIcon != null)
        {
            researchIcon.sprite = null;
            researchIcon.gameObject.SetActive(false);
        }

        if (researchNameText != null)
        {
            researchNameText.text = "연구를 선택해";
        }

        if (descriptionText != null)
        {
            descriptionText.text = string.Empty;
        }

        if (rechargeTimeText != null)
        {
            rechargeTimeText.text = string.Empty;
        }

        if (statusText != null)
        {
            statusText.text = string.Empty;
        }

        if (researchButton != null)
        {
            researchButton.interactable = false;
        }

        if (researchButtonText != null)
        {
            researchButtonText.text = "연구";
        }
    }

    private void Unsubscribe()
    {
        if (station != null)
        {
            station.OnStationChanged -= RefreshAll;
        }

        if (playerInventory != null)
        {
            playerInventory.OnInventoryChanged -= RefreshAll;
        }

        ResearchProgression.OnProgressChanged -= RefreshAll;
    }

    private void OnDisable()
    {
        if (GameUIState.IsOwnedBy(this))
        {
            Close();
        }
    }
}
