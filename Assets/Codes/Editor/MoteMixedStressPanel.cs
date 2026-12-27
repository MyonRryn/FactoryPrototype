using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Profiling;
using Object = UnityEngine.Object;

// Play-mode only: a repeatable coal-powered iron plate production cell.
// No fake consumers, infinite feeders or production-rate overrides.
public sealed class MoteMixedStressPanel
{
    private sealed class Cell
    {
        public readonly List<BuildingInstance> Buildings = new List<BuildingInstance>();
        public readonly List<PowerCable> Cables = new List<PowerCable>();
        public readonly List<Vector3Int> Ore = new List<Vector3Int>();
        public readonly List<Vector3Int> Water = new List<Vector3Int>();
        public readonly List<IMachineStatusProvider> Machines = new List<IMachineStatusProvider>();
        public readonly List<PowerConsumer> Consumers = new List<PowerConsumer>();
        public FluidMachine Generator, Pump, Valve;
        public MinerOutput IronMiner;
        public BuildingInventory Storage;
        public BuildingInstance CoalLastBelt, WaterFirstPipe;
        public Vector3Int CoalLastCell, WaterFirstCell;
        public PowerNode GeneratorNode, GeneratorPole;
        public PowerCable GeneratorCable;
    }

    private readonly List<Cell> cells = new List<Cell>();
    private readonly List<float> samples = new List<float>();
    private readonly List<string> results = new List<string>();
    private BuildingPlacer placer;
    private BuildingData miner, belt, pipe, valve, pump, generator, smelter, constructor, storage, pole;
    private RecipeData ingotRecipe, plateRecipe;
    private ItemData coal, iron, plate;
    private GameObject coalOre, ironOre;
    private PowerCable cablePrefab;
    private Vector2Int origin = new Vector2Int(10, 10);
    private Vector2Int buildOrigin;
    private int count = 10, columns = 5, length = 2, seconds = 30, warmup = 20;
    private int buildCount, buildColumns, buildLength, cursor, skipped;
    private bool building, measuring, started, autoMeasure = true;
    private double begin, lastRepaint;
    private float startGameTime;
    private long baseline;
    private int gcStart, lastFrame = -1;
    private string message = "", label = "";
    private Vector2 scroll;
    public bool Busy => building || measuring;
    public bool HasFixture => cells.Count > 0;

    public void Draw()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.HelpBox("실제 채굴기 → 제련기 → 제작기 → 저장소와 석탄 발전·펌프·밸브를 설치하고 전선을 연결해. 초기 석탄/냉각수만 지급하며 이후에는 정상 생산으로 유지돼. 기존 공정이 없는 구역을 사용해.", MessageType.Info);
        using (new EditorGUI.DisabledScope(Busy))
        {
            origin = EditorGUILayout.Vector2IntField("시작 셀", origin);
            if (GUILayout.Button("카메라 위치를 시작 셀로"))
            {
                var p = Object.FindFirstObjectByType<BuildingPlacer>();
                if (p != null) origin = p.EditorStressCameraCell();
            }
            count = Mathf.Clamp(EditorGUILayout.IntField("독립 공정 수", count), 1, 300);
            columns = Mathf.Clamp(EditorGUILayout.IntField("가로 배치 수", columns), 1, 30);
            length = Mathf.Clamp(EditorGUILayout.IntField("구간 길이 (칸)", length), 2, 20);
            seconds = Mathf.Clamp(EditorGUILayout.IntField("측정 시간 (초)", seconds), 10, 120);
            warmup = Mathf.Clamp(EditorGUILayout.IntField("최소 준비 시간 (초)", warmup), 5, 120);
            autoMeasure = EditorGUILayout.Toggle("동작 후 자동 측정", autoMeasure);
            int width = (3 * length + 9) * Mathf.Min(count, columns);
            int height = 9 * Mathf.CeilToInt((float)count / columns);
            EditorGUILayout.LabelField("예상 배치 범위", $"{width} × {height}칸 (여백 포함)");
            if (GUILayout.Button("기존 복합 공정 교체 후 측정", GUILayout.Height(30))) StartBuild();
        }

        if (Busy)
        {
            EditorGUILayout.LabelField(building ? $"설치 {cursor}/{buildCount} / 완료 {cells.Count} / 제외 {skipped}"
                : !started ? $"준비 중 {Math.Max(0, begin - EditorApplication.timeSinceStartup):F1}초"
                : $"측정 중 {Math.Max(0, seconds - (EditorApplication.timeSinceStartup - begin)):F1}초");
            if (GUILayout.Button("중단"))
            {
                building = measuring = false;
                placer?.EditorMixedRefreshWaterCollision();
                message = "중단했어. 완성된 공정은 유지돼.";
            }
        }

        using (new EditorGUI.DisabledScope(Busy || !HasFixture))
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("복합 공정 동작 테스트", EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"완성 {cells.Count}개 / 설비 {cells.Sum(c => c.Buildings.Count(b => b != null))}개");
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("저장소 포화")) Act("저장소 포화", FillStorage);
                if (GUILayout.Button("저장소 비우기")) Act("저장소 비우기", ClearStorage);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("석탄 공급 차단")) Act("석탄 차단", CutCoal);
                if (GUILayout.Button("석탄 공급 복구")) Act("석탄 복구", RestoreCoal);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("유량 0 (밸브)")) Act("냉각수 차단", c => c.Valve?.SetRate(0));
                if (GUILayout.Button("유량 60 (밸브)")) Act("냉각수 복구", c => c.Valve?.SetRate(60));
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("발전기 전선 분리")) Act("전선 분리", CutPower);
                if (GUILayout.Button("발전기 전선 연결")) Act("전선 연결", RestorePower);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("공정별 벨트·배관 해체")) Act("벨트·배관 해체", CutLogistics);
                if (GUILayout.Button("벨트·배관 복원")) Act("벨트·배관 복원", RestoreLogistics);
            }
            if (GUILayout.Button("시동용 연료·물 보충 / 재가동")) Act("재가동", Restart);
            if (GUILayout.Button("현재 복합 공정 측정", GUILayout.Height(24))) StartMeasure("현재 공정", false);
            if (GUILayout.Button("테스트 복합 공정 삭제")) { Clear(); message = "복합 공정을 삭제했어."; }
        }
        if (!string.IsNullOrEmpty(message)) EditorGUILayout.HelpBox(message, MessageType.Info);
        foreach (string result in results) EditorGUILayout.HelpBox(result, MessageType.None);
        EditorGUILayout.HelpBox("P키로 유체 모드를 켠 뒤 다시 측정할 수 있어. 유량 차단은 잔류 냉각수가 소진될 때까지 발전이 유지돼. 전원·냉각수가 모두 끊기면 시동용 보충이 필요해. 프레임 수치는 씬 전체, 생산량·상태는 이 탭에서 생성한 공정만 집계해.", MessageType.Info);
        EditorGUILayout.EndScrollView();
    }

    private BuildingData Find(string id) => placer.AvailableBuildings.FirstOrDefault(b => b != null && b.BuildingId == id && b.Prefab != null);
    private bool Resolve()
    {
        placer = Object.FindFirstObjectByType<BuildingPlacer>();
        if (placer == null || PowerNetworkManager.Instance == null || ItemDatabase.Instance == null) return false;
        miner = Find("miner"); belt = Find("conveyor"); pipe = Find("pipemk1"); valve = Find("pipevalve");
        pump = Find("pumpmk1"); generator = Find("coalgenerator"); smelter = Find("smelter");
        constructor = Find("constructor"); storage = Find("storage"); pole = Find("power_pole");
        coal = ItemDatabase.Instance.GetItemData("coal");
        iron = ItemDatabase.Instance.GetItemData("iron_ore");
        plate = ItemDatabase.Instance.GetItemData("iron_plate");
        coalOre = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Backgrounds/CoalOre.prefab");
        ironOre = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Backgrounds/IronOre.prefab");
        ingotRecipe = AssetDatabase.LoadAssetAtPath<RecipeData>("Assets/Codes/Data/Generated/Recipes/iron_ingot_refiner.asset");
        plateRecipe = AssetDatabase.LoadAssetAtPath<RecipeData>("Assets/Codes/Data/Generated/Recipes/iron_plate_constructor.asset");
        cablePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Buildings/PowerCable.prefab")?.GetComponent<PowerCable>();
        return new[] { miner, belt, pipe, valve, pump, generator, smelter, constructor, storage, pole }.All(b => b != null)
            && coal != null && iron != null && plate != null && coalOre != null && ironOre != null &&
            ingotRecipe != null && plateRecipe != null && cablePrefab != null;
    }

    private void StartBuild()
    {
        Clear();
        results.Clear();
        if (!Resolve())
        {
            message = "건설 관리자, 전력 관리자, 아이템, 레시피 또는 필요한 프리팹이 없어. 데이터 컴파일과 씬을 확인해.";
            return;
        }
        if (!placer.IsFluidMode) placer.CancelCurrentMode();
        buildOrigin = origin; buildLength = length; buildColumns = columns; buildCount = count;
        cursor = skipped = 0;
        building = true;
        message = "";
    }

    private static Vector3Int At(Vector3Int a, int x, int y) => a + new Vector3Int(x, y, 0);

    private BuildingInstance Place(Cell c, BuildingData data, Vector3Int at)
    {
        if (!placer.EditorPlaceStressBuilding(data, at, out var instance))
            throw new InvalidOperationException($"{data.DisplayName} 설치 불가 ({at})");
        c.Buildings.RemoveAll(b => b == null);
        c.Buildings.Add(instance);
        return instance;
    }

    private void AddOre(Cell c, Vector3Int at, ItemData item, GameObject prefab)
    {
        if (!placer.EditorMixedAddOre(at, item, prefab, out bool created))
            throw new InvalidOperationException($"자원 배치 불가 ({at})");
        if (created) c.Ore.Add(at);
    }

    private T Need<T>(BuildingInstance instance) where T : Component
    {
        var found = instance.GetComponentInChildren<T>(true);
        if (found == null) throw new InvalidOperationException($"{instance.name}: {typeof(T).Name} 없음");
        return found;
    }

    private void TrackMachine(Cell c, BuildingInstance b, IMachineStatusProvider status)
    {
        c.Machines.Add(status);
        var consumer = b.GetComponent<PowerConsumer>();
        if (consumer != null) c.Consumers.Add(consumer);
    }

    private PowerCable Wire(Cell c, PowerNode a, PowerNode b)
    {
        if (!PowerConnectionRules.CanConnect(a, b, PowerConnectionRules.DefaultMaxDistance, out string reason))
            throw new InvalidOperationException("전선 연결 불가: " + reason);
        var manager = PowerNetworkManager.Instance;
        if (manager == null || !manager.Connect(a, b))
            throw new InvalidOperationException("전력망 연결 실패");
        PowerCable cable = null;
        try
        {
            cable = Object.Instantiate(cablePrefab);
            cable.Initialize(a, b);
            c.Cables.Add(cable);
            return cable;
        }
        catch
        {
            manager.Disconnect(a, b);
            if (cable != null) Object.Destroy(cable.gameObject);
            throw;
        }
    }

    private bool BuildCell(Vector3Int a)
    {
        int l = buildLength, g = l + 2, s = l + 1, k = 2 * l + 3, end = 3 * l + 5;
        if (!placer.EditorMixedAreaFree(a, end + 2, 7))
        {
            message = "일부 영역에 기존 설비·물·플레이어가 있거나 바닥/물 타일맵을 사용할 수 없어 제외했어.";
            return false;
        }
        var c = new Cell();
        try
        {
            AddOre(c, At(a, 0, 0), iron, ironOre);
            AddOre(c, At(a, 0, 4), coal, coalOre);
            for (int x = 0; x < 2; x++)
            for (int y = 5; y < 7; y++)
            {
                var at = At(a, x, y);
                if (!placer.EditorMixedAddWater(at)) throw new InvalidOperationException("펌프 수면 생성 실패 " + at);
                c.Water.Add(at);
            }
            // Build sources first so normal conveyor orientation and output locks are used.
            var ironB = Place(c, miner, At(a, 0, 0));
            c.IronMiner = Need<MinerOutput>(ironB);
            TrackMachine(c, ironB, c.IronMiner);
            var coalB = Place(c, miner, At(a, 0, 4));
            TrackMachine(c, coalB, Need<MinerOutput>(coalB));
            var pumpB = Place(c, pump, At(a, 0, 5));
            c.Pump = Need<FluidMachine>(pumpB);
            TrackMachine(c, pumpB, c.Pump);
            for (int x = 1; x < g; x++)
                c.CoalLastBelt = Place(c, belt, At(a, x, 4));
            c.CoalLastCell = At(a, g - 1, 4);
            c.WaterFirstCell = At(a, 2, 5);
            c.WaterFirstPipe = Place(c, pipe, c.WaterFirstCell);
            for (int x = 3; x < g - 1; x++) Place(c, pipe, At(a, x, 5));
            c.Valve = Need<FluidMachine>(Place(c, valve, At(a, g - 1, 5)));
            var genB = Place(c, generator, At(a, g, 4));
            c.Generator = Need<FluidMachine>(genB);
            TrackMachine(c, genB, c.Generator);

            for (int x = 1; x < s; x++) Place(c, belt, At(a, x, 0));
            var smeltB = Place(c, smelter, At(a, s, 0));
            var refiner = Need<SmelterBuilding>(smeltB);
            refiner.SetRecipe(ingotRecipe);
            TrackMachine(c, smeltB, refiner);
            for (int x = s + 2; x < k; x++) Place(c, belt, At(a, x, 0));
            var makeB = Place(c, constructor, At(a, k, 0));
            var maker = Need<ConstructorBuilding>(makeB);
            maker.SetRecipe(plateRecipe);
            TrackMachine(c, makeB, maker);
            for (int x = k + 2; x < end; x++) Place(c, belt, At(a, x, 0));
            c.Storage = Need<BuildingInventory>(Place(c, storage, At(a, end, 0)));

            var poles = new List<PowerNode>();
            for (int x = 0; x <= k + 1; x += 4)
                poles.Add(Need<PowerNode>(Place(c, pole, At(a, x, 2))));
            for (int i = 1; i < poles.Count; i++) Wire(c, poles[i - 1], poles[i]);

            if (!placer.EditorMixedBootstrap(c.Generator, coal)) throw new InvalidOperationException("석탄 발전기 시동 실패");
            c.GeneratorNode = Need<PowerNode>(genB);
            var leaves = new[] { pumpB, coalB, ironB, genB, smeltB, makeB };
            foreach (var leaf in leaves)
            {
                var node = Need<PowerNode>(leaf);
                var closest = poles.Where(p => PowerConnectionRules.CanConnect(p, node,
                    PowerConnectionRules.DefaultMaxDistance, out _))
                    .OrderBy(p => Vector2.Distance(p.ConnectionPosition, node.ConnectionPosition)).FirstOrDefault();
                if (closest == null) throw new InvalidOperationException($"{leaf.name}: 연결 가능한 전신주 없음");
                var cable = Wire(c, closest, node);
                if (node == c.GeneratorNode) { c.GeneratorCable = cable; c.GeneratorPole = closest; }
            }
            cells.Add(c);
            return true;
        }
        catch (Exception error)
        {
            DestroyCell(c);
            message = "일부 공정 제외: " + error.Message;
            return false;
        }
    }

    private void FillStorage(Cell c)
    {
        if (c.Storage != null) c.Storage.AddItem(plate, (int)Math.Min(int.MaxValue, (long)c.Storage.Slots.Count * plate.MaxStack));
    }
    private void ClearStorage(Cell c)
    {
        if (c.Storage == null) return;
        int n = c.Storage.GetItemCount(plate);
        if (n > 0) c.Storage.RemoveItem(plate, n);
    }
    private void CutCoal(Cell c)
    {
        if (c.CoalLastBelt != null) placer.EditorDeleteMixedBuilding(c.CoalLastBelt);
        c.CoalLastBelt = null;
        if (c.Generator != null) c.Generator.EditorEmptyMixedCoal();
    }
    private void RestoreCoal(Cell c)
    {
        if (c.CoalLastBelt == null) c.CoalLastBelt = Place(c, belt, c.CoalLastCell);
    }
    private void CutLogistics(Cell c)
    {
        if (c.CoalLastBelt != null) placer.EditorDeleteMixedBuilding(c.CoalLastBelt);
        if (c.WaterFirstPipe != null) placer.EditorDeleteMixedBuilding(c.WaterFirstPipe);
        c.CoalLastBelt = c.WaterFirstPipe = null;
    }
    private void RestoreLogistics(Cell c)
    {
        RestoreCoal(c);
        if (c.WaterFirstPipe == null) c.WaterFirstPipe = Place(c, pipe, c.WaterFirstCell);
    }
    private void CutPower(Cell c)
    {
        if (c.GeneratorCable != null && c.GeneratorCable.IsInitialized) c.GeneratorCable.DisconnectAndDestroy();
        c.GeneratorCable = null;
    }
    private void RestorePower(Cell c)
    {
        if (c.GeneratorCable != null && c.GeneratorCable.IsInitialized) return;
        c.GeneratorCable = Wire(c, c.GeneratorPole, c.GeneratorNode);
    }
    private void Restart(Cell c)
    {
        if (c.Generator == null) return;
        if (c.GeneratorCable == null || !c.GeneratorCable.IsInitialized) RestorePower(c);
        placer.EditorMixedBootstrap(c.Generator, coal);
        c.GeneratorNode?.Network?.TryRestart();
    }

    private void Act(string title, Action<Cell> action)
    {
        var timer = System.Diagnostics.Stopwatch.StartNew();
        int failed = 0;
        string detail = "";
        foreach (var c in cells)
            try { action(c); }
            catch (Exception e) { failed++; detail = e.Message; }
        message = $"{title}: {cells.Count - failed}/{cells.Count}개 / 동작 {timer.Elapsed.TotalMilliseconds:F1} ms" + (failed > 0 ? " / " + detail : "");
        if (autoMeasure) StartMeasure(title, false);
    }

    private long StoredOutput()
    {
        long result = 0;
        foreach (var c in cells) if (c.Storage != null) result += c.Storage.GetItemCount(plate);
        return result;
    }

    private void StartMeasure(string title, bool initial)
    {
        if (cells.Count == 0) return;
        label = title;
        samples.Clear();
        samples.Capacity = Mathf.Max(samples.Capacity, seconds * 240);
        started = false;
        measuring = true;
        begin = EditorApplication.timeSinceStartup + (initial ? Mathf.Max(warmup, 3 * buildLength + 12) : 2);
    }

    public void Tick(Action repaint)
    {
        if (!EditorApplication.isPlaying || EditorApplication.isPaused || lastFrame == Time.frameCount) return;
        lastFrame = Time.frameCount;
        if (!Busy) return;
        if (placer == null) { building = measuring = false; return; }
        if (building)
        {
            // Complete and wire one independent unit per frame; never leave a partial unit alive.
            int x = cursor % buildColumns * (3 * buildLength + 9);
            int y = cursor / buildColumns * 9;
            if (!BuildCell(new Vector3Int(buildOrigin.x + x, buildOrigin.y + y, 0))) skipped++;
            cursor++;
            if (cursor >= buildCount)
            {
                building = false;
                placer.EditorMixedRefreshWaterCollision();
                message = $"완성 {cells.Count}/{buildCount}개 / 제외 {skipped}개" + (skipped > 0 ? "\n" + message : "");
                if (HasFixture) StartMeasure("정상 공정", true);
            }
        }
        else if (measuring)
        {
            if (!started)
            {
                if (EditorApplication.timeSinceStartup < begin) return;
                baseline = StoredOutput();
                gcStart = GC.CollectionCount(0);
                startGameTime = Time.time;
                begin = EditorApplication.timeSinceStartup;
                started = true;
                return;
            }
            if (Time.unscaledDeltaTime > 0f) samples.Add(Time.unscaledDeltaTime * 1000f);
            if (EditorApplication.timeSinceStartup - begin >= seconds)
            {
                FinishMeasure();
                measuring = false;
                repaint();
            }
        }
        if (EditorApplication.timeSinceStartup - lastRepaint >= .25)
        {
            lastRepaint = EditorApplication.timeSinceStartup;
            repaint();
        }
    }

    private void FinishMeasure()
    {
        if (samples.Count == 0) return;
        samples.Sort();
        float mean = samples.Average();
        float p95 = samples[Mathf.Clamp(Mathf.CeilToInt(samples.Count * .95f) - 1, 0, samples.Count - 1)];
        float elapsed = Mathf.Max(.001f, Time.time - startGameTime);
        long made = StoredOutput() - baseline;
        int running = 0, blocked = 0, input = 0, power = 0, machines = 0, supplied = 0, demand = 0, cooling = 0, poweredGenerators = 0;
        float water = 0f, mw = 0f, consumption = 0f, nominal = 0f;
        foreach (var c in cells)
        {
            foreach (var m in c.Machines)
            {
                if (m is Component component && component == null) continue;
                machines++;
                switch (m.GetMachineStatus().Kind)
                {
                    case MachineStatusKind.Running: running++; break;
                    case MachineStatusKind.OutputBlocked: blocked++; break;
                    case MachineStatusKind.InputShortage: input++; break;
                    case MachineStatusKind.PowerUnavailable: power++; break;
                }
            }
            foreach (var p in c.Consumers)
            {
                if (p == null || !p.WantsPower) continue;
                demand++;
                if (p.HasPower) supplied++;
                consumption += p.CurrentConsumption;
            }
            if (c.Generator != null)
            {
                mw += c.Generator.GenerationMW;
                if (c.Generator.HasCoolingWater) cooling++;
                if (c.Generator.Running) poweredGenerators++;
            }
            if (c.Pump != null) water += c.Pump.OutflowLitersPerMinute;
            // Recipe chain: ore -> ingot -> plate, with rate limited by its slowest stage.
            if (c.IronMiner != null && ingotRecipe.inputs.Count == 1 && ingotRecipe.outputs.Count == 1 &&
                plateRecipe.inputs.Count == 1 && plateRecipe.outputs.Count == 1)
            {
                float oreRate = 60f / c.IronMiner.SecondsPerOutput;
                float ingotRate = Mathf.Min(oreRate / Mathf.Max(1, ingotRecipe.inputs[0].amount),
                    60f / Mathf.Max(.05f, ingotRecipe.craftTime)) * ingotRecipe.outputs[0].amount;
                nominal += Mathf.Min(ingotRate / Mathf.Max(1, plateRecipe.inputs[0].amount),
                    60f / Mathf.Max(.05f, plateRecipe.craftTime)) * plateRecipe.outputs[0].amount;
            }
        }
        string summary = $"[{label}] 평균 {mean:F2} ms ({1000f / mean:F1} FPS), P95 {p95:F2} ms, 최대 {samples[samples.Count - 1]:F2} ms\n" +
            $"샘플 {samples.Count}프레임 / Gen0 GC {GC.CollectionCount(0) - gcStart}회 / Unity 할당 {Profiler.GetTotalAllocatedMemoryLong() / 1048576f:F1} MB\n" +
            $"공정 {cells.Count}개 / 철판 도착 {made}개 ({made * 60f / elapsed:F1}/분, 명목 {nominal:F1}/분, 게임 시간 {elapsed:F1}초)\n" +
            $"종료 시 생산 가동 {running}/{machines}대 / 출력 정체 {blocked} / 입력 부족 {input} / 전력 부족 {power}\n" +
            $"요구 설비 전력 {supplied}/{demand}대 / 발전 {mw:F1} MW · 요구 {consumption:F1} MW / 발전기 가동 {poweredGenerators}/{cells.Count}\n" +
            $"냉각수 보유 발전기 {cooling}/{cells.Count} / 펌프 최근 합계 {water:F1} L/min";
        results.Insert(0, summary);
        if (results.Count > 12) results.RemoveAt(results.Count - 1);
    }

    private void DestroyCell(Cell c)
    {
        foreach (var cable in c.Cables)
            if (cable != null && cable.IsInitialized) cable.DisconnectAndDestroy();
        if (placer == null) return;
        for (int i = c.Buildings.Count - 1; i >= 0; i--)
            placer.EditorDeleteMixedBuilding(c.Buildings[i]);
        foreach (var at in c.Water) placer.EditorMixedRemoveTerrain(at, true);
        foreach (var at in c.Ore) placer.EditorMixedRemoveTerrain(at, false);
    }

    private void Clear()
    {
        building = measuring = false;
        if (EditorApplication.isPlaying)
        {
            foreach (var c in cells) DestroyCell(c);
            if (placer != null) placer.EditorMixedRefreshWaterCollision();
        }
        cells.Clear();
        samples.Clear();
    }

    public void Dispose() => Clear();
    public void ResetAfterPlay()
    {
        building = measuring = false;
        cells.Clear();
        samples.Clear();
        placer = null;
        lastFrame = -1;
    }
}
