using TMPro;
using UnityEngine;

/// <summary>
/// 월드 오브젝트 위의 위치를 화면 UI 좌표로 바꿔 E 안내를 보여줘.
/// MainCanvas 바로 아래의 패널에 붙이는 구성을 권장해.
/// </summary>
[RequireComponent(typeof(RectTransform))]
[RequireComponent(typeof(CanvasGroup))]
public class InteractionPromptUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Canvas canvas;
    [SerializeField] private Camera worldCamera;
    [SerializeField] private RectTransform promptRect;
    [SerializeField] private TMP_Text promptText;

    [Header("Position")]
    [SerializeField] private Vector2 screenOffset = new Vector2(0f, 12f);
    [SerializeField] private Vector3 worldSpaceOffset = Vector3.zero;

    private CanvasGroup canvasGroup;

    private void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();

        if (promptRect == null)
        {
            promptRect = GetComponent<RectTransform>();
        }

        if (canvas == null)
        {
            canvas = GetComponentInParent<Canvas>();
        }

        if (worldCamera == null)
        {
            worldCamera = Camera.main;
        }

        SetVisible(false);
    }

    public void Show(Vector3 worldPosition, string message)
    {
        if (promptText != null)
        {
            promptText.text = message;
        }

        UpdatePosition(worldPosition);
        SetVisible(true);
    }

    public void Hide()
    {
        SetVisible(false);
    }

    private void UpdatePosition(Vector3 worldPosition)
    {
        if (promptRect == null || canvas == null)
        {
            return;
        }

        if (canvas.renderMode == RenderMode.WorldSpace)
        {
            promptRect.position = worldPosition + worldSpaceOffset;
            return;
        }

        Camera cameraForProjection = worldCamera != null
            ? worldCamera
            : Camera.main;

        Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(
            cameraForProjection,
            worldPosition
        );

        screenPoint += screenOffset;

        RectTransform canvasRect = canvas.transform as RectTransform;

        if (canvasRect == null)
        {
            promptRect.position = screenPoint;
            return;
        }

        Camera eventCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null
            : canvas.worldCamera;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
            canvasRect,
            screenPoint,
            eventCamera,
            out Vector2 localPoint
        ))
        {
            promptRect.position = canvasRect.TransformPoint(localPoint);
        }
    }

    private void SetVisible(bool visible)
    {
        if (canvasGroup == null)
        {
            canvasGroup = GetComponent<CanvasGroup>();
        }

        canvasGroup.alpha = visible ? 1f : 0f;
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;
    }
}
