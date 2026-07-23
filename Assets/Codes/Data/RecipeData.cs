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

    public int unlockTier = 0;

    /// <summary>
    /// 이 레시피가 해당 아이템을 입력 재료로 사용하는지 확인해.
    /// null 항목이나 수량이 0 이하인 항목은 입력 재료로 취급하지 않아.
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

            if (input.item.itemType == itemType)
            {
                return true;
            }
        }

        return false;
    }
}

public enum MachineType
{
    Manual, //맨손
    Miner, //채굴기
    Refiner, //제련기
    Constructor, //제작기
    Assembler, //조합기
    Refinery, //정제기
    Workbench //허브 작업대 - 기존 enum 직렬화 보존을 위해 마지막에 추가
}
