using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class HoldCraftButtonUI :
    MonoBehaviour,
    IPointerDownHandler,
    IPointerUpHandler,
    IPointerExitHandler
{
    [SerializeField] private Image progressFill;
    [SerializeField] private TMP_Text progressText;

    private WorkbenchUIController controller;
    private bool isHolding;
    private float elapsed;

    public void Bind(WorkbenchUIController owner)
    {
        controller = owner;
        StopHolding();
    }

    private void Update()
    {
        if (!isHolding || controller == null)
        {
            return;
        }

        RecipeData recipe = controller.SelectedRecipe;

        if (recipe == null ||
            !controller.CanCraftSelectedRecipe())
        {
            StopHolding();
            return;
        }

        float duration = Mathf.Max(0.01f, recipe.craftTime);
        elapsed += Time.unscaledDeltaTime;

        while (elapsed >= duration)
        {
            if (!controller.TryCraftSelectedRecipe())
            {
                StopHolding();
                return;
            }

            elapsed -= duration;

            if (!controller.CanCraftSelectedRecipe())
            {
                StopHolding();
                return;
            }
        }

        RefreshVisual(duration);
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (controller == null ||
            !controller.CanCraftSelectedRecipe())
        {
            return;
        }

        isHolding = true;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        StopHolding();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        StopHolding();
    }

    public void StopHolding()
    {
        isHolding = false;
        elapsed = 0f;
        RefreshVisual(1f);
    }

    private void RefreshVisual(float duration)
    {
        float normalized = duration > 0f
            ? Mathf.Clamp01(elapsed / duration)
            : 0f;

        if (progressFill != null)
        {
            progressFill.fillAmount = normalized;
        }

        if (progressText != null)
        {
            progressText.text = normalized > 0f
                ? $"{Mathf.CeilToInt(normalized * 100f)}%"
                : "길게 눌러 제작";
        }
    }
}
