using System;
using System.Globalization;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class FluidMachineUIController : MonoBehaviour
{
    private static FluidMachineUIController shared;
    private MoteTheme theme;
    private FluidMachine target;
    private RectTransform overlay;
    private RectTransform windowRect;
    private RectTransform gaugeFill;
    private TMP_Text status, stored, percentage, output, input, net, connection, power, powerState, flowDirection, valveBuffer;
    private Image statusLight;
    private RectTransform powerFill;
    private Slider rateSlider;
    private TMP_InputField rateInput;
    private FluidStorageGraph history;
    private PlayerInventory playerInventory;
    private RectTransform inventoryContent;
    private ScrollRect inventoryScroll;
    private readonly List<InventorySlotUI> inventorySlots = new List<InventorySlotUI>();
    private InventorySlotUI coalSlot;
    private TMP_Text coalCount, coalTime, coalHint, maxPower, powerNetwork, coalWaterLink, coalWaterPercent;
    private Image networkLight;
    private RectTransform coalBurnFill;
    private int displayedCoal = -1;
    private ItemData displayedFuel;
    private float fuelMessageUntil;
    private Color FluidHighlight => new Color32(133, 197, 240, 255);
    private int openedFrame;
    private float nextRefresh;

    public static void OpenFor(FluidMachine machine, string displayName, PlayerInventory inventory = null)
    {
        if (machine == null || (machine.kind == FluidMachine.Kind.Generator && inventory == null)) return;
        if (shared == null)
        {
            var root = new GameObject("Fluid Machine UI", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            shared = root.AddComponent<FluidMachineUIController>();
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 120;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;
        }
        shared.Open(machine, displayName, inventory);
    }

    private void Open(FluidMachine machine, string displayName, PlayerInventory inventory)
    {
        theme = MoteTheme.Shared;
        if (theme == null || !GameUIState.TryOpenModal(this)) return;

        DestroyView();
        target = machine;
        if (machine.kind == FluidMachine.Kind.Generator)
            playerInventory = inventory;
        openedFrame = Time.frameCount;
        nextRefresh = 0f;
        try
        {
            BuildView(displayName);
            if (playerInventory != null)
            {
                playerInventory.OnInventoryChanged += RefreshInventory;
                ResearchProgression.OnProgressChanged += RefreshInventory;
                RefreshInventory();
                Canvas.ForceUpdateCanvases();
                if (inventoryScroll != null) inventoryScroll.verticalNormalizedPosition = 1f;
            }
            Refresh();
        }
        catch (Exception exception)
        {
            Debug.LogException(exception, this);
            Close();
        }
    }

    private void Update()
    {
        if (target == null)
        {
            if (overlay != null) Close();
            return;
        }
        FitWindow();
        if (Time.frameCount == openedFrame || ItemOverlay.Blocking) return;

        if (target.kind == FluidMachine.Kind.Generator && Input.GetKeyDown(KeyCode.R))
        {
            target.GeneratorPowerNode?.Network?.TryRestart();
            Refresh();
        }

        // The same E press that opened the window must never close/reopen it.
        if (Input.GetKeyDown(KeyCode.Escape) ||
            (Input.GetKeyDown(KeyCode.E) && (rateInput == null || !rateInput.isFocused)))
        {
            Close();
            return;
        }

        if (Time.unscaledTime >= nextRefresh)
        {
            nextRefresh = Time.unscaledTime + 0.15f;
            Refresh();
        }
    }

    public void Close()
    {
        if (GameUIState.IsOwnedBy(this))
            GameUIState.BlockPlayerInteractionForCurrentFrame();

        if (EventSystem.current != null && overlay != null)
        {
            var selectedObject = EventSystem.current.currentSelectedGameObject;
            if (selectedObject != null && selectedObject.transform.IsChildOf(overlay))
                EventSystem.current.SetSelectedGameObject(null);
        }
        target = null;
        DestroyView();
        GameUIState.CloseModal(this);
    }

    private void OnDisable()
    {
        Close();
    }

    private void OnDestroy()
    {
        GameUIState.CloseModal(this);
        if (shared == this) shared = null;
    }

    private void DestroyView()
    {
        if (playerInventory != null)
            playerInventory.OnInventoryChanged -= RefreshInventory;
        ResearchProgression.OnProgressChanged -= RefreshInventory;
        playerInventory = null;
        inventoryContent = null;
        inventoryScroll = null;
        inventorySlots.Clear();
        coalSlot = null;
        displayedCoal = -1;
        displayedFuel = null;
        coalCount = coalTime = coalHint = maxPower = powerNetwork = coalWaterLink = coalWaterPercent = null;
        coalBurnFill = null;
        networkLight = null;
        fuelMessageUntil = 0f;
        if (overlay != null)
        {
            overlay.gameObject.SetActive(false);
            Destroy(overlay.gameObject);
        }
        overlay = windowRect = gaugeFill = powerFill = null;
        status = stored = percentage = output = input = net = connection = power = powerState = flowDirection = valveBuffer = null;
        statusLight = null;
        rateSlider = null;
        rateInput = null;
        history = null;
    }

    private void BuildView(string displayName)
    {
        overlay = NewRect(transform, "Modal backdrop", 0, 0, 0, 0);
        overlay.anchorMin = Vector2.zero;
        overlay.anchorMax = Vector2.one;
        overlay.offsetMin = overlay.offsetMax = Vector2.zero;
        var backdrop = overlay.gameObject.AddComponent<Image>();
        backdrop.color = new Color(0, 0, 0, 0.48f);
        backdrop.raycastTarget = true;

        bool generator = target.kind == FluidMachine.Kind.Generator;
        float width = generator ? 1080 : 900;
        float height = generator ? 550 : 480;
        var window = Surface(overlay, "Window", 0, 0, width, height, MoteSurface.Kind.Window);
        window.anchorMin = window.anchorMax = new Vector2(0.5f, 0.5f);
        window.pivot = new Vector2(0.5f, 0.5f);
        window.anchoredPosition = Vector2.zero;
        windowRect = window;
        FitWindow();
        var header = Surface(window, "Header", 24, 20, width - 48, 52, MoteSurface.Kind.Panel);
        Label(header, "Name", displayName, 18, 0, width - 440, 52, 28, theme.ink);
        statusLight = Solid(header, "Status light", width - 276, 21, 12, 12, theme.success);
        status = Label(header, "Status", "", width - 253, 0, 148, 52, 19, theme.success);
        MakeButton(header, "Close", "×", width - 96, 8, 38, 36, Close, false, 24);

        switch (target.kind)
        {
            case FluidMachine.Kind.Pump: BuildPump(window); break;
            case FluidMachine.Kind.Tank: BuildTank(window); break;
            case FluidMachine.Kind.Valve: BuildValve(window); break;
            case FluidMachine.Kind.Generator: BuildGenerator(window); break;
        }
    }

    private void FitWindow()
    {
        if (overlay == null || windowRect == null) return;
        var available = overlay.rect.size - new Vector2(24, 24);
        if (available.x <= 0 || available.y <= 0) return;
        var size = windowRect.sizeDelta;
        float scale = Mathf.Min(1f, Mathf.Min(available.x / size.x, available.y / size.y));
        windowRect.localScale = new Vector3(scale, scale, 1f);
    }

    private void BuildGauge(RectTransform window)
    {
        var panel = Surface(window, "Fluid gauge panel", 24, 86, 260, 372, MoteSurface.Kind.Panel);
        Label(panel, "Gauge title", "내부 저장량", 18, 12, 224, 30, 20, theme.ink);
        // The 24x36 artwork has an exactly five-pixel rim and a clear 14x26 opening.
        // At 5x scale, the fluid occupies only the 70x130 interior.
        var gauge = NewRect(panel, "Gauge", 70, 58, 120, 180);
        var well = Solid(gauge, "Gauge interior", 25, 25, 70, 130, theme.background).rectTransform;
        gaugeFill = Solid(well, "Water fill", 0, 0, 70, 130, theme.fluid).rectTransform;
        gaugeFill.pivot = new Vector2(0, 0);
        SetFill(gaugeFill, 0f, true);
        var frame = SpriteImage(gauge, "FluidGaugeFrame", theme.fluidGaugeSprite, 0, 0, 120, 180);
        frame.preserveAspect = false;
        for (int i = 1; i < 4; i++)
            Solid(well, "Scale", 56, i * 32.5f, 14, 2, new Color(0.8f, 0.9f, 1f, 0.65f));
        percentage = Label(gauge, "Percentage", "", 25, 67, 70, 38, 23, Color.white,
            TextAlignmentOptions.Center);
        stored = Label(panel, "Stored", "", 10, 245, 240, 38, 25, theme.ink,
            TextAlignmentOptions.Center);
        SpriteImage(panel, "Water icon", theme.waterIconSprite, 75, 292, 28, 30);
        Label(panel, "Fluid", "물", 110, 290, 120, 34, 20, theme.ink);
    }

    private void BuildPump(RectTransform window)
    {
        BuildGauge(window);
        var production = Surface(window, "Production", 298, 86, 578, 180, MoteSurface.Kind.Panel);
        Label(production, "Production title", "유체 생산", 18, 12, 542, 30, 20, theme.ink);
        Label(production, "Nominal output", "30 L/min", 18, 43, 542, 47, 36, theme.ink);
        Solid(production, "Divider", 18, 95, 542, 2, theme.border);
        output = Metric(production, "실제 배출량 (5초 평균)", 108);
        connection = Metric(production, "출력 포트", 143);

        var electricity = Surface(window, "Electricity", 298, 280, 578, 178, MoteSurface.Kind.Panel);
        Label(electricity, "Electricity title", "전력 소비", 18, 12, 542, 30, 20, theme.ink);
        power = Label(electricity, "Power", "", 18, 48, 380, 48, 32, theme.ink);
        powerState = Label(electricity, "Power state", "", 360, 52, 200, 40, 18, theme.muted,
            TextAlignmentOptions.Right);
        var track = Solid(electricity, "Power track", 18, 113, 542, 14, theme.shadow).rectTransform;
        powerFill = Solid(track, "Power fill", 0, 0, 542, 14, theme.accent).rectTransform;
        SetFill(powerFill, 0f, false);
        Label(electricity, "Power hint", "실제 소비 전력 / 최대 소비 전력", 18, 137, 542, 24, 16, theme.muted);
    }

    private void BuildTank(RectTransform window)
    {
        var storage = Surface(window, "Fluid gauge panel", 24, 86, 260, 372, MoteSurface.Kind.Panel);
        Label(storage, "Gauge title", "내부 저장량", 18, 8, 224, 34, 21, theme.ink);
        CreateGauge(storage, 58, 51, 6f, true);
        stored = Label(storage, "Stored", "", 12, 273, 236, 38, 29, theme.ink, TextAlignmentOptions.Center);
        SpriteImage(storage, "Water icon", theme.waterIconSprite, 85, 318, 28, 28);
        Label(storage, "Fluid", "물", 122, 315, 106, 35, 21, theme.ink);

        var flow = Surface(window, "Flow", 298, 86, 578, 144, MoteSurface.Kind.Panel);
        Label(flow, "Flow title", "유량", 18, 8, 310, 33, 21, theme.ink);
        Label(flow, "Flow window", "최근 5초 평균", 350, 8, 210, 32, 16, theme.ink, TextAlignmentOptions.Right);
        Label(flow, "In title", "유입량", 18, 42, 248, 23, 16, theme.ink);
        Label(flow, "Out title", "유출량", 302, 42, 245, 23, 16, theme.ink);
        input = Label(flow, "Inflow", "", 18, 65, 246, 34, 29, FluidHighlight);
        output = Label(flow, "Outflow", "", 302, 65, 245, 34, 29, theme.ink);
        Solid(flow, "Center divider", 288, 51, 2, 41, theme.slot);
        Solid(flow, "Divider", 18, 103, 542, 2, theme.slot);
        Label(flow, "Net title", "순증감량", 18, 109, 142, 28, 17, theme.ink);
        net = Label(flow, "Net flow", "", 176, 109, 184, 28, 20, theme.success);
        connection = Label(flow, "Connections", "", 363, 109, 197, 28, 17, theme.success, TextAlignmentOptions.Right);

        var graphPanel = Surface(window, "History", 298, 242, 578, 216, MoteSurface.Kind.Panel);
        BuildHistoryGraph(graphPanel, "저장량 변화", 90, 51, 470, 125, target.CapacityLiters, "L", theme.fluid);
    }

    // Native gauge artwork: 24 x 36 with a five-pixel rim.
    private void CreateGauge(RectTransform parent, float x, float y, float scale, bool showPercent)
    {
        var gauge = NewRect(parent, "Gauge", x, y, 24 * scale, 36 * scale);
        var well = Solid(gauge, "Gauge interior", 5 * scale, 5 * scale, 14 * scale, 26 * scale, theme.background).rectTransform;
        gaugeFill = Solid(well, "Water fill", 0, 0, 14 * scale, 26 * scale, theme.fluid).rectTransform;
        gaugeFill.pivot = Vector2.zero;
        SetFill(gaugeFill, 0, true);
        for (int i = 1; i <= 3; i++)
            Solid(well, "Scale " + i, 11 * scale, i * 6.5f * scale, 3 * scale,
                Mathf.Max(1, scale / 2), new Color32(178, 212, 235, 255));
        var frame = SpriteImage(gauge, "FluidGaugeFrame", theme.fluidGaugeSprite, 0, 0, 24 * scale, 36 * scale);
        frame.preserveAspect = false;
        if (showPercent)
            percentage = Label(gauge, "Percentage", "", 5 * scale, 15 * scale, 14 * scale,
                8 * scale, 22, theme.ink, TextAlignmentOptions.Center);
    }

    private void BuildHistoryGraph(RectTransform panel, string title, float x, float y, float w, float h,
        float maximum, string unit, Color tint)
    {
        float panelWidth = panel.sizeDelta.x;
        Label(panel, "History title", title, 18, y - 47, panelWidth - 168, 34, 21, theme.ink);
        Label(panel, "Time window", "최근 60초", panelWidth - 168, y - 47, 150, 34, 16, theme.ink, TextAlignmentOptions.Right);
        var plot = Solid(panel, "Plot", x, y, w, h, theme.background).rectTransform;
        plot.gameObject.AddComponent<RectMask2D>();
        var chart = NewRect(plot, "History line", 0, 0, w, h);
        history = chart.gameObject.AddComponent<FluidStorageGraph>();
        history.color = tint;
        history.raycastTarget = false;
        Label(panel, "Maximum", $"{maximum:0.#} {unit}", 4, y - 11, x - 14, 22, 15, theme.ink, TextAlignmentOptions.Right);
        Label(panel, "Midpoint", $"{maximum * .5f:0.#} {unit}", 4, y + h / 2 - 11, x - 14, 22, 15, theme.ink, TextAlignmentOptions.Right);
        Label(panel, "Minimum", $"0 {unit}", 4, y + h - 11, x - 14, 22, 15, theme.ink, TextAlignmentOptions.Right);
        Label(panel, "Oldest", "-60초", x, y + h + 4, 120, 24, 15, theme.ink);
        Label(panel, "Now", "현재", x + w - 120, y + h + 4, 120, 24, 15, theme.ink, TextAlignmentOptions.Right);
    }

    private void BuildValve(RectTransform window)
    {
        var flow = Surface(window, "Valve flow", 24, 86, 852, 166, MoteSurface.Kind.Panel);
        Label(flow, "Flow title", "현재 통과 유량", 18, 8, 268, 34, 21, theme.ink);
        output = Label(flow, "Actual flow", "", 18, 43, 270, 39, 35, FluidHighlight);
        Label(flow, "Flow window", "최근 5초 평균", 18, 82, 268, 24, 16, theme.ink);
        flowDirection = Label(flow, "Flow direction", "", 18, 116, 265, 32, 18, theme.ink);
        SpriteImage(flow, "ValveIndicator", theme.valveIndicatorSprite, 330, 44, 192, 96);
        Label(flow, "Left port", "A", 284, 77, 32, 32, 23, theme.ink, TextAlignmentOptions.Right);
        Label(flow, "Right port", "B", 536, 77, 32, 32, 23, theme.ink);
        Label(flow, "Direction note", "A/B: 밸브 기준 좌/우", 286, 132, 280, 24, 15, theme.ink, TextAlignmentOptions.Center);
        Label(flow, "Connection title", "연결 포트", 634, 16, 200, 25, 16, theme.ink, TextAlignmentOptions.Right);
        connection = Label(flow, "Connections", "", 634, 45, 200, 32, 27, theme.success, TextAlignmentOptions.Right);
        Label(flow, "Buffer title", "내부 저장량", 629, 84, 205, 25, 16, theme.ink, TextAlignmentOptions.Right);
        valveBuffer = Label(flow, "Buffer", "", 634, 113, 200, 32, 23, theme.ink, TextAlignmentOptions.Right);

        var settings = Surface(window, "Valve controls", 24, 264, 852, 194, MoteSurface.Kind.Panel);
        Label(settings, "Rate title", "최대 통과 유량 설정", 18, 9, 816, 34, 21, theme.ink);
        MakeButton(settings, "Decrease", "−", 18, 52, 49, 43, () => ChangeRate(-0.5f), false, 26);
        CreateRateSlider(settings, 70, 52, 485, 43);
        MakeButton(settings, "Increase", "+", 558, 52, 49, 43, () => ChangeRate(0.5f), false, 26);
        CreateRateInput(settings, 621, 52, 128, 43);
        Label(settings, "Unit", "L/min", 763, 52, 71, 43, 19, theme.ink);
        Label(settings, "Min", "0", 82, 97, 120, 26, 16, theme.ink);
        Label(settings, "Max", "120 L/min", 420, 97, 123, 26, 16, theme.ink, TextAlignmentOptions.Right);
        MakeButton(settings, "Close valve", "완전히 닫기", 18, 133, 397, 43, () => SetRate(0f), false, 21);
        MakeButton(settings, "Open valve", "최대 개방", 429, 133, 405, 43, () => SetRate(120f), true, 21);
    }

    private void BuildGenerator(RectTransform window)
    {
        var fuelPanel = Surface(window, "Fuel", 24, 86, 262, 212, MoteSurface.Kind.Panel);
        Label(fuelPanel, "Fuel title", "연료", 18, 7, 226, 34, 21, theme.ink);
        coalSlot = CreateInventorySlot(fuelPanel, "Fuel slot", 18, 47);
        Label(fuelPanel, "Coal name", "석탄", 92, 48, 152, 28, 19, theme.ink);
        coalCount = Label(fuelPanel, "Coal count", "", 92, 76, 152, 29, 22, theme.ink);
        Solid(fuelPanel, "Divider", 18, 118, 226, 2, theme.slot);
        Label(fuelPanel, "Burn label", "연소 잔여 시간", 18, 122, 152, 26, 16, theme.ink);
        coalTime = Label(fuelPanel, "Burn time", "", 128, 122, 116, 26, 18, theme.accent, TextAlignmentOptions.Right);
        coalBurnFill = BuildTrack(fuelPanel, "Burn bar", 18, 153, 226, 13, theme.accent);
        Label(fuelPanel, "Fuel consumption label", "소비량", 18, 170, 112, 32, 16, theme.ink);
        Label(fuelPanel, "Fuel consumption", $"{60f / FluidMachine.CoalBurnSeconds:0.#}개/min",
            130, 170, 114, 32, 19, theme.ink, TextAlignmentOptions.Right);

        var waterPanel = Surface(window, "Cooling water", 24, 310, 262, 216, MoteSurface.Kind.Panel);
        Label(waterPanel, "Water title", "냉각수", 18, 6, 226, 34, 21, theme.ink);
        CreateGauge(waterPanel, 18, 44, 3.4f, false);
        SpriteImage(waterPanel, "Water icon", theme.waterIconSprite, 118, 45, 25, 25);
        Label(waterPanel, "Water name", "물", 150, 42, 94, 32, 19, theme.ink);
        stored = Label(waterPanel, "Water amount", "", 118, 76, 132, 32, 23, theme.ink);
        coalWaterPercent = Label(waterPanel, "Water percentage", "", 118, 104, 132, 28, 20, FluidHighlight);
        coalWaterLink = Label(waterPanel, "Pipe status", "", 118, 130, 136, 28, 16, theme.success);
        Solid(waterPanel, "Divider", 18, 176, 226, 2, theme.slot);
        Label(waterPanel, "Water consumption label", "소비량", 18, 180, 100, 28, 16, theme.ink);
        Label(waterPanel, "Water consumption",
            $"{60f * FluidMachine.WaterPacketLiters / FluidMachine.WaterBurnSeconds:0.#} L/min",
            108, 180, 136, 28, 19, theme.ink, TextAlignmentOptions.Right);

        var generation = Surface(window, "Generation", 300, 86, 410, 440, MoteSurface.Kind.Panel);
        Label(generation, "Generation title", "전력 생산", 20, 7, 370, 34, 21, theme.ink);
        power = Label(generation, "Actual generation", "", 20, 42, 244, 47, 42, theme.accent);
        Label(generation, "Maximum label", "최대 출력", 250, 39, 140, 28, 16, theme.ink, TextAlignmentOptions.Right);
        maxPower = Label(generation, "Maximum output", "", 250, 65, 140, 28, 20, theme.ink, TextAlignmentOptions.Right);
        powerFill = BuildTrack(generation, "Output bar", 20, 100, 370, 12, theme.accent);
        Solid(generation, "Divider", 20, 130, 370, 2, theme.slot);
        BuildHistoryGraph(generation, "발전량 변화", 86, 183, 304, 151, target.MaxGenerationMW, "MW", theme.accent);
        Solid(generation, "Network divider", 20, 373, 370, 2, theme.slot);
        networkLight = Solid(generation, "Network status light", 20, 388, 10, 10, theme.success);
        powerState = Label(generation, "Network status", "", 38, 378, 208, 36, 18, theme.success);
        powerNetwork = Label(generation, "Output ratio", "", 229, 378, 161, 36, 18, theme.ink, TextAlignmentOptions.Right);

        var inventory = Surface(window, "Player inventory", 724, 86, 332, 440, MoteSurface.Kind.Panel);
        Label(inventory, "Inventory title", "플레이어 인벤토리", 20, 7, 292, 34, 21, theme.ink);
        BuildPlayerInventory(inventory);
        coalHint = Label(inventory, "Fuel transfer hint", "석탄 클릭: 연료 이동", 20, 388, 292, 32, 17, theme.ink);
    }

    private RectTransform BuildTrack(RectTransform panel, string name, float x, float y, float w, float h, Color tint)
    {
        var track = Solid(panel, name, x, y, w, h, theme.shadow).rectTransform;
        var inside = NewRect(track, "Interior", 2, 2, w - 4, h - 4);
        var fill = Solid(inside, "Fill", 0, 0, w - 4, h - 4, tint).rectTransform;
        SetFill(fill, 0, false);
        return fill;
    }

    private InventorySlotUI CreateInventorySlot(RectTransform parent, string name, float x, float y)
    {
        var slot = Surface(parent, name, x, y, 60, 60, MoteSurface.Kind.Slot, true);
        var button = slot.gameObject.AddComponent<MoteButton>();
        button.targetGraphic = slot.GetComponent<MoteSurface>();
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        var icon = SpriteImage(slot, "Icon", null, 12, 10, 36, 36);
        icon.color = Color.white;
        var count = Label(slot, "Count", "", 4, 38, 50, 20, 16, theme.ink, TextAlignmentOptions.Right);
        var inventorySlot = slot.gameObject.AddComponent<InventorySlotUI>();
        inventorySlot.ConfigureRuntime(button, icon, count);
        return inventorySlot;
    }

    private void BuildPlayerInventory(RectTransform panel)
    {
        var root = NewRect(panel, "Inventory scroll", 20, 46, 291, 332);
        var viewport = NewRect(root, "Viewport", 0, 0, 264, 332);
        var hit = viewport.gameObject.AddComponent<Image>();
        hit.color = new Color(1, 1, 1, .001f);
        viewport.gameObject.AddComponent<RectMask2D>();
        inventoryContent = NewRect(viewport, "Items", 0, 0, 264, 332);

        var scrollTrack = Solid(root, "Scroll track", 277, 0, 14, 332, theme.shadow).rectTransform;
        scrollTrack.GetComponent<Image>().raycastTarget = true;
        var area = NewRect(scrollTrack, "Handle area", 0, 0, 14, 332);
        var thumb = Surface(area, "Scroll handle", 0, 0, 14, 90, MoteSurface.Kind.ScrollThumb, true);
        // The Scrollbar drives these anchors; zero offsets prevent an oversized thumb.
        thumb.anchorMin = Vector2.zero;
        thumb.anchorMax = Vector2.one;
        thumb.offsetMin = thumb.offsetMax = Vector2.zero;
        var scrollbar = scrollTrack.gameObject.AddComponent<Scrollbar>();
        scrollbar.targetGraphic = thumb.GetComponent<MoteSurface>();
        scrollbar.handleRect = thumb;
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scrollbar.navigation = new Navigation { mode = Navigation.Mode.None };

        inventoryScroll = root.gameObject.AddComponent<ScrollRect>();
        inventoryScroll.content = inventoryContent;
        inventoryScroll.viewport = viewport;
        inventoryScroll.horizontal = false;
        inventoryScroll.vertical = true;
        inventoryScroll.movementType = ScrollRect.MovementType.Clamped;
        inventoryScroll.inertia = false;
        inventoryScroll.scrollSensitivity = 68f;
        inventoryScroll.verticalScrollbar = scrollbar;
        inventoryScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
    }

    private void RefreshInventory()
    {
        if (inventoryContent == null || playerInventory == null) return;
        int count = Mathf.Max(24 + ResearchProgression.GetInventorySlotBonus(), playerInventory.Stacks.Count);
        int rows = Mathf.Max(5, Mathf.CeilToInt(count / 4f));
        int slots = rows * 4;
        inventoryContent.sizeDelta = new Vector2(264, rows * 68 - 8);
        for (int i = inventorySlots.Count; i < slots; i++)
            inventorySlots.Add(CreateInventorySlot(inventoryContent, "Item " + i, i % 4 * 68, i / 4 * 68));
        for (int i = 0; i < inventorySlots.Count; i++)
        {
            var cell = inventorySlots[i];
            bool visible = i < slots;
            cell.gameObject.SetActive(visible);
            if (!visible) { cell.Clear(); continue; }
            var part = i < playerInventory.Stacks.Count ? playerInventory.Stacks[i] : null;
            if (part == null || part.IsEmpty)
            {
                cell.Clear();
                cell.Link(playerInventory, null, i);
            }
            else
            {
                cell.SetItem(part.Item, part.Amount, () => playerInventory.Transfer(part, MoveCoalFromPlayer));
                cell.Link(playerInventory, part, i);
            }
        }
    }

    private void MoveCoalFromPlayer(ItemData item, int requested)
    {
        if (target == null || playerInventory == null) return;
        int moved = target.LoadCoal(playerInventory, item, requested);
        FuelMessage(moved > 0 ? $"석탄 {moved}개 투입" :
            item != null && item.ItemId == FluidMachine.CoalItemId ? "연료 슬롯이 가득 참" : "석탄만 투입할 수 있어");
        Refresh();
    }

    private void MoveCoalToPlayer()
    {
        if (target == null || playerInventory == null) return;
        int moved = target.UnloadCoal(playerInventory);
        if (moved > 0) FuelMessage($"석탄 {moved}개 회수");
        Refresh();
    }

    private void FuelMessage(string message)
    {
        if (coalHint == null) return;
        coalHint.text = message;
        fuelMessageUntil = Time.unscaledTime + 2f;
    }


    private void CreateRateSlider(RectTransform parent, float x, float y, float w, float h)
    {
        var sliderRect = NewRect(parent, "Rate slider", x, y, w, h);
        var track = Solid(sliderRect, "Track", 12, 17, w - 24, 8, theme.shadow).rectTransform;
        var trackInside = NewRect(track, "Track interior", 2, 2, w - 28, 4);
        var fill = Solid(trackInside, "Fill", 0, 0, w - 28, 4, theme.accent).rectTransform;
        SetFill(fill, 1f, false);
        var handleArea = NewRect(sliderRect, "Handle area", 12, (h - 34) / 2, w - 24, 34);
        var handle = SpriteImage(handleArea, "Scroll handle", theme.scrollThumbSprite, 0, 0, 18, 34);
        var handleRect = handle.rectTransform;
        handleRect.pivot = new Vector2(0.5f, 0.5f);
        handleRect.anchorMin = Vector2.zero;
        handleRect.anchorMax = new Vector2(0, 1);
        handleRect.sizeDelta = new Vector2(18, 0);
        handleRect.anchoredPosition = Vector2.zero;
        handle.color = theme.scrollThumbSprite != null ? Color.white : theme.accent;
        handle.raycastTarget = true;
        var hit = sliderRect.gameObject.AddComponent<Image>();
        hit.color = new Color(1, 1, 1, 0.001f);
        hit.raycastTarget = true;
        rateSlider = sliderRect.gameObject.AddComponent<Slider>();
        rateSlider.targetGraphic = handle;
        rateSlider.fillRect = fill;
        rateSlider.handleRect = handle.rectTransform;
        rateSlider.direction = Slider.Direction.LeftToRight;
        rateSlider.navigation = new Navigation { mode = Navigation.Mode.None };
        rateSlider.minValue = 0;
        rateSlider.maxValue = 240;
        rateSlider.wholeNumbers = true;
        rateSlider.SetValueWithoutNotify(target.Rate * 2f);
        rateSlider.onValueChanged.AddListener(value => SetRate(value * 0.5f));
    }

    private void CreateRateInput(RectTransform parent, float x, float y, float w, float h)
    {
        var inputRect = Surface(parent, "Rate input", x, y, w, h, MoteSurface.Kind.Slot, true);
        var viewport = NewRect(inputRect, "Text viewport", 7, 4, w - 14, h - 8);
        viewport.gameObject.AddComponent<RectMask2D>();
        var text = Label(viewport, "Value", "", 0, 0, w - 14, h - 8, 23, theme.ink,
            TextAlignmentOptions.Center);
        rateInput = inputRect.gameObject.AddComponent<TMP_InputField>();
        rateInput.targetGraphic = inputRect.GetComponent<MoteSurface>();
        rateInput.textViewport = viewport;
        rateInput.textComponent = text;
        rateInput.contentType = TMP_InputField.ContentType.DecimalNumber;
        rateInput.lineType = TMP_InputField.LineType.SingleLine;
        rateInput.characterLimit = 7;
        rateInput.SetTextWithoutNotify(target.Rate.ToString("0.0", CultureInfo.InvariantCulture));
        rateInput.onEndEdit.AddListener(value =>
        {
            if (target == null) return;
            bool parsed = float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float number)
                || float.TryParse(value, NumberStyles.Float, CultureInfo.CurrentCulture, out number);
            if (parsed && !float.IsNaN(number) && !float.IsInfinity(number)) SetRate(number);
            if (rateInput != null) rateInput.SetTextWithoutNotify(target.Rate.ToString("0.0", CultureInfo.InvariantCulture));
        });
    }

    private void ChangeRate(float delta)
    {
        if (target != null) SetRate(target.Rate + delta);
    }

    private void SetRate(float value)
    {
        if (target == null || target.kind != FluidMachine.Kind.Valve) return;
        target.SetRate(value);
        Refresh();
    }

    private static string RateText(float value) => $"{value:0.#} L/min";

    private void Refresh()
    {
        if (target == null) return;
        float amount = target.StoredLiters;
        float capacity = target.CapacityLiters;
        float ratio = Mathf.Clamp01(amount / Mathf.Max(0.5f, capacity));
        string inRate = target.HasFlowSample ? RateText(target.InflowLitersPerMinute) : "측정 중";
        string outRate = target.HasFlowSample ? RateText(target.OutflowLitersPerMinute) : "측정 중";
        if (stored != null) stored.text = $"{amount:0.#} / {capacity:0.#} L";
        if (percentage != null) percentage.text = $"{Mathf.RoundToInt(ratio * 100f)}%";
        if (gaugeFill != null) SetFill(gaugeFill, ratio, true);
        if (input != null) input.text = inRate;
        if (output != null) output.text = outRate;

        switch (target.kind)
        {
            case FluidMachine.Kind.Pump:
                connection.text = target.OutputConnected ? "연결됨" : "미연결";
                connection.color = target.OutputConnected ? theme.success : theme.danger;
                power.text = $"{target.PumpPowerMW:0.#} / {target.PumpMaxPowerMW:0.#} MW";
                powerState.text = target.PumpHasPower ? "전력 공급 정상" :
                    !target.OutputConnected || amount >= capacity ? "대기" : "전력 부족";
                powerState.color = target.PumpHasPower ? theme.success :
                    target.OutputConnected && amount < capacity ? theme.danger : theme.muted;
                SetFill(powerFill, target.PumpPowerMW / Mathf.Max(1f, target.PumpMaxPowerMW), false);
                if (!target.OutputConnected) SetStatus("배관 미연결", theme.danger);
                else if (amount >= capacity) SetStatus("저장 공간 부족", theme.accent);
                else if (target.Running) SetStatus("가동 중", theme.success);
                else SetStatus("전력 부족", theme.danger);
                break;
            case FluidMachine.Kind.Tank:
                float change = target.InflowLitersPerMinute - target.OutflowLitersPerMinute;
                net.text = target.HasFlowSample ? $"{(change > 0.05f ? "+" : "")}{change:0.#} L/min" : "측정 중";
                net.color = change > 0.05f ? theme.success : change < -0.05f ? theme.accent : theme.ink;
                connection.text = $"연결 포트 {target.LinkedPortCount} / 2";
                connection.color = target.LinkedPortCount == 2 ? theme.success : target.LinkedPortCount == 0 ? theme.danger : theme.accent;
                history.SetData(target.StorageHistory, capacity);
                if (amount >= capacity) SetStatus("가득 참", theme.accent);
                else if (target.LinkedPortCount == 0) SetStatus("배관 미연결", theme.danger);
                else if (change > 0.05f) SetStatus("저장 중", theme.success);
                else if (change < -0.05f) SetStatus("배출 중", theme.success);
                else if (target.OutflowLitersPerMinute > 0.05f) SetStatus("균형", theme.success);
                else SetStatus("대기 중", theme.muted);
                break;
            case FluidMachine.Kind.Valve:
                if (rateSlider != null) rateSlider.SetValueWithoutNotify(target.Rate * 2f);
                if (rateInput != null && !rateInput.isFocused)
                    rateInput.SetTextWithoutNotify(target.Rate.ToString("0.0", CultureInfo.InvariantCulture));
                valveBuffer.text = $"{amount:0.#} / {capacity:0.#} L";
                connection.text = $"{target.LinkedPortCount} / 2";
                connection.color = target.LinkedPortCount == 2 ? theme.success : theme.danger;
                string direction = !target.HasFlowSample && target.Rate > 0f ? "측정 중" :
                    target.Rate <= 0f || target.OutflowLitersPerMinute < 0.05f ? "흐름 없음" :
                    target.NetFlowDirection > 0 ? "A → B" : target.NetFlowDirection < 0 ? "B → A" : "방향 변동";
                flowDirection.text = "현재 흐름: " + direction;
                if (target.Rate <= 0f) SetStatus("닫힘", theme.accent);
                else if (target.LinkedPortCount < 2) SetStatus("배관 미연결", theme.danger);
                else SetStatus("개방됨", theme.success);
                break;
            case FluidMachine.Kind.Generator:
                RefreshGenerator(ratio);
                break;
        }
    }

    private void RefreshGenerator(float waterRatio)
    {
        if (playerInventory == null) { Close(); return; }
        int coal = target.Coal;
        ItemData fuel = target.FuelItem;
        if (displayedCoal != coal || displayedFuel != fuel)
        {
            if (coal > 0 && fuel != null) coalSlot.SetItem(fuel, coal, MoveCoalToPlayer);
            else coalSlot.Clear();
            displayedCoal = coal;
            displayedFuel = fuel;
        }
        coalCount.text = $"{coal} / {target.CoalCapacity}개";
        coalTime.text = $"{target.RemainingCoalSeconds:0.#} / {FluidMachine.CoalBurnSeconds:0.#}초";
        SetFill(coalBurnFill, target.RemainingCoalSeconds / FluidMachine.CoalBurnSeconds, false);
        coalWaterPercent.text = $"{Mathf.RoundToInt(waterRatio * 100f)}%";
        coalWaterLink.text = target.InputConnected ? "배관 연결됨" : "배관 미연결";
        coalWaterLink.color = target.InputConnected ? theme.success : theme.danger;
        float generation = target.GenerationMW;
        float maximum = target.MaxGenerationMW;
        power.text = $"{generation:0.#} MW";
        maxPower.text = $"{maximum:0.#} MW";
        SetFill(powerFill, generation / Mathf.Max(1f, maximum), false);
        history.SetData(target.GenerationHistory, maximum);
        var node = target.GeneratorPowerNode;
        bool connected = node != null && node.ConnectionCount > 0;
        powerState.text = connected ? "전력망 연결됨" : "전력망 미연결";
        powerState.color = connected ? theme.success : theme.danger;
        networkLight.color = powerState.color;
        powerNetwork.text = $"{generation:0.#} / {maximum:0.#} MW";
        if (target.GeneratorTripped) SetStatus("과부하 정지", theme.danger);
        else if (!target.HasCoal) SetStatus("연료 부족", theme.danger);
        else if (!target.HasCoolingWater) SetStatus("냉각수 부족", theme.danger);
        else if (generation > 0) SetStatus("가동 중", theme.success);
        else SetStatus("대기 중", theme.muted);

        if (Time.unscaledTime >= fuelMessageUntil)
            coalHint.text = target.GeneratorTripped ? "과부하 정지 · [R] 재가동" : "석탄 클릭: 연료 이동";
    }

    private void SetStatus(string value, Color tint)
    {
        status.text = value;
        status.color = tint;
        statusLight.color = tint;
    }

    private static void SetFill(RectTransform fill, float ratio, bool vertical)
    {
        if (fill == null) return;
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = vertical ? new Vector2(1, Mathf.Clamp01(ratio)) : new Vector2(Mathf.Clamp01(ratio), 1);
        fill.offsetMin = fill.offsetMax = Vector2.zero;
    }

    private TMP_Text Metric(RectTransform parent, string name, float y)
    {
        Label(parent, name + " label", name, 18, y, 230, 28, 17, theme.muted);
        return Label(parent, name + " value", "", 260, y, 300, 28, 20, theme.ink, TextAlignmentOptions.Right);
    }

    private static RectTransform NewRect(Transform parent, string name, float x, float y, float w, float h)
    {
        var obj = new GameObject(name, typeof(RectTransform));
        var r = obj.GetComponent<RectTransform>();
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = new Vector2(0, 1);
        r.pivot = new Vector2(0, 1);
        r.anchoredPosition = new Vector2(x, -y);
        r.sizeDelta = new Vector2(w, h);
        return r;
    }

    private RectTransform Surface(Transform parent, string name, float x, float y, float w, float h,
        MoteSurface.Kind style, bool hit = false)
    {
        var r = NewRect(parent, name, x, y, w, h);
        var graphic = r.gameObject.AddComponent<MoteSurface>();
        graphic.Style = style;
        graphic.color = Color.white;
        graphic.raycastTarget = hit;
        return r;
    }

    private static Image Solid(Transform parent, string name, float x, float y, float w, float h, Color tint)
    {
        var r = NewRect(parent, name, x, y, w, h);
        var img = r.gameObject.AddComponent<Image>();
        img.color = tint;
        img.raycastTarget = false;
        return img;
    }

    private Image SpriteImage(Transform parent, string name, Sprite sprite, float x, float y, float w, float h)
    {
        var img = Solid(parent, name, x, y, w, h, sprite != null ? Color.white : theme.border);
        img.sprite = sprite;
        img.preserveAspect = true;
        return img;
    }

    private TMP_Text Label(Transform parent, string name, string value, float x, float y, float w, float h,
        float size, Color tint, TextAlignmentOptions alignment = TextAlignmentOptions.Left)
    {
        var r = NewRect(parent, name, x, y, w, h);
        var label = r.gameObject.AddComponent<TextMeshProUGUI>();
        if (theme.font != null) label.font = theme.font;
        label.text = value;
        label.fontSize = size;
        label.color = tint;
        label.alignment = alignment;
        label.enableWordWrapping = false;
        label.raycastTarget = false;
        return label;
    }

    private void MakeButton(Transform parent, string name, string label, float x, float y, float w, float h,
        Action onClick, bool primary = false, float fontSize = 20)
    {
        var r = Surface(parent, name, x, y, w, h, primary ? MoteSurface.Kind.Primary : MoteSurface.Kind.Button, true);
        var btn = r.gameObject.AddComponent<MoteButton>();
        btn.targetGraphic = r.GetComponent<MoteSurface>();
        btn.navigation = new Navigation { mode = Navigation.Mode.None };
        btn.onClick.AddListener(() => onClick());
        Label(r, "Label", label, 0, 0, w, h, fontSize, primary ? theme.background : theme.ink,
            TextAlignmentOptions.Center);
    }
}
