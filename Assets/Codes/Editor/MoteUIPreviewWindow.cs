using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Play-mode only. Use the scene's controllers so the preview tests production bindings.
public sealed class MoteUIPreviewWindow : EditorWindow
{
    private enum Page
    {
        Inventory, Chest, Workbench, Research, Building, Miner, TempMiner,
        Smelter, Constructor, BiomassBurner, Guide, BuildCost, Refund, Power,
        Prompt, Pickup, HubArrow, Mining
    }

    private static readonly string[] Titles =
    {
        "인벤토리", "저장고 · 허브 보관함", "작업대", "연구소", "건설 메뉴",
        "채굴기", "임시 채굴기", "제련기", "제작기", "발전기 · 전력 그래프",
        "기본 키 안내", "건축 비용 · 건축 모드", "해체 환급 · 해체 모드", "전력 연결 모드",
        "상호작용 안내", "아이템 획득 효과", "허브 방향 화살표", "자동 채굴 표시"
    };

    [SerializeField] private bool samples = true;
    private Vector2 scroll;
    [NonSerialized] private GameObject sandbox;
    [NonSerialized] private GameObject extra;
    [NonSerialized] private HubEdgeArrow arrow;
    [NonSerialized] private ModeBorderUI border;
    private ModeBorderUI.Mode oldMode, previewMode;
    private Func<bool> visible;
    private Action close;
    private string error;
    private int selected = -1;

    [MenuItem("MOTE/UI/Close Developer Preview")]
    private static void CloseAllPreviews()
    {
        foreach (var window in Resources.FindObjectsOfTypeAll<MoteUIPreviewWindow>())
            window.ResetPreview();
    }

    [MenuItem("MOTE/UI/Developer Preview")]
    public static void ShowWindow()
    {
        var window = GetWindow<MoteUIPreviewWindow>("MOTE UI");
        window.minSize = new Vector2(300, 330);
        window.Show();
    }

    private void OnEnable()
    {
        EditorApplication.playModeStateChanged += ModeChanged;
        selected = -1;
    }

    private void OnDisable()
    {
        EditorApplication.playModeStateChanged -= ModeChanged;
        ResetPreview();
    }

    private void ModeChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingPlayMode) ResetPreview();
        Repaint();
    }

    private void Update()
    {
        if (selected >= 0 && (!sandbox || (visible != null && !visible())))
            ResetPreview();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("MOTE   /   UI 미리보기", EditorStyles.boldLabel);
        if (!Application.isPlaying)
        {
            EditorGUILayout.HelpBox("UndergroundScene을 열고 Play를 눌러 줘.", MessageType.Info);
            return;
        }

        EditorGUI.BeginChangeCheck();
        samples = EditorGUILayout.ToggleLeft("샘플 아이템 채우기", samples);
        if (EditorGUI.EndChangeCheck() && selected >= 0) ShowPage((Page)selected);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("이전", GUILayout.Height(26)))
                ShowPage((Page)(selected <= 0 ? Titles.Length - 1 : selected - 1));
            if (GUILayout.Button("미리보기 닫기", GUILayout.Height(26))) ResetPreview();
            if (GUILayout.Button("다음", GUILayout.Height(26)))
                ShowPage((Page)((selected + 1) % Titles.Length));
        }
        if (!string.IsNullOrEmpty(error)) EditorGUILayout.HelpBox(error, MessageType.Warning);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        for (int i = 0; i < Titles.Length; i++)
        {
            if (i == 0 || i == 5 || i == 10)
                EditorGUILayout.LabelField(i == 0 ? "기본 화면" : i == 5 ? "생산 시설" : "HUD · 효과",
                    EditorStyles.boldLabel);
            if (GUILayout.Button((selected == i ? "▶  " : "") + Titles[i], GUILayout.Height(25)))
                ShowPage((Page)i);
        }
        EditorGUILayout.HelpBox("화면을 바꾸면 임시 아이템이 초기화돼. 연구 완료와 건설 배치는 잠겨 있어. 시설은 전력망에 연결되지 않아.", MessageType.None);
        EditorGUILayout.EndScrollView();
    }

    private void ResetPreview()
    {
        selected = -1;
        error = null;
        visible = null;
        var stop = close;
        close = null;
        try { stop?.Invoke(); }
        finally
        {
            if (border && border.CurrentMode == previewMode) border.SetMode(oldMode);
            if (arrow) arrow.Dispose();
            if (extra) { extra.SetActive(false); Object.Destroy(extra); }
            if (sandbox) Object.Destroy(sandbox);
            border = null;
            arrow = null;
            extra = null;
            sandbox = null;
            Repaint();
        }
    }

    private static T SceneUI<T>() where T : Component
    {
        var ui = Object.FindFirstObjectByType<T>();
        if (!ui) throw new InvalidOperationException(typeof(T).Name + "을 찾지 못했어. UndergroundScene을 확인해 줘.");
        return ui;
    }

    private static T Catalog<T>() where T : ScriptableObject
    {
        var data = Resources.Load<T>("MOTE/" + typeof(T).Name);
        if (!data) throw new InvalidOperationException(typeof(T).Name + " 데이터가 없어.");
        return data;
    }

    private void Watch<T>(T ui, Func<bool> open, Action stop) where T : Component
    {
        visible = () => ui && open();
        close = () => { if (ui && (open() || GameUIState.IsOwnedBy(ui))) stop(); };
    }

    private void ShowPage(Page page)
    {
        ResetPreview();
        try
        {
            if (GameUIState.IsModalOpen || SceneUI<InventoryUI>().IsOpen)
                throw new InvalidOperationException("게임에서 직접 연 창을 먼저 닫아 줘.");
            var placer = Object.FindFirstObjectByType<BuildingPlacer>();
            var wiring = Object.FindFirstObjectByType<PowerConnectionController>();
            if ((placer && placer.BlocksPlayerInteraction) || (wiring && wiring.IsConnectionMode))
                throw new InvalidOperationException("건축·해체·전력 연결 모드를 먼저 종료해 줘.");

            // Stay inactive from creation to disposal: no Start, logistics, physics or power registration.
            sandbox = new GameObject("MOTE UI Preview • Data");
            sandbox.SetActive(false);
            sandbox.hideFlags = HideFlags.DontSave;
            selected = (int)page;
            var player = sandbox.AddComponent<PlayerInventory>();
            var items = Catalog<ItemCatalog>().Items.Where(x => x != null).ToArray();
            if (items.Length == 0) throw new InvalidOperationException("아이템 카탈로그가 비어 있어.");
            if (samples)
                foreach (var item in items)
                    player.SeedPreview(item, Mathf.Min(32, Mathf.Max(1, item.maxStack)));

            OpenPage(page, player, items);
            if (visible != null && !visible()) throw new InvalidOperationException("창이 열리지 않았어. Console을 확인해 줘.");
            Canvas.ForceUpdateCanvases();
        }
        catch (Exception ex)
        {
            ResetPreview();
            error = ex.Message;
            if (!(ex is InvalidOperationException)) Debug.LogException(ex);
        }
    }

    private void OpenPage(Page page, PlayerInventory player, ItemData[] items)
    {
        switch (page)
        {
            case Page.Inventory:
            {
                var ui = SceneUI<InventoryUI>();
                Watch(ui, () => ui.IsOpen, ui.Close);
                ui.OpenPreview(player);
                break;
            }
            case Page.Chest:
            {
                var ui = SceneUI<ChestUIController>();
                var chest = sandbox.AddComponent<BuildingInventory>();
                chest.GetItemCount(items[0]); // Initialize slots even in the empty preview.
                if (samples)
                    foreach (var item in items.Take(4)) chest.AddItem(item, 5);
                Watch(ui, () => ui.IsOpen, ui.Close);
                ui.Open(chest, player);
                break;
            }
            case Page.Workbench:
            {
                var ui = SceneUI<WorkbenchUIController>();
                Watch(ui, () => ui.IsOpen, ui.Close);
                ui.Open(Catalog<RecipeCatalog>().Recipes, player);
                break;
            }
            case Page.Research:
            {
                var ui = SceneUI<ResearchUIController>();
                var station = sandbox.AddComponent<ResearchStation>();
                station.ConfigurePreview(Catalog<ResearchCatalog>());
                Watch(ui, () => ui.IsOpen, ui.Close);
                ui.Open(station, player);
                break;
            }
            case Page.Building:
            {
                var ui = SceneUI<BuildingMenuUI>();
                Watch(ui, () => ui.IsOpen, ui.Close);
                ui.OpenPreview();
                break;
            }
            case Page.Miner:
            case Page.TempMiner:
            case Page.Constructor:
            case Page.Smelter:
            case Page.BiomassBurner:
                OpenMachine(page, player, items);
                break;
            default:
                ShowHud(page, items);
                break;
        }
    }

    private void OpenMachine(Page page, PlayerInventory player, ItemData[] items)
    {
        string path = $"Assets/Prefabs/Buildings/{page}.prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (!prefab) throw new InvalidOperationException(path + " 프리팹을 찾지 못했어.");
        var machine = Object.Instantiate(prefab, sandbox.transform, false);
        machine.name = Titles[(int)page];
        var ore = items.FirstOrDefault(x => x.ItemId == "iron_ore") ?? items[0];
        foreach (var storage in machine.GetComponentsInChildren<BuildingInventory>(true))
            storage.GetItemCount(ore);

        if (page == Page.BiomassBurner)
        {
            var burner = machine.GetComponentInChildren<BiomassBurner>(true);
            if (samples && burner && burner.FuelInventory)
            {
                var fuel = items.FirstOrDefault(burner.IsFuel);
                if (fuel) burner.FuelInventory.AddItem(fuel, 8);
            }
            var generator = SceneUI<GeneratorUIController>();
            Watch(generator, () => generator.IsOpen, generator.Close);
            generator.Open(machine, player);
            return;
        }

        if (machine.TryGetComponent(out MinerBuilding miner)) miner.SetProducedItem(ore);
        var ui = SceneUI<ProductionMachineUIController>();
        Watch(ui, () => ui.IsOpen, ui.Close);
        ui.Open(machine, player);
    }

    private T DuplicateHud<T>() where T : Component
    {
        var original = SceneUI<T>();
        var copy = Object.Instantiate(original, original.transform.parent, false);
        extra = copy.gameObject;
        extra.name = "MOTE Preview • " + typeof(T).Name;
        extra.SetActive(true);
        return copy;
    }

    private void ShowHud(Page page, ItemData[] items)
    {
        if (page == Page.Mining)
        {
            var original = SceneUI<KeyGuideUI>().transform.parent.Find("AutoMiningIndicator");
            if (!original) throw new InvalidOperationException("자동 채굴 표시를 찾지 못했어.");
            extra = Object.Instantiate(original.gameObject, original.parent, false);
            extra.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, -110);
            extra.SetActive(true);
            return;
        }
        if (page == Page.Pickup)
        {
            SceneUI<FloatingItemIconSpawner>().Spawn(items[0]);
            return;
        }
        if (page == Page.Prompt || page == Page.HubArrow)
        {
            var camera = Camera.main;
            if (!camera) throw new InvalidOperationException("Main Camera를 찾지 못했어.");
            if (page == Page.Prompt)
                DuplicateHud<InteractionPromptUI>().Show(
                    camera.ViewportToWorldPoint(new Vector3(.5f, .6f, 10)), "[E] 작업대");
            else
            {
                arrow = HubEdgeArrow.Create();
                var target = camera.ViewportToWorldPoint(new Vector3(2, 1.25f, 10));
                arrow.Track(camera, new Bounds(target, Vector3.one));
            }
            return;
        }

        border = SceneUI<ModeBorderUI>();
        oldMode = border.CurrentMode;
        previewMode = page switch
        {
            Page.BuildCost => ModeBorderUI.Mode.Build,
            Page.Refund => ModeBorderUI.Mode.Dismantle,
            Page.Power => ModeBorderUI.Mode.Power,
            _ => ModeBorderUI.Mode.None
        };
        border.SetMode(previewMode);
        SceneUI<KeyGuideUI>().Refresh(true);
        if (page != Page.BuildCost && page != Page.Refund) return;
        var building = Catalog<BuildingCatalog>().Buildings.FirstOrDefault(
            x => x && x.Costs != null && x.Costs.Count > 0);
        if (!building) throw new InvalidOperationException("비용이 지정된 건물이 없어.");
        var cost = DuplicateHud<BuildingCostUI>();
        if (page == Page.BuildCost) cost.ShowBuildCost(building);
        else cost.ShowDismantleRefund(building.Costs);
    }
}
