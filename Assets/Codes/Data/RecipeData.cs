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
    Manual, //맨손
    Miner, //채굴기
    Refiner, //제련기
    Constructor, //제작기
    Assembler, //조합기
    Refinery //정제기
}