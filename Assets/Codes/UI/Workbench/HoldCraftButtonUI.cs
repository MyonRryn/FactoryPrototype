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
    [Header("Progress Bar")]
    [SerializeField] private Image progressFill;
    [SerializeField] private TMP_Text progressText;

    private WorkbenchUIController controller;
    private bool isPointerHolding;
    private bool isAutoCrafting;
    private float elapsed;

    public bool IsAutoCrafting => isAutoCrafting;

    public void Bind(WorkbenchUIController owner)
    {
        controller = owner;
        StopHolding();
    }

    private void Update()
    {
        if (ItemOverlay.Blocking) return;
        if ((!isPointerHolding && !isAutoCrafting) || controller == null)
        {
            return;
        }

        RecipeData recipe = controller.SelectedRecipe;

        if (recipe == null)
        {
            StopHolding();
            return;
        }

        if (!controller.CanCraftSelectedRecipe())
        {
            elapsed = 0f;

            if (!isAutoCrafting)
            {
                StopPointerHolding();
            }
            else
            {
                RefreshVisual(Mathf.Max(0.01f, recipe.craftTime));
            }

            return;
        }

        float duration = Mathf.Max(0.01f, recipe.craftTime);
        elapsed += Time.unscaledDeltaTime;

        while (elapsed >= duration)
        {
            if (!controller.TryCraftSelectedRecipe())
            {
                elapsed = 0f;

                if (!isAutoCrafting)
                {
                    StopPointerHolding();
                }

                return;
            }

            elapsed -= duration;

            if (!controller.CanCraftSelectedRecipe())
            {
                elapsed = 0f;

                if (!isAutoCrafting)
                {
                    StopPointerHolding();
                }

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

        isPointerHolding = true;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        StopPointerHolding();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        StopPointerHolding();
    }

    public void ToggleAutoCraft()
    {
        if (controller == null || controller.SelectedRecipe == null)
        {
            return;
        }

        isAutoCrafting = !isAutoCrafting;
        elapsed = 0f;
        RefreshVisual(Mathf.Max(0.01f, controller.SelectedRecipe.craftTime));
    }

    public void StopHolding()
    {
        isPointerHolding = false;
        isAutoCrafting = false;
        elapsed = 0f;
        RefreshVisual(1f);
    }

    private void StopPointerHolding()
    {
        isPointerHolding = false;

        if (!isAutoCrafting)
        {
            elapsed = 0f;
        }

        RefreshVisual(
            controller != null && controller.SelectedRecipe != null
                ? Mathf.Max(0.01f, controller.SelectedRecipe.craftTime)
                : 1f
        );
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
            if (isAutoCrafting)
            {
                progressText.text = controller != null &&
                    controller.CanCraftSelectedRecipe()
                        ? "자동 제작 중"
                        : "자동 제작 대기";
            }
            else if (isPointerHolding && normalized > 0f)
            {
                progressText.text = "제작 중";
            }
            else
            {
                progressText.text = "길게 누르거나 Space";
            }
        }
    }
}
