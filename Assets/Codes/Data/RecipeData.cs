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

    /// <summary>
    /// 이 레시피가 해당 아이템을 입력 재료로 사용하는지 확인해.
    /// </summary>
    public bool AcceptsInput(ItemType itemType)
    {
        if (inputs == null)
        {
            return false;
        }

        for (int i = 0; i < inputs.Count; i++)
        {
            ItemAmount input = inputs[i];

            if (input == null ||
                input.item == null ||
                input.amount <= 0)
            {
                continue;
            }

            if (input.item.TryGetLegacyItemType(out ItemType inputType) &&
                inputType == itemType)
            {
                return true;
            }
        }

        return false;
    }

#if UNITY_EDITOR
    public void ApplyCompiledData(
        string compiledRecipeId,
        string compiledRecipeName,
        MachineType compiledMachineType,
        float compiledCraftTime,
        List<ItemAmount> compiledInputs,
        List<ItemAmount> compiledOutputs,
        int compiledUnlockTier
    )
    {
        recipeId = compiledRecipeId == null ? string.Empty : compiledRecipeId.Trim();
        recipeName = compiledRecipeName == null ? string.Empty : compiledRecipeName.Trim();
        machineType = compiledMachineType;
        craftTime = Mathf.Max(0.01f, compiledCraftTime);
        inputs = compiledInputs != null
            ? new List<ItemAmount>(compiledInputs)
            : new List<ItemAmount>();
        outputs = compiledOutputs != null
            ? new List<ItemAmount>(compiledOutputs)
            : new List<ItemAmount>();
        unlockTier = Mathf.Max(0, compiledUnlockTier);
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
