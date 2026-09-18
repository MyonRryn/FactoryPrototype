using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "RecipeCatalog", menuName = "Factory Game/Recipe Catalog")]
public class RecipeCatalog : ScriptableObject
{
    [SerializeField] private List<RecipeData> recipes = new List<RecipeData>();

    public IReadOnlyList<RecipeData> Recipes => recipes;

#if UNITY_EDITOR
    public void SetRecipes(List<RecipeData> newRecipes)
    {
        recipes = newRecipes ?? new List<RecipeData>();
    }
#endif
}
