using System.Collections.Generic;
using UnityEngine;

public class HubWorkbench : MonoBehaviour, IHubInteractable
{
    [Header("Recipes")]
    [SerializeField] private RecipeCatalog recipeCatalog;
    [SerializeField] private List<RecipeData> availableRecipes = new List<RecipeData>();

    [SerializeField] private WorkbenchUIController workbenchUI;

    public string InteractionName => "작업대";

    public void Interact(PlayerInventory playerInventory)
    {
        if (workbenchUI == null)
        {
            workbenchUI = FindFirstObjectByType<WorkbenchUIController>();
        }

        if (workbenchUI == null)
        {
            Debug.LogWarning("씬에 WorkbenchUIController가 없어.");
            return;
        }

        workbenchUI.Open(GetAvailableRecipes(), playerInventory);
    }

    private IReadOnlyList<RecipeData> GetAvailableRecipes()
    {
        if (availableRecipes != null && availableRecipes.Count > 0)
        {
            return availableRecipes;
        }

        if (recipeCatalog == null)
        {
            recipeCatalog = Resources.Load<RecipeCatalog>("MOTE/RecipeCatalog");
        }

        return recipeCatalog != null
            ? recipeCatalog.Recipes
            : availableRecipes;
    }
}
