using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class WorkbenchRecipeEntryUI : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text nameText;

    private RecipeData recipe;
    public RecipeData Recipe => recipe;
    private Action<RecipeData> selected;

    private void Awake()
    {
        if (button == null)
        {
            button = GetComponent<Button>();
        }

        if (button != null)
        {
            button.onClick.AddListener(HandleClick);
        }
    }

    public void Bind(
        RecipeData recipeData,
        Action<RecipeData> onSelected
    )
    {
        ItemHover.Bind(gameObject, recipeData && recipeData.outputs?.Count > 0 ? recipeData.outputs[0].item : null);
        recipe = recipeData;
        selected = onSelected;

        if (nameText != null)
        {
            nameText.text = recipe != null
                ? recipe.recipeName
                : "알 수 없는 레시피";
        }

        if (iconImage != null)
        {
            Sprite icon = GetRecipeIcon(recipe);
            iconImage.sprite = icon;
            iconImage.gameObject.SetActive(icon != null);
        }
    }

    private void HandleClick()
    {
        if (recipe != null)
        {
            selected?.Invoke(recipe);
        }
    }

    private static Sprite GetRecipeIcon(RecipeData recipeData)
    {
        if (recipeData == null ||
            recipeData.outputs == null ||
            recipeData.outputs.Count == 0 ||
            recipeData.outputs[0] == null ||
            recipeData.outputs[0].item == null)
        {
            return null;
        }

        return recipeData.outputs[0].item.icon;
    }
}
