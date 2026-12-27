using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;
using Object = UnityEngine.Object;

// Editor-only fixture. All nodes, power roles, links, trips and splits use the
// production power classes; only the demand/generation are controlled test loads.
internal sealed class MotePowerStressPanel : IDisposable
{
    private const int Batch = 40;
    private const int MaxNodes = 12000;
    private const float OverloadPercent = 120f;
    private static readonly string PolePath = "Assets/Prefabs/Buildings/PowerPole.prefab";
    private static readonly string CablePath = "Assets/Prefabs/Buildings/PowerCable.prefab";

    private enum Phase { Idle, CreatingNodes, Wiring, Measuring }
    private enum Role { Pole, Generator, Consumer }

    private struct NodeSpec
    {
        public Vector3 Position;
        public Role Role;
        public float Megawatts;
    }

    private sealed class Link
    {
        public int A, B;
        public bool Bridge;
        public PowerCable Cable;
    }

    private Phase phase;
    private Vector2 origin = new Vector2(10, 10);
    private int networkCount = 1, polesPerNetwork = 250, consumersPerNetwork = 250;
    private int generatorsPerNetwork = 2;
    private float consumerMW = 1f;
    private int normalPercent = 75;
    private int sampleSeconds = 10;
    private bool showVisuals = true, autoMeasure = true;
    private Vector2 scroll;

    private GameObject root;
    private PowerNetworkManager manager;
    private SpriteRenderer poleArt;
    private PowerCable cablePrefab;
    private readonly List<NodeSpec> plan = new();
    private readonly List<PowerNode> nodes = new();
    private readonly List<PowerConsumer> consumers = new();
    private readonly List<Link> links = new();
    private readonly List<Link> bridges = new();
    private readonly HashSet<PowerNetwork> networks = new();
    private readonly List<Renderer> nodeRenderers = new();
    private readonly List<float> samples = new();
    private readonly List<string> measurements = new();

    private int cursor, lastFrame = -1, gen0Start;
    private int builtNetworkCount, builtPoleCount, builtGeneratorCount, builtConsumerCount;
    private int builtNormalPercent;
    private float builtConsumerMW;
    private float currentPercent;
    private int bridgeCountOpen;
    private double measureStart, lastRepaint, lastSnapshot;
    private bool measuringStarted;
    private string measureLabel = "";
    private string action = "", snapshot = "", error = "";

    public bool Busy => phase != Phase.Idle;
    public bool HasFixture => root != null;
    private bool Ready => HasFixture && nodes.Count == plan.Count && cursor >= links.Count && phase == Phase.Idle;

    public void Draw()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.HelpBox("실제 전력망·전선·정전 로직에 고정 발전/소비 노드를 연결해. 연료 및 제작 없이 전력 계산 자체를 측정하며, 일반 건물과 연결되지 않아.", MessageType.Info);
        if (PowerNetworkManager.Instance == null)
        {
            EditorGUILayout.HelpBox("현재 씬에 PowerNetworkManager가 없어.", MessageType.Warning);
            EditorGUILayout.EndScrollView();
            return;
        }

        using (new EditorGUI.DisabledScope(Busy))
        {
            EditorGUILayout.LabelField("테스트 전력망 구성", EditorStyles.boldLabel);
            origin = EditorGUILayout.Vector2Field("시작 월드 위치", origin);
            if (GUILayout.Button("카메라 위치를 시작점으로") && Camera.main != null)
                origin = Camera.main.transform.position;

            networkCount = Mathf.Clamp(EditorGUILayout.IntField("독립 전력망 수", networkCount), 1, 100);
            polesPerNetwork = Mathf.Clamp(EditorGUILayout.IntField("전신주 / 전력망", polesPerNetwork), 2, 4000);
            generatorsPerNetwork = Mathf.Clamp(EditorGUILayout.IntField("발전기 / 전력망", generatorsPerNetwork), 2, 7998);
            consumersPerNetwork = Mathf.Clamp(EditorGUILayout.IntField("소비 설비 / 전력망", consumersPerNetwork), 2, 8000);
            consumerMW = Mathf.Clamp(EditorGUILayout.FloatField("설비당 소비 전력 (MW)", consumerMW), .01f, 100f);
            normalPercent = EditorGUILayout.IntSlider("정상 부하 (%)", normalPercent, 10, 95);
            sampleSeconds = Mathf.Clamp(EditorGUILayout.IntField("측정 시간 (초)", sampleSeconds), 5, 60);

            bool visual = EditorGUILayout.Toggle("전신주 / 전선 렌더링", showVisuals);
            if (visual != showVisuals)
            {
                showVisuals = visual;
                ApplyVisibility();
            }
            autoMeasure = EditorGUILayout.Toggle("동작 후 자동 측정", autoMeasure);

            int total = networkCount * (polesPerNetwork + generatorsPerNetwork + consumersPerNetwork);
            EditorGUILayout.LabelField("총 노드 / 전선", $"{total:N0} / {(total - networkCount):N0}");
            bool valid = IsValidPlan(out string reason);
            if (!valid) EditorGUILayout.HelpBox(reason, MessageType.Warning);
            using (new EditorGUI.DisabledScope(!valid))
            {
                string button = HasFixture ? "기존 테스트 망 교체 후 측정" : "전력망 생성 후 측정";
                if (GUILayout.Button(button, GUILayout.Height(30))) StartFixture();
            }
        }

        if (Busy)
        {
            string status = phase == Phase.CreatingNodes ? $"노드 생성 {cursor:N0}/{plan.Count:N0}"
                : phase == Phase.Wiring ? $"전선 연결 {cursor:N0}/{links.Count:N0}"
                : !measuringStarted ? "측정 준비 중 (2초)"
                : $"측정 중 {measureLabel} · {Math.Max(0, sampleSeconds - (EditorApplication.timeSinceStartup - measureStart)):F1}초";
            EditorGUILayout.LabelField(status);
            if (GUILayout.Button("중단"))
            {
                if (phase == Phase.Measuring)
                {
                    phase = Phase.Idle;
                    action = "측정을 중단했어. 테스트 전력망은 유지돼.";
                }
                else
                {
                    ClearFixture();
                    action = "전력망 생성을 중단하고 테스트 노드를 제거했어.";
                }
            }
        }

        if (HasFixture)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("전력망 동작 테스트", EditorStyles.boldLabel);
            if (!string.IsNullOrEmpty(snapshot)) EditorGUILayout.HelpBox(snapshot, MessageType.None);
            using (new EditorGUI.DisabledScope(!Ready))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("과부하 120%")) ChangeDemand(OverloadPercent, true);
                    if (GUILayout.Button("정상 부하 복원")) ChangeDemand(builtNormalPercent, true);
                }
                if (GUILayout.Button("재가동 시도")) Restart();
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(bridgeCountOpen >= bridges.Count))
                        if (GUILayout.Button("중앙 전선 분리")) ToggleBridges(false);
                    using (new EditorGUI.DisabledScope(bridgeCountOpen == 0))
                        if (GUILayout.Button("중앙 전선 재연결")) ToggleBridges(true);
                }
                if (GUILayout.Button("현재 전력망만 측정")) StartMeasure($"현재 부하 {currentPercent:F0}%");
                if (GUILayout.Button("테스트 전력망 삭제"))
                {
                    ClearFixture();
                    action = "테스트 전력망을 삭제했어.";
                }
            }
        }

        if (!string.IsNullOrEmpty(action)) EditorGUILayout.HelpBox(action, MessageType.Info);
        if (!string.IsNullOrEmpty(error)) EditorGUILayout.HelpBox(error, MessageType.Error);
        for (int i = measurements.Count - 1; i >= 0; i--)
            EditorGUILayout.HelpBox(measurements[i], MessageType.None);
        EditorGUILayout.HelpBox("Unity Profiler의 MOTE.Power.Tick도 함께 보면 전력 계산 비용을 분리할 수 있어. Play 종료 또는 테스트 창 닫기 시 테스트 노드를 정리해.", MessageType.Info);
        EditorGUILayout.EndScrollView();
    }

    private bool IsValidPlan(out string reason)
    {
        // Reserve two leaf ports on every pole. Interior poles also need two
        // backbone links, so the real Mk1 four-port limit is never exceeded.
        if (generatorsPerNetwork + consumersPerNetwork > 2 * polesPerNetwork)
        {
            reason = "발전기와 소비 설비의 합은 전신주 수의 2배 이하여야 해.";
            return false;
        }
        if (networkCount * (polesPerNetwork + generatorsPerNetwork + consumersPerNetwork) > MaxNodes)
        {
            reason = $"총 노드는 {MaxNodes:N0}개 이하여야 해.";
            return false;
        }
        reason = "";
        return true;
    }

    private void StartFixture()
    {
        if (!IsValidPlan(out error)) return;
        PowerNetworkManager currentManager = PowerNetworkManager.Instance;
        var polePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PolePath);
        var art = polePrefab != null ? polePrefab.GetComponentInChildren<SpriteRenderer>(true) : null;
        var cableAsset = AssetDatabase.LoadAssetAtPath<GameObject>(CablePath);
        var cable = cableAsset != null ? cableAsset.GetComponent<PowerCable>() : null;
        if (currentManager == null || art == null || art.sprite == null || cable == null)
        {
            error = "전신주 또는 전선 프리팹을 찾지 못했어. 프로젝트 에셋을 확인해.";
            return;
        }

        ClearFixture();
        error = "";
        action = "";
        measurements.Clear();
        manager = currentManager;
        poleArt = art;
        cablePrefab = cable;
        builtNetworkCount = networkCount;
        builtPoleCount = polesPerNetwork;
        builtGeneratorCount = generatorsPerNetwork;
        builtConsumerCount = consumersPerNetwork;
        builtConsumerMW = consumerMW;
        builtNormalPercent = normalPercent;
        currentPercent = builtNormalPercent;
        BuildPlan();

        root = new GameObject("MOTE Power Stress Fixture (Play Mode)");
        cursor = 0;
        phase = Phase.CreatingNodes;
    }

    private void BuildPlan()
    {
        // Each component is a serpentine chain of real four-port poles, with
        // generation and loads distributed over its two independently powered halves.
        int cols = Mathf.CeilToInt(Mathf.Sqrt(builtPoleCount));
        int rows = Mathf.CeilToInt((float)builtPoleCount / cols);
        int groupCols = Mathf.CeilToInt(Mathf.Sqrt(builtNetworkCount));
        int leftPoles = builtPoleCount / 2;
        int leftSlots = leftPoles * 2, rightSlots = (builtPoleCount - leftPoles) * 2;

        int leftGen = Mathf.Clamp(
            Mathf.RoundToInt((float)builtGeneratorCount * leftSlots / (leftSlots + rightSlots)),
            Mathf.Max(1, builtGeneratorCount - (rightSlots - 1)),
            Mathf.Min(builtGeneratorCount - 1, leftSlots - 1));
        int rightGen = builtGeneratorCount - leftGen;
        int leftConsumers = Mathf.Clamp(
            Mathf.RoundToInt((float)builtConsumerCount * leftSlots / (leftSlots + rightSlots)),
            Mathf.Max(1, builtConsumerCount - (rightSlots - rightGen)),
            Mathf.Min(builtConsumerCount - 1, leftSlots - leftGen));
        int rightConsumers = builtConsumerCount - leftConsumers;

        for (int group = 0; group < builtNetworkCount; group++)
        {
            int first = plan.Count;
            Vector3 start = new Vector3(origin.x + group % groupCols * (cols * 3f + 7f),
                origin.y + group / groupCols * (rows * 5f + 7f), 0f);
            for (int i = 0; i < builtPoleCount; i++)
            {
                int row = i / cols, col = i % cols;
                if ((row & 1) != 0) col = cols - 1 - col;
                plan.Add(new NodeSpec { Position = start + new Vector3(col * 3f, row * 5f, 0f), Role = Role.Pole });
            }

            AddLeaves(first, leftPoles, leftGen, leftConsumers);
            AddLeaves(first + leftPoles, builtPoleCount - leftPoles, rightGen, rightConsumers);

            // Attach leaves to their local pole first, then join backbone segments
            // in balanced rounds. This avoids quadratic setup cost from repeatedly
            // merging a singleton into an already massive graph.
            for (int stride = 1; stride < builtPoleCount; stride *= 2)
            for (int i = stride - 1; i + 1 < builtPoleCount; i += stride * 2)
            {
                var link = new Link { A = first + i, B = first + i + 1, Bridge = i == leftPoles - 1 };
                links.Add(link);
                if (link.Bridge) bridges.Add(link);
            }
        }
    }

    private void AddLeaves(int firstPole, int poleCount, int generatorCount, int consumerCount)
    {
        int total = generatorCount + consumerCount;
        int slots = poleCount * 2;
        float generationPerNode = consumerCount * builtConsumerMW / (builtNormalPercent / 100f) / generatorCount;
        for (int i = 0; i < total; i++)
        {
            int slot = i * slots / total;
            int parent = firstPole + slot / 2;
            bool generator = (i + 1) * generatorCount / total > i * generatorCount / total;
            Vector3 position = plan[parent].Position + new Vector3(0f, (slot & 1) == 0 ? -1.5f : 1.5f, 0f);
            int leaf = plan.Count;
            plan.Add(new NodeSpec
            {
                Position = position,
                Role = generator ? Role.Generator : Role.Consumer,
                Megawatts = generator ? generationPerNode : builtConsumerMW
            });
            links.Add(new Link { A = parent, B = leaf });
        }
    }

    private void CreateNode(NodeSpec spec)
    {
        var obj = new GameObject($"Test {spec.Role} {nodes.Count + 1}");
        obj.transform.SetParent(root.transform, false);
        obj.transform.position = spec.Position;
        var node = obj.AddComponent<PowerNode>();
        nodes.Add(node); // Track immediately so an aborted creation is also cleaned up.
        node.EditorConfigureStressFixture(spec.Role == Role.Pole ? 4 : 1);
        if (!node.IsEditorStressFixture)
            throw new InvalidOperationException("테스트 노드를 초기화하지 못했어.");

        if (spec.Role == Role.Generator)
        {
            var producer = obj.AddComponent<PowerProducer>();
            producer.SetMaxGeneration(spec.Megawatts);
            producer.SetProducing(true);
        }
        else if (spec.Role == Role.Consumer)
        {
            var consumer = obj.AddComponent<PowerConsumer>();
            consumer.SetMaxConsumption(spec.Megawatts);
            // Keep demand disabled until the complete graph has been wired.
            consumer.SetPowerDemand(false);
            consumers.Add(consumer);
        }

        var renderer = obj.AddComponent<SpriteRenderer>();
        renderer.sprite = poleArt.sprite;
        renderer.sharedMaterial = poleArt.sharedMaterial;
        renderer.sortingLayerID = poleArt.sortingLayerID;
        renderer.sortingOrder = poleArt.sortingOrder;
        renderer.color = spec.Role == Role.Generator ? (Color)new Color32(120, 184, 90, 255)
            : spec.Role == Role.Consumer ? (Color)new Color32(229, 195, 85, 255) : Color.white;
        renderer.enabled = showVisuals;
        nodeRenderers.Add(renderer);
        manager.RegisterNode(node);
    }

    private bool Connect(Link link, out string reason)
    {
        PowerNode a = nodes[link.A], b = nodes[link.B];
        if (!PowerConnectionRules.CanConnect(a, b, PowerConnectionRules.DefaultMaxDistance, out reason))
            return false;
        if (!manager.Connect(a, b))
        {
            reason = "PowerNetworkManager 연결 실패";
            return false;
        }
        try
        {
            link.Cable = Object.Instantiate(cablePrefab, Vector3.zero, Quaternion.identity, root.transform);
            link.Cable.Initialize(a, b);
            var line = link.Cable.GetComponent<LineRenderer>();
            if (line != null) line.enabled = showVisuals;
            return true;
        }
        catch (Exception ex)
        {
            manager.Disconnect(a, b);
            if (link.Cable != null) Object.Destroy(link.Cable.gameObject);
            link.Cable = null;
            reason = ex.Message;
            return false;
        }
    }

    public void Tick(Action repaint)
    {
        if (!EditorApplication.isPlaying)
        {
            ResetAfterPlay();
            return;
        }
        if (EditorApplication.isPaused || lastFrame == Time.frameCount) return;
        lastFrame = Time.frameCount;
        if (!HasFixture)
        {
            if (Busy) phase = Phase.Idle;
            return;
        }

        if (manager == null || manager != PowerNetworkManager.Instance)
        {
            ClearFixture();
            error = "전력망 관리자가 변경됐어. 테스트를 다시 생성해.";
            repaint();
            return;
        }

        try
        {
            if (phase == Phase.CreatingNodes)
            {
                for (int i = 0; i < Batch && cursor < plan.Count; i++, cursor++)
                    CreateNode(plan[cursor]);
                if (cursor >= plan.Count)
                {
                    cursor = 0;
                    phase = Phase.Wiring;
                }
            }
            else if (phase == Phase.Wiring)
            {
                for (int i = 0; i < Batch && cursor < links.Count; i++, cursor++)
                {
                    if (!Connect(links[cursor], out string reason))
                        throw new InvalidOperationException($"전선 {cursor + 1}: {reason}");
                }
                if (cursor >= links.Count)
                {
                    CollectNetworks();
                    if (networks.Count != builtNetworkCount || bridges.Count != builtNetworkCount ||
                        nodes.Count != plan.Count || links.Count != nodes.Count - builtNetworkCount)
                        throw new InvalidOperationException("예상 연결 구조와 실제 전력망이 일치하지 않아.");
                    SetDemand(builtNormalPercent);
                    action = $"전력망 {networks.Count:N0}개 / 노드 {nodes.Count:N0}개 / 전선 {links.Count:N0}개 생성 완료";
                    StartMeasure("정상 부하");
                }
            }
            else if (phase == Phase.Measuring)
            {
                if (!measuringStarted)
                {
                    if (EditorApplication.timeSinceStartup < measureStart) return;
                    measuringStarted = true;
                    measureStart = EditorApplication.timeSinceStartup;
                    UpdateSnapshot();
                    gen0Start = GC.CollectionCount(0);
                    repaint();
                }
                if (Time.unscaledDeltaTime > 0) samples.Add(Time.unscaledDeltaTime * 1000f);
                if (EditorApplication.timeSinceStartup - measureStart >= sampleSeconds)
                {
                    int gc = GC.CollectionCount(0) - gen0Start;
                    if (samples.Count > 0)
                    {
                        samples.Sort();
                        float mean = samples.Average();
                        float p95 = samples[Mathf.Clamp(Mathf.CeilToInt(samples.Count * .95f) - 1, 0, samples.Count - 1)];
                        UpdateSnapshot();
                        measurements.Add($"[{measureLabel}] 평균 {mean:F2} ms ({1000f / mean:F1} FPS), P95 {p95:F2} ms, 최대 {samples[samples.Count - 1]:F2} ms\n" +
                            $"샘플 {samples.Count:N0}프레임 / Gen0 GC {gc}회\n{snapshot}");
                        if (measurements.Count > 8) measurements.RemoveAt(0);
                    }
                    phase = Phase.Idle;
                    repaint();
                }
            }
            else if (EditorApplication.timeSinceStartup - lastSnapshot >= 1)
            {
                lastSnapshot = EditorApplication.timeSinceStartup;
                UpdateSnapshot();
            }
        }
        catch (Exception ex)
        {
            error = "테스트 중단: " + ex.Message;
            Debug.LogException(ex);
            ClearFixture();
        }

        if (EditorApplication.timeSinceStartup - lastRepaint >= .25)
        {
            lastRepaint = EditorApplication.timeSinceStartup;
            repaint();
        }
    }

    private void StartMeasure(string label)
    {
        samples.Clear();
        samples.Capacity = Mathf.Max(samples.Capacity, sampleSeconds * 240);
        measureLabel = label;
        measuringStarted = false;
        measureStart = EditorApplication.timeSinceStartup + 2;
        phase = Phase.Measuring;
    }

    private void SetDemand(float percent)
    {
        currentPercent = percent;
        float amount = builtConsumerMW * percent / builtNormalPercent;
        foreach (PowerConsumer consumer in consumers)
        {
            if (consumer == null) continue;
            consumer.SetMaxConsumption(amount);
            consumer.SetPowerDemand(true);
        }
    }

    private void ChangeDemand(float percent, bool measure)
    {
        SetDemand(percent);
        action = $"부하 {percent:F0}% 적용 · 정전 상태는 실제 재가동 전까지 유지돼.";
        lastSnapshot = 0;
        if (measure && autoMeasure) StartMeasure($"부하 {percent:F0}%");
    }

    private void CollectNetworks()
    {
        networks.Clear();
        foreach (PowerNode node in nodes)
            if (node != null && node.Network != null) networks.Add(node.Network);
    }

    private void UpdateSnapshot()
    {
        CollectNetworks();
        float available = 0f, generation = 0f, demand = 0f;
        int tripped = 0, powered = 0;
        foreach (PowerNetwork network in networks)
        {
            available += network.AvailableGeneration;
            generation += network.CurrentGeneration;
            demand += network.CurrentConsumption;
            if (network.IsTripped) tripped++;
        }
        foreach (PowerConsumer consumer in consumers)
            if (consumer != null && consumer.HasPower) powered++;
        snapshot = $"전력망 {networks.Count:N0}개 (차단 {tripped:N0}) / 노드 {nodes.Count:N0}개 / 전선 {links.Count - bridgeCountOpen:N0}개\n" +
            $"전신주 {builtPoleCount * builtNetworkCount:N0} / 발전기 {builtGeneratorCount * builtNetworkCount:N0} / 소비 설비 {builtConsumerCount * builtNetworkCount:N0}\n" +
            $"발전 {generation:F1} / {available:F1} MW · 소비 {demand:F1} MW · 전력 공급 {powered:N0}/{consumers.Count:N0}대";
    }

    private void Restart()
    {
        error = "";
        CollectNetworks();
        int accepted = 0;
        var timer = Stopwatch.StartNew();
        foreach (PowerNetwork network in networks)
            if (network.TryRestart()) accepted++;
        timer.Stop();
        action = $"재가동 성공 {accepted:N0}/{networks.Count:N0}개 · 동기 처리 {timer.Elapsed.TotalMilliseconds:F2}ms";
        UpdateSnapshot();
        if (autoMeasure) StartMeasure("재가동 시도");
    }

    private void ToggleBridges(bool connect)
    {
        error = "";
        var timer = Stopwatch.StartNew();
        int count = 0;
        string failure = "";
        foreach (Link bridge in bridges)
        {
            if (connect)
            {
                if (bridge.Cable != null && bridge.Cable.IsInitialized) continue;
                if (!Connect(bridge, out string reason))
                {
                    failure = reason;
                    continue;
                }
                bridgeCountOpen--;
                count++;
            }
            else
            {
                if (bridge.Cable == null || !bridge.Cable.IsInitialized) continue;
                bridge.Cable.DisconnectAndDestroy();
                bridge.Cable = null;
                bridgeCountOpen++;
                count++;
            }
        }
        timer.Stop();
        UpdateSnapshot();
        int expected = builtNetworkCount + bridgeCountOpen;
        action = $"중앙 전선 {(connect ? "재연결" : "분리")} {count:N0}개 · 동기 처리 {timer.Elapsed.TotalMilliseconds:F2}ms\n" +
            $"실제 전력망 {networks.Count:N0}개 / 예상 {expected:N0}개" +
            (networks.Count == expected && string.IsNullOrEmpty(failure) ? " · 연결 구조 정상" : " · 연결 구조 확인 필요");
        if (!string.IsNullOrEmpty(failure)) error = failure;
        if (autoMeasure) StartMeasure(connect ? "재연결 후" : "분리 후");
    }

    private void ApplyVisibility()
    {
        foreach (Renderer renderer in nodeRenderers)
            if (renderer != null) renderer.enabled = showVisuals;
        foreach (Link link in links)
            if (link.Cable != null && link.Cable.TryGetComponent(out LineRenderer line))
                line.enabled = showVisuals;
    }

    private void ClearFixture()
    {
        if (root != null && Application.isPlaying)
        {
            // Fast cleanup is restricted to the isolated fixture. If ownership
            // ever fails, normal OnDisable/Disconnect cleanup remains authoritative.
            if (manager != null && !manager.EditorReleaseStressFixture(nodes))
                Debug.LogWarning("[MOTE] 테스트 망 소유권 검증 실패: 일반 해체 경로로 정리해.");
            root.SetActive(false);
            Object.Destroy(root);
        }
        ResetAfterPlay();
    }

    public void ResetAfterPlay()
    {
        root = null;
        manager = null;
        poleArt = null;
        cablePrefab = null;
        nodes.Clear();
        plan.Clear();
        consumers.Clear();
        links.Clear();
        bridges.Clear();
        networks.Clear();
        nodeRenderers.Clear();
        bridgeCountOpen = 0;
        cursor = 0;
        lastFrame = -1;
        snapshot = "";
        phase = Phase.Idle;
    }

    public void Dispose() => ClearFixture();
}
