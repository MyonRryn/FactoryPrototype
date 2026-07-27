using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "NewRecipe", menuName = "Factory Game/Recipe")]
public class RecipeData : ScriptableObject
{
    public string recipeId;
    public string recipeName;
    public MachineType machineType;
    public float craftTime = 1f;
    public List<ItemAmount> inputs = new List<ItemAmount>();
    public List<ItemAmount> outputs = new List<ItemAmount>();
    public int unlockTier;

    public bool AcceptsInput(ItemData item)
    {
        if (item == null || inputs == null)
        {
            return false;
        }

        for (int i = 0; i < inputs.Count; i++)
        {
            ItemAmount input = inputs[i];

            if (input == null || input.item == null || input.amount <= 0)
            {
                continue;
            }

            if (ItemDataIdentity.Same(input.item, item))
            {
                return true;
            }
        }

        return false;
    }
#if UNITY_EDITOR
    public void ApplyCompiledData(
        string newRecipeId,
        string newRecipeName,
        MachineType newMachineType,
        float newCraftTime,
        List<ItemAmount> newInputs,
        List<ItemAmount> newOutputs,
        int newUnlockTier
    )
    {
        recipeId = newRecipeId;
        recipeName = newRecipeName;
        machineType = newMachineType;
        craftTime = Mathf.Max(0.01f, newCraftTime);
        inputs = newInputs ?? new List<ItemAmount>();
        outputs = newOutputs ?? new List<ItemAmount>();
        unlockTier = Mathf.Max(0, newUnlockTier);
    }
#endif
}

public enum MachineType
{
    Manual,
    Miner,
    Refiner,
    Constructor,
    Assembler,
    Refinery,
    Workbench
}
