using System;
using System.Globalization;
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
    private RectTransform gaugeFill;
    private TMP_Text status, stored, percentage, output, input, net, connection, power, powerState, flowDirection, valveBuffer;
    private Image statusLight;
    private RectTransform powerFill;
    private Slider rateSlider;
    private TMP_InputField rateInput;
    private FluidStorageGraph history;
    private int openedFrame;
    private float nextRefresh;

    public static void OpenFor(FluidMachine machine, string displayName)
    {
        if (machine == null || machine.kind == FluidMachine.Kind.Generator) return;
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
        shared.Open(machine, displayName);
    }

    private void Open(FluidMachine machine, string displayName)
    {
        theme = MoteTheme.Shared;
        if (theme == null || !GameUIState.TryOpenModal(this)) return;

        DestroyView();
        target = machine;
        openedFrame = Time.frameCount;
        nextRefresh = 0f;
        try
        {
            BuildView(displayName);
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
        if (Time.frameCount == openedFrame) return;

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
        if (overlay != null)
        {
            overlay.gameObject.SetActive(false);
            Destroy(overlay.gameObject);
        }
        overlay = gaugeFill = powerFill = null;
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

        var window = Surface(overlay, "Window", 0, 0, 900, 480, MoteSurface.Kind.Window);
        window.anchorMin = window.anchorMax = new Vector2(0.5f, 0.5f);
        window.pivot = new Vector2(0.5f, 0.5f);
        window.anchoredPosition = Vector2.zero;
        var header = Surface(window, "Header", 24, 20, 852, 52, MoteSurface.Kind.Panel);
        Label(header, "Name", displayName, 16, 0, 500, 52, 28, theme.ink);
        statusLight = Solid(header, "Status light", 526, 20, 12, 12, theme.success);
        status = Label(header, "Status", "", 546, 0, 240, 52, 19, theme.success,
            TextAlignmentOptions.Left);
        MakeButton(header, "Close", "×", 804, 7, 40, 38, Close, false, 27);

        switch (target.kind)
        {
            case FluidMachine.Kind.Pump: BuildPump(window); break;
            case FluidMachine.Kind.Tank: BuildTank(window); break;
            case FluidMachine.Kind.Valve: BuildValve(window); break;
        }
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
        BuildGauge(window);
        var flow = Surface(window, "Flow", 298, 86, 578, 132, MoteSurface.Kind.Panel);
        Label(flow, "Flow title", "유량 · 최근 5초 평균", 18, 10, 542, 28, 19, theme.ink);
        Label(flow, "In title", "유입량", 18, 44, 85, 30, 17, theme.muted);
        input = Label(flow, "Inflow", "", 104, 43, 160, 32, 23, theme.ink, TextAlignmentOptions.Right);
        Label(flow, "Out title", "유출량", 292, 44, 90, 30, 17, theme.muted);
        output = Label(flow, "Outflow", "", 380, 43, 180, 32, 23, theme.ink, TextAlignmentOptions.Right);
        net = Metric(flow, "순증감량", 87);
        var graphPanel = Surface(window, "History", 298, 230, 578, 228, MoteSurface.Kind.Panel);
        Label(graphPanel, "History title", "저장량 변화", 18, 10, 320, 30, 20, theme.ink);
        Label(graphPanel, "Time label", "최근 60초", 370, 10, 190, 30, 16, theme.muted,
            TextAlignmentOptions.Right);
        var plot = Solid(graphPanel, "Plot", 82, 50, 478, 138, theme.background).rectTransform;
        // The background Image and the graph use separate CanvasRenderers.
        var chart = NewRect(plot, "Storage line", 0, 0, 478, 138);
        history = chart.gameObject.AddComponent<FluidStorageGraph>();
        history.color = theme.fluid;
        history.raycastTarget = false;
        Label(graphPanel, "Max", $"{target.CapacityLiters:0} L", 12, 39, 62, 22, 15, theme.muted, TextAlignmentOptions.Right);
        Label(graphPanel, "Middle", $"{target.CapacityLiters * 0.5f:0} L", 12, 107, 62, 22, 15, theme.muted, TextAlignmentOptions.Right);
        Label(graphPanel, "Zero", "0 L", 12, 177, 62, 22, 15, theme.muted, TextAlignmentOptions.Right);
        Label(graphPanel, "Oldest", "-60초", 82, 192, 130, 24, 15, theme.muted);
        Label(graphPanel, "Now", "현재", 430, 192, 130, 24, 15, theme.muted, TextAlignmentOptions.Right);
    }

    private void BuildValve(RectTransform window)
    {
        var flow = Surface(window, "Valve flow", 24, 86, 852, 164, MoteSurface.Kind.Panel);
        Label(flow, "Flow title", "현재 통과 유량 · 최근 5초 평균", 18, 10, 540, 30, 20, theme.ink);
        output = Label(flow, "Actual flow", "", 570, 10, 264, 32, 23, theme.ink, TextAlignmentOptions.Right);
        SpriteImage(flow, "ValveIndicator", theme.valveIndicatorSprite, 330, 47, 192, 96);
        flowDirection = Label(flow, "Flow direction", "", 18, 52, 272, 58, 23, theme.fluid,
            TextAlignmentOptions.Center);
        connection = Label(flow, "Connections", "", 570, 53, 264, 43, 19, theme.muted,
            TextAlignmentOptions.Center);
        valveBuffer = Label(flow, "Buffer", "", 570, 101, 264, 27, 16, theme.muted,
            TextAlignmentOptions.Center);
        Label(flow, "Left port", "A", 290, 75, 36, 28, 18, theme.ink, TextAlignmentOptions.Center);
        Label(flow, "Right port", "B", 526, 75, 36, 28, 18, theme.ink, TextAlignmentOptions.Center);
        // A/B correspond to the local left/right port regardless of the machine's rotation.
        Label(flow, "Direction note", "A/B: 밸브 기준 좌/우", 18, 133, 300, 22, 14, theme.muted);

        var settings = Surface(window, "Valve controls", 24, 264, 852, 194, MoteSurface.Kind.Panel);
        Label(settings, "Rate title", "최대 통과 유량 설정", 18, 10, 816, 32, 20, theme.ink);
        MakeButton(settings, "Decrease", "−", 18, 54, 48, 42, () => ChangeRate(-0.5f), false, 27);
        CreateRateSlider(settings, 78, 54, 494, 42);
        MakeButton(settings, "Increase", "+", 584, 54, 48, 42, () => ChangeRate(0.5f), false, 27);
        CreateRateInput(settings, 644, 54, 122, 42);
        Label(settings, "Unit", "L/min", 774, 54, 60, 42, 17, theme.ink);
        Label(settings, "Min", "0", 78, 96, 120, 24, 15, theme.muted);
        Label(settings, "Max", "120 L/min", 452, 96, 120, 24, 15, theme.muted, TextAlignmentOptions.Right);
        MakeButton(settings, "Close valve", "완전히 닫기", 18, 133, 399, 43, () => SetRate(0f), false);
        MakeButton(settings, "Open valve", "최대 개방", 435, 133, 399, 43, () => SetRate(120f), true);
    }

    private void CreateRateSlider(RectTransform parent, float x, float y, float w, float h)
    {
        var sliderRect = NewRect(parent, "Rate slider", x, y, w, h);
        var track = Solid(sliderRect, "Track", 12, 17, w - 24, 8, theme.shadow).rectTransform;
        var fill = Solid(track, "Fill", 0, 0, w - 24, 8, theme.accent).rectTransform;
        SetFill(fill, 1f, false);
        var handleArea = NewRect(sliderRect, "Handle area", 12, 0, w - 24, h);
        var handle = SpriteImage(handleArea, "Scroll handle", theme.scrollThumbSprite, 0, 5, 24, 32);
        handle.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        handle.rectTransform.anchoredPosition = new Vector2(0, -h / 2);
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
        rateInput.SetTextWithoutNotify(target.Rate.ToString("0.#", CultureInfo.InvariantCulture));
        rateInput.onEndEdit.AddListener(value =>
        {
            if (target == null) return;
            bool parsed = float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float number)
                || float.TryParse(value, NumberStyles.Float, CultureInfo.CurrentCulture, out number);
            if (parsed && !float.IsNaN(number) && !float.IsInfinity(number)) SetRate(number);
            if (rateInput != null) rateInput.SetTextWithoutNotify(target.Rate.ToString("0.#", CultureInfo.InvariantCulture));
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
                    rateInput.SetTextWithoutNotify(target.Rate.ToString("0.#", CultureInfo.InvariantCulture));
                valveBuffer.text = $"내부 {amount:0.#} / {capacity:0.#} L";
                connection.text = $"연결 포트 {target.LinkedPortCount} / 2";
                connection.color = target.LinkedPortCount == 2 ? theme.success : theme.danger;
                flowDirection.text = !target.HasFlowSample && target.Rate > 0f ? "측정 중" :
                    target.Rate <= 0f || target.OutflowLitersPerMinute < 0.05f ? "흐름 없음" :
                    target.NetFlowDirection > 0 ? "A  →  B" : target.NetFlowDirection < 0 ? "B  →  A" : "방향 변동";
                if (target.Rate <= 0f) SetStatus("닫힘", theme.accent);
                else if (target.LinkedPortCount < 2) SetStatus("배관 미연결", theme.danger);
                else SetStatus("개방됨", theme.success);
                break;
        }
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
