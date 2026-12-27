using Unity.Profiling;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// One shared overlay and scheduler for all installed machines.
[DisallowMultipleComponent]
public sealed class MachineStatusTooltip : MonoBehaviour
{
    private static readonly ProfilerMarker TickProfiler = new ProfilerMarker("MOTE.Status.Tick");
    private const float RefreshSeconds = .2f;
    private readonly List<MachineStatusIndicator> indicators = new List<MachineStatusIndicator>();
    private BuildingPlacer placer;
    private InventoryUI inventory;
    private const float BucketSize = 1f;
    private readonly Dictionary<Vector2Int, List<MachineStatusIndicator>> byCell = new();
    private readonly Dictionary<MachineStatusIndicator, Vector2Int> registeredCells = new();
    private int sampleCursor;
    private bool wasShowing = true;
    private float sampleCredit;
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

    private static Vector2Int Bucket(Vector2 position) =>
        new Vector2Int(Mathf.FloorToInt(position.x / BucketSize), Mathf.FloorToInt(position.y / BucketSize));

    internal bool ShouldShow => placer != null && placer.isActiveAndEnabled && !placer.IsBuildMode && !placer.IsDismantleMode;

    internal void Register(MachineStatusIndicator indicator)
    {
        if (registeredCells.ContainsKey(indicator)) return;
        Vector2Int cell = Bucket(indicator.BadgePosition);
        if (!byCell.TryGetValue(cell, out var bucket))
            byCell.Add(cell, bucket = new List<MachineStatusIndicator>());
        bucket.Add(indicator);
        registeredCells.Add(indicator, cell);
        indicators.Add(indicator);
    }

    internal void Unregister(MachineStatusIndicator indicator)
    {
        if (registeredCells.TryGetValue(indicator, out var cell))
        {
            if (byCell.TryGetValue(cell, out var bucket))
            {
                bucket.Remove(indicator);
                if (bucket.Count == 0) byCell.Remove(cell);
            }
            registeredCells.Remove(indicator);
        }
        indicators.Remove(indicator);
        if (sampleCursor >= indicators.Count) sampleCursor = 0;
    }

    private void LateUpdate()
    {
        using var profile = TickProfiler.Auto();
        bool show = placer != null && placer.isActiveAndEnabled &&
            !placer.IsBuildMode && !placer.IsDismantleMode;

        if (show != wasShowing)
        {
            // Mode transitions must hide or restore every badge immediately.
            foreach (var indicator in indicators)
                if (indicator != null) indicator.Refresh(show, show);
            wasShowing = show;
            sampleCursor = 0;
            sampleCredit = 0;
        }
        else if (show && indicators.Count > 0)
        {
            // Spread status samples across frames instead of all machines spiking at once.
            // Each indicator is visited approximately once per RefreshSeconds.
            sampleCredit += indicators.Count * Time.unscaledDeltaTime / RefreshSeconds;
            int budget = Mathf.Min(indicators.Count, Mathf.FloorToInt(sampleCredit));
            sampleCredit = Mathf.Min(1f, sampleCredit - budget);
            for (int i = 0; i < budget && indicators.Count > 0; i++)
            {
                if (sampleCursor >= indicators.Count) sampleCursor = 0;
                MachineStatusIndicator indicator = indicators[sampleCursor];
                if (indicator == null)
                {
                    indicators.RemoveAt(sampleCursor);
                    continue;
                }
                sampleCursor++;
                indicator.Refresh(true, true);
            }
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
        Vector2Int center = Bucket(world);
        // The glyph is smaller than a cell. Neighbour buckets cover its boundaries.
        for (int y = -1; y <= 1; y++)
        for (int x = -1; x <= 1; x++)
        {
            if (!byCell.TryGetValue(center + new Vector2Int(x, y), out var bucket)) continue;
            for (int i = bucket.Count - 1; i >= 0; i--)
            {
                MachineStatusIndicator indicator = bucket[i];
                if (indicator == null || !indicator.Contains(world)) continue;
                Show(indicator.CurrentStatus.Reason, indicator.StatusColor);
                return;
            }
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
        wasShowing = false;
        foreach (var indicator in indicators)
            if (indicator != null) indicator.Refresh(false, false);
        Hide();
    }

    private void OnDestroy()
    {
        if (canvas != null) Destroy(canvas.gameObject);
    }
}
