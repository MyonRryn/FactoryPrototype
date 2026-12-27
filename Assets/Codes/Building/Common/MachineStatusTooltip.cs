using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// One shared overlay and scheduler for all installed machines.
[DisallowMultipleComponent]
public sealed class MachineStatusTooltip : MonoBehaviour
{
    private const float RefreshSeconds = .2f;
    private readonly List<MachineStatusIndicator> indicators = new List<MachineStatusIndicator>();
    private BuildingPlacer placer;
    private InventoryUI inventory;
    private float nextRefresh;
    private Canvas canvas;
    private RectTransform root, tip;
    private TextMeshProUGUI label;
    private string lastText;
    private Color lastColor;

    private void Awake()
    {
        placer = GetComponent<BuildingPlacer>();
        inventory = FindFirstObjectByType<InventoryUI>(FindObjectsInactive.Include);
    }

    internal void Register(MachineStatusIndicator indicator) => indicators.Add(indicator);
    internal void Unregister(MachineStatusIndicator indicator) => indicators.Remove(indicator);

    private void LateUpdate()
    {
        if (placer == null || !placer.isActiveAndEnabled)
        {
            foreach (var indicator in indicators)
                if (indicator != null) indicator.Refresh(false, false);
            Hide();
            return;
        }

        bool show = !placer.IsBuildMode && !placer.IsDismantleMode;
        bool sample = Time.unscaledTime >= nextRefresh;
        if (sample) nextRefresh = Time.unscaledTime + RefreshSeconds;
        for (int i = indicators.Count - 1; i >= 0; i--)
        {
            if (indicators[i] == null) indicators.RemoveAt(i);
            else indicators[i].Refresh(show, sample);
        }

        if (!show || GameUIState.IsModalOpen || (inventory != null && inventory.IsOpen) ||
            (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()))
        {
            Hide();
            return;
        }

        Camera camera = Camera.main;
        if (camera == null)
        {
            Hide();
            return;
        }

        // MOTE's world grid is on the XY plane. Convert the mouse once, not once per machine.
        Ray ray = camera.ScreenPointToRay(Input.mousePosition);
        var plane = new Plane(Vector3.forward, Vector3.zero);
        if (!plane.Raycast(ray, out float distance))
        {
            Hide();
            return;
        }
        Vector2 world = ray.GetPoint(distance);
        for (int i = indicators.Count - 1; i >= 0; i--)
        {
            MachineStatusIndicator indicator = indicators[i];
            if (!indicator.Contains(world)) continue;
            Show(indicator.CurrentStatus.Reason, indicator.StatusColor);
            return;
        }
        Hide();
    }

    private void BuildOverlay()
    {
        var overlay = new GameObject("Machine Status Tooltip", typeof(RectTransform),
            typeof(Canvas), typeof(CanvasScaler));
        canvas = overlay.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30990; // below the existing item overlay
        canvas.pixelPerfect = true;
        root = (RectTransform)overlay.transform;
        var scaler = overlay.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = .5f;

        tip = (RectTransform)new GameObject("Status Reason", typeof(RectTransform),
            typeof(CanvasRenderer)).transform;
        tip.SetParent(root, false);
        tip.anchorMin = tip.anchorMax = new Vector2(.5f, .5f);
        tip.pivot = new Vector2(0f, 1f);
        var surface = tip.gameObject.AddComponent<MoteSurface>();
        surface.Style = MoteSurface.Kind.Tooltip;
        surface.raycastTarget = false;

        label = new GameObject("Reason", typeof(RectTransform), typeof(CanvasRenderer))
            .AddComponent<TextMeshProUGUI>();
        label.rectTransform.SetParent(tip, false);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = new Vector2(12f, 4f);
        label.rectTransform.offsetMax = new Vector2(-12f, -4f);
        MoteTheme theme = MoteTheme.Shared;
        if (theme != null && theme.font != null) label.font = theme.font;
        label.fontSize = 20;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        tip.gameObject.SetActive(false);
    }

    private void Show(string reason, Color color)
    {
        if (canvas == null) BuildOverlay();
        if (lastText != reason || lastColor != color)
        {
            lastText = reason;
            lastColor = color;
            label.text = reason;
            label.color = color;
            Vector2 preferred = label.GetPreferredValues(reason);
            tip.sizeDelta = new Vector2(Mathf.Max(100, preferred.x + 24), Mathf.Max(36, preferred.y + 12));
        }
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(root, Input.mousePosition,
            null, out Vector2 local))
        {
            Hide();
            return;
        }
        Rect bounds = root.rect;
        tip.anchoredPosition = new Vector2(
            Mathf.Clamp(local.x + 14f, bounds.xMin, Mathf.Max(bounds.xMin, bounds.xMax - tip.sizeDelta.x)),
            Mathf.Clamp(local.y - 14f, Mathf.Min(bounds.yMax, bounds.yMin + tip.sizeDelta.y), bounds.yMax));
        tip.gameObject.SetActive(true);
    }

    private void Hide()
    {
        if (tip != null && tip.gameObject.activeSelf) tip.gameObject.SetActive(false);
    }

    private void OnDisable()
    {
        foreach (var indicator in indicators)
            if (indicator != null) indicator.Refresh(false, false);
        Hide();
    }

    private void OnDestroy()
    {
        if (canvas != null) Destroy(canvas.gameObject);
    }
}
