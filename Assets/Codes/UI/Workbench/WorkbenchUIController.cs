using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class WorkbenchUIController : MonoBehaviour
{
    [Header("Panel")]
    [SerializeField] private GameObject root;
    [SerializeField] private Button closeButton;

    [Header("Recipe List")]
    [SerializeField] private Transform recipeContent;
    [SerializeField] private WorkbenchRecipeEntryUI recipeEntryPrefab;

    [Header("Recipe Detail")]
    [SerializeField] private Image recipeIcon;
    [SerializeField] private TMP_Text recipeNameText;
    [SerializeField] private TMP_Text craftTimeText;
    [SerializeField] private TMP_Text outputText;
    [SerializeField] private Transform ingredientContent;
    [SerializeField] private WorkbenchIngredientRowUI ingredientRowPrefab;
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private HoldCraftButtonUI holdCraftButton;
    [SerializeField] private KeyCode autoCraftKey = KeyCode.Space;

    [Header("Player Inventory")]
    [SerializeField] private PlayerInventoryGridUI playerGrid;

    private readonly List<WorkbenchRecipeEntryUI> recipeEntries =
        new List<WorkbenchRecipeEntryUI>();

    private sealed class RecipeGroup
    {
        public string category;
        public int order;
        public readonly List<RecipeData> recipes = new List<RecipeData>();
        public readonly List<WorkbenchRecipeEntryUI> entries = new List<WorkbenchRecipeEntryUI>();
        public GameObject header;
        public TMP_Text title;
    }

    // Collapsed groups persist for the session, not in recipe data.
    private readonly List<RecipeGroup> recipeGroups = new List<RecipeGroup>();
    private readonly HashSet<string> collapsedCategories = new HashSet<string>(StringComparer.Ordinal);

    private readonly List<WorkbenchIngredientRowUI> ingredientRows =
        new List<WorkbenchIngredientRowUI>();

    private PlayerInventory playerInventory;
    private List<RecipeData> recipes = new List<RecipeData>();
    private int openedFrame = -1;

    public RecipeData SelectedRecipe { get; private set; }
    public bool IsOpen => root != null && root.activeSelf;

    private void Awake()
    {
        if (closeButton != null)
        {
            closeButton.onClick.AddListener(Close);
        }

        if (holdCraftButton != null)
        {
            holdCraftButton.Bind(this);
        }

        if (root != null)
        {
            root.SetActive(false);
        }

        ClearRecipeDetail();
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

        if (holdCraftButton != null &&
            Input.GetKeyDown(autoCraftKey))
        {
            holdCraftButton.ToggleAutoCraft();
        }
    }

    public void Open(
        IReadOnlyList<RecipeData> availableRecipes,
        PlayerInventory targetPlayerInventory
    )
    {
        if (targetPlayerInventory == null)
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

        UnsubscribeInventory();

        playerInventory = targetPlayerInventory;
        playerInventory.OnInventoryChanged += RefreshRecipeDetail;

        recipes.Clear();

        if (availableRecipes != null)
        {
            for (int i = 0; i < availableRecipes.Count; i++)
            {
                RecipeData recipe = availableRecipes[i];

                if (recipe == null ||
                    !recipe.CanCraftAt(MachineType.Workbench))
                {
                    continue;
                }

                recipes.Add(recipe);
            }
        }

        BuildRecipeList();

        if (playerGrid != null)
        {
            playerGrid.Bind(playerInventory);
        }

        if (root != null)
        {
            root.SetActive(true);
        }

        if (recipeContent != null)
        {
            var scroll = recipeContent.GetComponentInParent<ScrollRect>();
            if (scroll != null)
            {
                scroll.StopMovement();
                scroll.verticalNormalizedPosition = 1f;
            }
        }

        WorkbenchRecipeEntryUI firstVisible = recipeEntries.Find(entry =>
            entry != null && entry.gameObject.activeSelf);
        SelectRecipe(firstVisible != null ? firstVisible.Recipe :
            recipeEntries.Count == 0 && recipes.Count > 0 ? recipes[0] : null);
    }

    public void Close()
    {
        if (holdCraftButton != null)
        {
            holdCraftButton.StopHolding();
        }

        UnsubscribeInventory();

        if (playerGrid != null)
        {
            playerGrid.Unbind();
        }

        playerInventory = null;
        SelectedRecipe = null;

        if (root != null)
        {
            root.SetActive(false);
        }

        GameUIState.CloseModal(this);
    }

    public void SelectRecipe(RecipeData recipe)
    {
        SelectedRecipe = recipe;
        for (int i = 0; i < recipeEntries.Count; i++)
        {
            var row = recipeEntries[i];
            if (row != null && row.TryGetComponent(out MoteSurface surface))
                surface.SetSelected(row.Recipe == recipe);
        }

        if (holdCraftButton != null)
        {
            holdCraftButton.StopHolding();
        }

        RefreshRecipeDetail();
    }

    public bool CanCraftSelectedRecipe()
    {
        if (playerInventory == null ||
            !IsValidWorkbenchRecipe(SelectedRecipe))
        {
            return false;
        }

        return playerInventory.HasItems(SelectedRecipe.inputs);
    }

    public bool TryCraftSelectedRecipe()
    {
        if (!CanCraftSelectedRecipe())
        {
            return false;
        }

        bool crafted = playerInventory.TryExchangeItems(
            SelectedRecipe.inputs,
            SelectedRecipe.outputs
        );

        if (crafted)
        {
            AudioManager.Play(SoundType.CraftComplete);
            RefreshRecipeDetail();
        }

        return crafted;
    }

    private void BuildRecipeList()
    {
        foreach (var entry in recipeEntries)
        {
            if (entry == null) continue;
            entry.gameObject.SetActive(false);
            Destroy(entry.gameObject);
        }
        foreach (var group in recipeGroups)
        {
            if (group.header == null) continue;
            group.header.SetActive(false);
            Destroy(group.header);
        }

        recipeEntries.Clear();
        recipeGroups.Clear();
        if (recipeContent == null || recipeEntryPrefab == null) return;

        // Group by category first so an inconsistent categoryOrder never splits one header.
        var groups = new Dictionary<string, RecipeGroup>(StringComparer.Ordinal);
        foreach (var recipe in recipes)
        {
            string category = recipe.Category;
            if (!groups.TryGetValue(category, out var group))
            {
                group = new RecipeGroup { category = category, order = recipe.CategoryOrder };
                groups.Add(category, group);
                recipeGroups.Add(group);
            }
            group.order = Mathf.Min(group.order, recipe.CategoryOrder);
            group.recipes.Add(recipe);
        }

        recipeGroups.Sort((a, b) =>
        {
            int order = a.order.CompareTo(b.order);
            return order != 0 ? order : string.CompareOrdinal(a.category, b.category);
        });

        foreach (var group in recipeGroups)
        {
            group.recipes.Sort((a, b) =>
            {
                int order = a.DisplayOrder.CompareTo(b.DisplayOrder);
                return order != 0 ? order : string.CompareOrdinal(a.recipeId, b.recipeId);
            });
            CreateCategoryHeader(group);
            foreach (var recipe in group.recipes)
            {
                var entry = Instantiate(recipeEntryPrefab, recipeContent);
                entry.Bind(recipe, SelectRecipe);
                group.entries.Add(entry);
                recipeEntries.Add(entry);
            }
            RefreshCategory(group);
        }
    }

    private void CreateCategoryHeader(RecipeGroup group)
    {
        var header = new GameObject("Category - " + group.category,
            typeof(RectTransform), typeof(LayoutElement), typeof(MoteSurface), typeof(MoteButton));
        header.layer = recipeContent.gameObject.layer;
        header.transform.SetParent(recipeContent, false);
        var layout = header.GetComponent<LayoutElement>();
        layout.minHeight = 40;
        layout.preferredHeight = 44;
        layout.flexibleHeight = 0;

        var surface = header.GetComponent<MoteSurface>();
        surface.Style = MoteSurface.Kind.Button;
        var button = header.GetComponent<MoteButton>();
        button.targetGraphic = surface;
        button.onClick.AddListener(() =>
        {
            if (!collapsedCategories.Add(group.category))
                collapsedCategories.Remove(group.category);
            RefreshCategory(group);
            if (recipeContent is RectTransform rect)
                LayoutRebuilder.MarkLayoutForRebuild(rect);
        });

        var textObject = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.layer = header.layer;
        var textRect = (RectTransform)textObject.transform;
        textRect.SetParent(header.transform, false);
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(12, 0);
        textRect.offsetMax = new Vector2(-12, 0);

        var label = textObject.GetComponent<TextMeshProUGUI>();
        var theme = MoteTheme.Shared;
        if (theme != null && theme.font != null) label.font = theme.font;
        label.fontSize = theme != null ? theme.bodySize : 20;
        label.color = theme != null ? theme.ink : Color.white;
        label.alignment = TextAlignmentOptions.Left;
        label.enableWordWrapping = false;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.raycastTarget = false;
        group.header = header;
        group.title = label;
    }

    private void RefreshCategory(RecipeGroup group)
    {
        bool expanded = !collapsedCategories.Contains(group.category);
        if (group.title != null)
            group.title.text = (expanded ? "-  " : "+  ") + group.category;
        foreach (var entry in group.entries)
            if (entry != null) entry.gameObject.SetActive(expanded);
    }

    private void RefreshRecipeDetail()
    {
        ClearIngredientRows();

        if (!IsValidWorkbenchRecipe(SelectedRecipe))
        {
            ClearRecipeDetail();
            return;
        }

        if (recipeNameText != null)
        {
            recipeNameText.text = SelectedRecipe.recipeName;
        }

        if (recipeIcon != null)
        {
            Sprite icon = GetRecipeIcon(SelectedRecipe);
            recipeIcon.raycastTarget = true;
            ItemHover.Bind(recipeIcon.gameObject, SelectedRecipe.outputs?.Count > 0 ? SelectedRecipe.outputs[0].item : null);
            recipeIcon.sprite = icon;
            recipeIcon.gameObject.SetActive(icon != null);
        }

        if (craftTimeText != null)
        {
            craftTimeText.text =
                $"제작 시간: {SelectedRecipe.craftTime:0.##}초";
        }

        if (outputText != null)
        {
            var outputs = SelectedRecipe.outputs;
            if (outputs.Count == 1 && outputs[0]?.item != null &&
                outputs[0].item.DisplayName == SelectedRecipe.recipeName)
                outputText.text = $"제작 수량  ×{outputs[0].amount}";
            else
                outputText.text = BuildOutputText(outputs);
        }

        if (ingredientContent != null && ingredientRowPrefab != null)
        {
            for (int i = 0; i < SelectedRecipe.inputs.Count; i++)
            {
                ItemAmount input = SelectedRecipe.inputs[i];

                if (input == null ||
                    input.item == null ||
                    input.amount <= 0)
                {
                    continue;
                }

                WorkbenchIngredientRowUI row =
                    Instantiate(
                        ingredientRowPrefab,
                        ingredientContent
                    );

                int currentAmount = playerInventory != null
                    ? playerInventory.GetItemCount(
                        input.item
                    )
                    : 0;

                row.Bind(
                    input.item,
                    currentAmount,
                    input.amount
                );

                ingredientRows.Add(row);
            }
        }

        if (statusText != null)
        {
            bool ready = CanCraftSelectedRecipe();
            var theme = MoteTheme.Shared;
            if (theme != null)
                statusText.color = ready ? theme.success : theme.danger;
            statusText.text = ready
                ? "제작 가능"
                : "재료 부족";
        }
    }

    private void ClearRecipeDetail()
    {
        ClearIngredientRows();

        if (recipeIcon != null)
        {
            recipeIcon.sprite = null;
            recipeIcon.gameObject.SetActive(false);
        }

        if (recipeNameText != null)
        {
            recipeNameText.text = "레시피를 선택해";
        }

        if (craftTimeText != null)
        {
            craftTimeText.text = string.Empty;
        }

        if (outputText != null)
        {
            outputText.text = string.Empty;
        }

        if (statusText != null)
        {
            if (MoteTheme.Shared != null) statusText.color = MoteTheme.Shared.muted;
            statusText.text = recipes.Count == 0
                ? "작업대 레시피가 없어"
                : string.Empty;
        }
    }

    private void ClearIngredientRows()
    {
        for (int i = ingredientRows.Count - 1; i >= 0; i--)
        {
            if (ingredientRows[i] != null)
            {
                Destroy(ingredientRows[i].gameObject);
            }
        }

        ingredientRows.Clear();
    }

    private void UnsubscribeInventory()
    {
        if (playerInventory != null)
        {
            playerInventory.OnInventoryChanged -= RefreshRecipeDetail;
        }
    }

    private static bool IsValidWorkbenchRecipe(RecipeData recipe)
    {
        if (recipe == null ||
            !recipe.CanCraftAt(MachineType.Workbench) ||
            recipe.outputs == null ||
            recipe.outputs.Count == 0)
        {
            return false;
        }

        for (int i = 0; i < recipe.outputs.Count; i++)
        {
            ItemAmount output = recipe.outputs[i];

            if (output != null &&
                output.item != null &&
                output.amount > 0)
            {
                return true;
            }
        }

        return false;
    }

    private static Sprite GetRecipeIcon(RecipeData recipe)
    {
        if (recipe == null || recipe.outputs == null)
        {
            return null;
        }

        for (int i = 0; i < recipe.outputs.Count; i++)
        {
            ItemAmount output = recipe.outputs[i];

            if (output != null && output.item != null)
            {
                return output.item.icon;
            }
        }

        return null;
    }

    private static string BuildOutputText(
        IReadOnlyList<ItemAmount> outputs
    )
    {
        if (outputs == null)
        {
            return string.Empty;
        }

        StringBuilder builder = new StringBuilder();

        for (int i = 0; i < outputs.Count; i++)
        {
            ItemAmount output = outputs[i];

            if (output == null ||
                output.item == null ||
                output.amount <= 0)
            {
                continue;
            }

            if (builder.Length > 0)
            {
                builder.AppendLine();
            }

            builder.Append(output.item.DisplayName);
            builder.Append(" ×");
            builder.Append(output.amount);
        }

        return builder.ToString();
    }

    private void OnDisable()
    {
        if (GameUIState.IsOwnedBy(this))
        {
            Close();
        }
    }
}
