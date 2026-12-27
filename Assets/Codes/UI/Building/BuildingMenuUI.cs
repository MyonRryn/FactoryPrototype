using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class BuildingMenuUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject root;
    [SerializeField] private BuildingPlacer buildingPlacer;
    [SerializeField] private PowerConnectionController powerConnectionController;

    [Header("Left Category Area")]
    [Tooltip("왼쪽 세로 카테고리 목록의 Content를 연결해.")]
    [SerializeField] private Transform categoryContainer;
    [SerializeField] private BuildingCategoryButtonUI categoryButtonPrefab;

    [Header("Right Building Area")]
    [Tooltip("오른쪽 건물 그리드의 Content를 연결해.")]
    [SerializeField] private Transform buildingContainer;
    [SerializeField] private BuildingEntryButtonUI buildingButtonPrefab;
    [SerializeField] private TMP_Text selectedCategoryText;
    [SerializeField] private GameObject emptyCategoryMessage;

    [Header("Input")]
    [SerializeField] private KeyCode toggleKey = KeyCode.Q;

    private readonly List<BuildingCategoryButtonUI> categoryButtons =
        new List<BuildingCategoryButtonUI>();
    private readonly List<BuildingEntryButtonUI> buildingButtons =
        new List<BuildingEntryButtonUI>();
    private readonly List<BuildingData> buildings = new List<BuildingData>();

    private string selectedCategory = string.Empty;

    public bool IsOpen => root != null && root.activeSelf;
    public string SelectedCategory => selectedCategory;

    private void Awake()
    {
        if (root == null)
        {
            Debug.LogWarning(
                "BuildingMenuUI의 Root가 연결되어 있지 않아. 항상 활성화된 컨트롤러의 자식 패널을 연결해야 해.",
                this
            );
        }
        else
        {
            root.SetActive(false);
        }

        ReloadBuildings();
    }

    private void OnEnable()
    {
        ResearchProgression.OnProgressChanged += HandleResearchProgressChanged;
    }

    private void OnDisable()
    {
        ResearchProgression.OnProgressChanged -= HandleResearchProgressChanged;

        if (GameUIState.IsOwnedBy(this))
        {
            GameUIState.CloseModal(this);
        }
    }

    private void Update()
    {
        if (ItemOverlay.Blocking) return;
        if (IsOpen && Input.GetKeyDown(KeyCode.Escape))
        {
            Close();
            return;
        }

        if (!Input.GetKeyDown(toggleKey))
        {
            return;
        }

        if (IsOpen)
        {
            Close();
        }
        else
        {
            Open();
        }
    }

#if UNITY_EDITOR
    private bool previewOnly;

    public void OpenPreview()
    {
        previewOnly = true;
        try { Open(); }
        finally { if (!IsOpen) previewOnly = false; }
    }
#endif

    public void Open()
    {
        if (Application.isPlaying && !WorldLayerController.IsReady) return;
        if (root == null)
        {
            return;
        }

        if (!GameUIState.TryOpenModal(this))
        {
            return;
        }

        // 일반 인벤토리는 모달 소유자가 아니므로 Q 창을 열 때 직접 닫아.
        InventoryUI inventoryUI = FindFirstObjectByType<InventoryUI>();
        if (inventoryUI != null)
        {
            inventoryUI.Close();
        }

#if UNITY_EDITOR
        if (!previewOnly)
#endif
        {
            if (buildingPlacer != null)
            {
                buildingPlacer.CancelCurrentMode();
            }

            if (powerConnectionController != null &&
                powerConnectionController.IsConnectionMode)
            {
                powerConnectionController.EndConnectionMode();
            }
        }

        ReloadBuildings();
        root.SetActive(true);
        BuildCategoryButtons();

        string categoryToShow = FindValidCategory(selectedCategory);

        if (string.IsNullOrEmpty(categoryToShow) && categoryButtons.Count > 0)
        {
            categoryToShow = categoryButtons[0].Category;
        }

        ShowCategory(categoryToShow);
    }

    public void Close()
    {
#if UNITY_EDITOR
        previewOnly = false;
#endif
        if (root != null)
        {
            root.SetActive(false);
        }

        GameUIState.CloseModal(this);
    }

    private void HandleResearchProgressChanged()
    {
        if (!IsOpen)
        {
            return;
        }

        ReloadBuildings();
        BuildCategoryButtons();

        string categoryToShow = FindValidCategory(selectedCategory);

        if (string.IsNullOrEmpty(categoryToShow) && categoryButtons.Count > 0)
        {
            categoryToShow = categoryButtons[0].Category;
        }

        ShowCategory(categoryToShow);
    }

    private void ReloadBuildings()
    {
        buildings.Clear();

        BuildingCatalog catalog = Resources.Load<BuildingCatalog>("MOTE/BuildingCatalog");

        if (catalog == null || catalog.Buildings == null)
        {
            return;
        }

        for (int i = 0; i < catalog.Buildings.Count; i++)
        {
            BuildingData building = catalog.Buildings[i];

#if UNITY_EDITOR
            if (previewOnly && building != null)
            {
                buildings.Add(building);
                continue;
            }
#endif
            if (building != null &&
                BuildingPlacer.IsLadderRecipe(building) == WorldLayerController.IsSurface &&
                ResearchProgression.IsBuildingUnlocked(building))
            {
                buildings.Add(building);
            }
        }

        buildings.Sort(CompareBuildings);
    }

    private static int CompareBuildings(BuildingData left, BuildingData right)
    {
        int categoryOrderCompare = left.CategoryOrder.CompareTo(right.CategoryOrder);

        if (categoryOrderCompare != 0)
        {
            return categoryOrderCompare;
        }

        int categoryCompare = string.Compare(
            left.Category,
            right.Category,
            StringComparison.CurrentCulture
        );

        if (categoryCompare != 0)
        {
            return categoryCompare;
        }

        int orderCompare = left.DisplayOrder.CompareTo(right.DisplayOrder);

        return orderCompare != 0
            ? orderCompare
            : string.Compare(left.DisplayName, right.DisplayName, StringComparison.CurrentCulture);
    }

    private void BuildCategoryButtons()
    {
        ClearCategoryButtons();

        if (categoryButtonPrefab == null || categoryContainer == null)
        {
            return;
        }

        HashSet<string> categories = new HashSet<string>();

        for (int i = 0; i < buildings.Count; i++)
        {
            string category = buildings[i].Category;

            if (string.IsNullOrWhiteSpace(category) || !categories.Add(category))
            {
                continue;
            }

            BuildingCategoryButtonUI button =
                Instantiate(categoryButtonPrefab, categoryContainer);
            button.Bind(category, ShowCategory);
            categoryButtons.Add(button);
        }
    }

    private void ShowCategory(string category)
    {
        selectedCategory = category ?? string.Empty;
        ClearBuildingButtons();
        RefreshCategoryButtonStates();

        if (selectedCategoryText != null)
        {
            selectedCategoryText.text = selectedCategory;
        }

        if (buildingButtonPrefab == null || buildingContainer == null)
        {
            SetEmptyState(true);
            return;
        }

        int createdCount = 0;

        for (int i = 0; i < buildings.Count; i++)
        {
            BuildingData building = buildings[i];

            if (!string.Equals(
                    building.Category,
                    selectedCategory,
                    StringComparison.CurrentCulture
                ))
            {
                continue;
            }

            BuildingEntryButtonUI button =
                Instantiate(buildingButtonPrefab, buildingContainer);
            button.Bind(building, SelectBuilding);
            if (BuildingPlacer.IsLadderRecipe(building) && buildingPlacer != null && buildingPlacer.HasPlacedLadder)
                button.SetUnavailable("사다리 (설치 완료)");
            buildingButtons.Add(button);
            createdCount++;
        }

        SetEmptyState(createdCount == 0);
    }

    private void RefreshCategoryButtonStates()
    {
        for (int i = 0; i < categoryButtons.Count; i++)
        {
            BuildingCategoryButtonUI button = categoryButtons[i];

            if (button == null)
            {
                continue;
            }

            bool selected = string.Equals(
                button.Category,
                selectedCategory,
                StringComparison.CurrentCulture
            );
            button.SetSelected(selected);
        }
    }

    private string FindValidCategory(string category)
    {
        if (string.IsNullOrEmpty(category))
        {
            return string.Empty;
        }

        for (int i = 0; i < categoryButtons.Count; i++)
        {
            if (categoryButtons[i] != null &&
                string.Equals(
                    categoryButtons[i].Category,
                    category,
                    StringComparison.CurrentCulture
                ))
            {
                return categoryButtons[i].Category;
            }
        }

        return string.Empty;
    }

    private void SetEmptyState(bool isEmpty)
    {
        if (emptyCategoryMessage != null)
        {
            emptyCategoryMessage.SetActive(isEmpty);
        }
    }

    private void SelectBuilding(BuildingData building)
    {
#if UNITY_EDITOR
        if (previewOnly) return;
#endif
        if (building == null)
        {
            return;
        }

        Close();

        if (string.Equals(
                building.BuildingId,
                "power_line",
                StringComparison.OrdinalIgnoreCase
            ))
        {
            if (buildingPlacer != null)
            {
                buildingPlacer.CancelCurrentMode();
            }

            if (powerConnectionController != null)
            {
                powerConnectionController.BeginConnectionMode();
            }
            else
            {
                Debug.LogWarning(
                    "BuildingMenuUI의 Power Connection Controller가 연결되어 있지 않아.",
                    this
                );
            }

            return;
        }

        if (powerConnectionController != null &&
            powerConnectionController.IsConnectionMode)
        {
            powerConnectionController.EndConnectionMode();
        }

        if (buildingPlacer != null)
        {
            buildingPlacer.StartBuildMode(building);
        }
    }

    private void ClearCategoryButtons()
    {
        for (int i = 0; i < categoryButtons.Count; i++)
        {
            if (categoryButtons[i] != null)
            {
                Destroy(categoryButtons[i].gameObject);
            }
        }

        categoryButtons.Clear();
    }

    private void ClearBuildingButtons()
    {
        for (int i = 0; i < buildingButtons.Count; i++)
        {
            if (buildingButtons[i] != null)
            {
                Destroy(buildingButtons[i].gameObject);
            }
        }

        buildingButtons.Clear();
    }
}



