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
}

public enum MachineType
{
    Manual,       // 손 제작
    Miner,        // 채굴기
    Furnace,      // 제련기
    Constructor,  // 제작기
    Assembler,    // 조립기
    Refinery      // 정제기
}