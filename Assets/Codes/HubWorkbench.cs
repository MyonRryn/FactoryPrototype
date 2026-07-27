using System.Collections.Generic;
using UnityEngine;

public class HubWorkbench : ProximityInteractableBehaviour, IHubInteractable
{
    [SerializeField]
    private List<RecipeData> availableRecipes =
        new List<RecipeData>();

    [SerializeField] private WorkbenchUIController workbenchUI;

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

        workbenchUI.Open(availableRecipes, playerInventory);
    }
}
