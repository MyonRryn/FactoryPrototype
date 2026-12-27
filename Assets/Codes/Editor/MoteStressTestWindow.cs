using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public sealed class MoteStressTestWindow : EditorWindow
{
    private const int BuildBatch = 40;
    private int tab;
    private MotePowerStressPanel powerPanel;
    private MoteMixedStressPanel mixedPanel;
    private enum Phase { Idle, Building, Seeding, Measuring }
    private Phase phase;
    private BuildingPlacer placer;
    private BuildingData[] choices = Array.Empty<BuildingData>();
    private string[] labels = Array.Empty<string>();
    private int selected;
    private Vector2Int origin = new Vector2Int(10, 10);
    private int columns = 50, rows = 10, rowGap = 1;
    private bool seed = true;
    private int sampleSeconds = 10;

    private readonly List<BuildingInstance> placed = new List<BuildingInstance>();
    private readonly List<float> samples = new List<float>();
    private BuildingData recipe;
    private ItemOnBelt itemPrefab;
    private ItemData itemData;
    private int cursor, skipped, seeded, lastFrame = -1, gcStart;
    private int fixtureColumns, fixtureRows, fixtureGap;
    private Vector2Int fixtureOrigin;
    private bool fixtureSeed;
    private double measureStart, lastRepaint;
    private bool measureStarted;
    private string result = "";

    [MenuItem("MOTE/관리자/대규모 공정 테스트")]
    private static void Open()
    {
        var window = GetWindow<MoteStressTestWindow>("MOTE 부하 테스트");
        window.minSize = new Vector2(360, 340);
        window.Show();
    }

    private void OnEnable()
    {
        powerPanel = new MotePowerStressPanel();
        mixedPanel = new MoteMixedStressPanel();
        EditorApplication.update += Tick;
    }

    private void OnDisable()
    {
        EditorApplication.update -= Tick;
        powerPanel?.Dispose();
        powerPanel = null;
        mixedPanel?.Dispose();
        mixedPanel = null;
    }

    private void OnGUI()
    {
        if (!EditorApplication.isPlaying)
        {
            EditorGUILayout.HelpBox("Play 모드에서만 테스트 공정을 설치할 수 있어. Play 종료 시 사라져.", MessageType.Info);
            return;
        }
        if (powerPanel == null) powerPanel = new MotePowerStressPanel();
        if (mixedPanel == null) mixedPanel = new MoteMixedStressPanel();
        using (new EditorGUI.DisabledScope(phase != Phase.Idle || powerPanel.Busy || mixedPanel.Busy))
            tab = GUILayout.Toolbar(tab, new[] { "물류 / 유체 / 설비", "전력망", "복합 공정" });
        EditorGUILayout.Space();
        if (tab == 2)
        {
            if (powerPanel.HasFixture) EditorGUILayout.HelpBox("전력망 테스트가 남아 있어. 프레임 측정에 함께 포함돼.", MessageType.Warning);
            mixedPanel.Draw();
            return;
        }
        if (mixedPanel.HasFixture) EditorGUILayout.HelpBox("복합 공정이 남아 있어. 프레임 측정에 함께 포함돼.", MessageType.Warning);
        if (tab == 1)
        {
            powerPanel.Draw();
            return;
        }
        if (powerPanel.HasFixture)
            EditorGUILayout.HelpBox("전력망 테스트가 현재 씬에 남아 있어. 별도 측정 시 함께 부하에 포함돼.", MessageType.Warning);

        if (placer == null) Resolve();
        if (placer == null || choices.Length == 0)
        {
            EditorGUILayout.HelpBox("BuildingPlacer 또는 설치 가능한 건물이 없어.", MessageType.Warning);
            return;
        }

        bool busy = phase != Phase.Idle;
        EditorGUILayout.HelpBox("비어 있는 구역에 실제 설치 규칙으로 여러 줄의 건물을 설치해. 물류·배관의 시드 재료는 테스트용이며, 발전·가공은 직접 연결해야 해.", MessageType.Info);
        using (new EditorGUI.DisabledScope(busy))
        {
            selected = EditorGUILayout.Popup("건물", selected, labels);
            origin = EditorGUILayout.Vector2IntField("시작 셀", origin);
            if (GUILayout.Button("카메라 위치를 시작 셀로")) origin = placer.EditorStressCameraCell();
            columns = Mathf.Clamp(EditorGUILayout.IntField("한 줄 길이", columns), 1, 150);
            rows = Mathf.Clamp(EditorGUILayout.IntField("줄 수", rows), 1, 30);
            rowGap = Mathf.Clamp(EditorGUILayout.IntField("줄 사이 빈 칸", rowGap), 1, 10);
            seed = EditorGUILayout.Toggle("벨트/파이프 재료 채우기", seed);
            sampleSeconds = Mathf.Clamp(EditorGUILayout.IntField("측정 시간(초)", sampleSeconds), 5, 60);
            EditorGUILayout.LabelField("설치 시도 수", (columns * rows).ToString());
            if (GUILayout.Button("테스트 공정 설치 후 측정", GUILayout.Height(30))) StartFixture();
            if (GUILayout.Button("현재 공정만 측정", GUILayout.Height(24)))
            {
                result = "";
                StartMeasure();
            }
        }

        if (busy)
        {
            string status = phase == Phase.Building ? $"설치 중 {cursor}/{fixtureColumns * fixtureRows}"
                : phase == Phase.Seeding ? $"채우는 중 {cursor}/{placed.Count}"
                : !measureStarted ? "측정 준비 중 (2초)"
                : $"측정 중 {Math.Max(0, sampleSeconds - (EditorApplication.timeSinceStartup - measureStart)):F1}초";
            EditorGUILayout.LabelField(status);
            if (GUILayout.Button("중단"))
            {
                phase = Phase.Idle;
                result = "중단했어. 이미 설치한 테스트 건물은 Play 모드 종료 전까지 유지돼.";
            }
        }

        if (!string.IsNullOrEmpty(result)) EditorGUILayout.HelpBox(result, MessageType.None);
        EditorGUILayout.HelpBox("Profiler에서 MOTE.Logistics.Output / MOTE.Power.Tick / MOTE.Fluid.Tick / MOTE.Fluid.Visuals / MOTE.Status.Tick도 확인할 수 있어. 에디터 측정값은 빌드 성능과 다를 수 있어.", MessageType.Info);
    }

    private void Resolve()
    {
        placer = UnityEngine.Object.FindFirstObjectByType<BuildingPlacer>();
        if (placer == null) return;
        choices = placer.AvailableBuildings.Where(b => b != null && b.Prefab != null &&
            b.BuildingId != "power_line" && b.Prefab.GetComponentInChildren<HubBuilding>(true) == null).ToArray();
        labels = choices.Select(b => b.DisplayName).ToArray();
        int conveyor = Array.FindIndex(choices, b => b.Prefab.GetComponent<ConveyorTransport>() != null);
        selected = conveyor >= 0 ? conveyor : 0;
    }

    private void StartFixture()
    {
        recipe = choices[selected];
        fixtureOrigin = origin;
        fixtureColumns = columns;
        fixtureRows = rows;
        fixtureGap = rowGap;
        fixtureSeed = seed;
        placed.Clear();
        cursor = skipped = seeded = 0;
        result = "";
        itemPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Items/ItemOnBelt.prefab")
            ?.GetComponent<ItemOnBelt>();
        itemData = ItemDatabase.Instance != null ? ItemDatabase.Instance.GetItemData("coal") : null;
        // Keep fluid diagnostics active when benchmarking pipe rendering.
        // Construction and dismantle modes must still be cancelled.
        if (!placer.IsFluidMode) placer.CancelCurrentMode();
        phase = Phase.Building;
    }

    private void StartMeasure()
    {
        samples.Clear();
        samples.Capacity = Mathf.Max(samples.Capacity, sampleSeconds * 240);
        measureStart = EditorApplication.timeSinceStartup + 2;
        measureStarted = false;
        phase = Phase.Measuring;
    }

    private void Tick()
    {
        if (!EditorApplication.isPlaying)
        {
            powerPanel?.ResetAfterPlay();
            mixedPanel?.ResetAfterPlay();
            phase = Phase.Idle;
            placer = null;
            placed.Clear();
            lastFrame = -1;
            return;
        }
        if (powerPanel != null && (tab == 1 || powerPanel.Busy)) powerPanel.Tick(Repaint);
        if (mixedPanel != null && (tab == 2 || mixedPanel.Busy)) mixedPanel.Tick(Repaint);

        if (phase == Phase.Idle || EditorApplication.isPaused || lastFrame == Time.frameCount) return;
        lastFrame = Time.frameCount;
        if (placer == null)
        {
            phase = Phase.Idle;
            return;
        }

        if (phase == Phase.Building)
        {
            int total = fixtureColumns * fixtureRows;
            Vector2Int footprint = recipe.FootprintSize;
            bool line = recipe.Prefab.GetComponent<ConveyorTransport>() != null ||
                        recipe.Prefab.GetComponent<PipeBuilding>() != null;
            int stepX = footprint.x + (line ? 0 : 1);
            int stepY = footprint.y + fixtureGap;
            for (int i = 0; i < BuildBatch && cursor < total; i++, cursor++)
            {
                var cell = new Vector3Int(fixtureOrigin.x + cursor % fixtureColumns * stepX,
                    fixtureOrigin.y + cursor / fixtureColumns * stepY, 0);
                if (placer.EditorPlaceStressBuilding(recipe, cell, out var instance))
                    placed.Add(instance);
                else skipped++;
            }
            if (cursor >= total)
            {
                result = $"설치 {placed.Count}개 / 건너뜀 {skipped}개";
                cursor = 0;
                if (placed.Count == 0)
                {
                    phase = Phase.Idle;
                    result += "\n설치 가능한 빈 구역을 선택해 줘.";
                    Repaint();
                    return;
                }
                if (fixtureSeed && line) phase = Phase.Seeding;
                else StartMeasure();
            }
        }
        else if (phase == Phase.Seeding)
        {
            for (int i = 0; i < BuildBatch && cursor < placed.Count; i++, cursor += 2)
                if (placer.EditorSeedStressBuilding(placed[cursor], itemPrefab, itemData)) seeded++;
            if (cursor >= placed.Count)
            {
                result += $" / 시드 {seeded}개";
                StartMeasure();
            }
        }
        else if (phase == Phase.Measuring)
        {
            if (!measureStarted)
            {
                if (EditorApplication.timeSinceStartup < measureStart) return;
                measureStarted = true;
                gcStart = GC.CollectionCount(0);
                measureStart = EditorApplication.timeSinceStartup;
            }
            if (Time.unscaledDeltaTime > 0) samples.Add(Time.unscaledDeltaTime * 1000f);
            if (EditorApplication.timeSinceStartup - measureStart >= sampleSeconds)
            {
                if (samples.Count > 0)
                {
                    samples.Sort();
                    float mean = samples.Average();
                    float p95 = samples[Mathf.Clamp(Mathf.CeilToInt(samples.Count * .95f) - 1, 0, samples.Count - 1)];
                    string summary = $"평균 {mean:F2} ms ({1000f / mean:F1} FPS), P95 {p95:F2} ms, 최대 {samples[samples.Count - 1]:F2} ms\n" +
                        $"샘플 {samples.Count}프레임 / Gen0 GC {GC.CollectionCount(0) - gcStart}회";
                    result = string.IsNullOrEmpty(result) ? summary : result + "\n" + summary;
                }
                phase = Phase.Idle;
                Repaint();
            }
        }

        if (EditorApplication.timeSinceStartup - lastRepaint >= .25)
        {
            lastRepaint = EditorApplication.timeSinceStartup;
            Repaint();
        }
    }
}
