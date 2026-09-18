using System;
using System.Collections.Generic;
using UnityEngine;

public class HubWorkbench : ProximityInteractableBehaviour, IHubInteractable
{
    [Header("Legacy / Extra Recipes")]
    [Tooltip("예전 프리팹 호환 및 작업대에만 임시로 추가할 레시피용이야. 기본 레시피는 RecipeCatalog에서 자동으로 불러와.")]
    [SerializeField]
    private List<RecipeData> availableRecipes =
        new List<RecipeData>();

    [SerializeField] private WorkbenchUIController workbenchUI;

    private readonly List<RecipeData> resolvedRecipes =
        new List<RecipeData>();

    public override string InteractionName => "작업대";

    public override void Interact(PlayerInventory playerInventory)
    {
        if (workbenchUI == null)
        {
            workbenchUI =
                FindFirstObjectByType<WorkbenchUIController>();
        }

        if (workbenchUI == null)
        {
            Debug.LogWarning("씬에 WorkbenchUIController가 없어.");
            return;
        }

        RebuildAvailableRecipes();
        workbenchUI.Open(resolvedRecipes, playerInventory);
    }

    private void RebuildAvailableRecipes()
    {
        resolvedRecipes.Clear();

        RecipeCatalog catalog =
            Resources.Load<RecipeCatalog>("MOTE/RecipeCatalog");

        if (catalog != null && catalog.Recipes != null)
        {
            IReadOnlyList<RecipeData> catalogRecipes = catalog.Recipes;

            for (int i = 0; i < catalogRecipes.Count; i++)
            {
                RecipeData recipe = catalogRecipes[i];

                if (recipe == null ||
                    !recipe.CanCraftAt(MachineType.Workbench))
                {
                    continue;
                }

                AddRecipeIfMissing(recipe);
            }
        }
        else
        {
            Debug.LogWarning(
                "RecipeCatalog을 Resources/MOTE/RecipeCatalog에서 찾지 못했어. " +
                "HubWorkbench의 기존 availableRecipes만 사용해."
            );
        }

        // 기존 프리팹에 직접 넣어둔 레시피도 호환용으로 병합해.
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

                AddRecipeIfMissing(recipe);
            }
        }
    }

    private void AddRecipeIfMissing(RecipeData recipe)
    {
        if (recipe == null)
        {
            return;
        }

        for (int i = 0; i < resolvedRecipes.Count; i++)
        {
            if (IsSameRecipe(resolvedRecipes[i], recipe))
            {
                return;
            }
        }

        resolvedRecipes.Add(recipe);
    }

    private static bool IsSameRecipe(RecipeData a, RecipeData b)
    {
        if (ReferenceEquals(a, b))
        {
            return true;
        }

        if (a == null || b == null)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(a.recipeId) &&
            !string.IsNullOrWhiteSpace(b.recipeId))
        {
            return string.Equals(
                a.recipeId.Trim(),
                b.recipeId.Trim(),
                StringComparison.OrdinalIgnoreCase
            );
        }

        return false;
    }
}
