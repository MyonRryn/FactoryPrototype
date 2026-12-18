using System.Linq;
using UnityEditor;
using UnityEngine;

public class MoteBuildingPlacementWindow : EditorWindow
{
    private Vector2 scroll;
    private string status;

    [MenuItem("MOTE/관리자/건물 설치 모드")]
    public static void ShowWindow()
    {
        var window = GetWindow<MoteBuildingPlacementWindow>("MOTE 건물 설치");
        window.minSize = new Vector2(280, 300);
        window.Show();
    }

    private void OnEnable() => EditorApplication.playModeStateChanged += OnPlayModeChanged;
    private void OnDisable() => EditorApplication.playModeStateChanged -= OnPlayModeChanged;
    private void OnPlayModeChanged(PlayModeStateChange change)
    {
        status = null;
        Repaint();
    }

    private void OnGUI()
    {
        if (!Application.isPlaying)
        {
            EditorGUILayout.HelpBox("Play 모드에서 건물 설치 모드를 선택할 수 있어.", MessageType.Info);
            return;
        }

        var placer = Object.FindFirstObjectByType<BuildingPlacer>();
        if (placer == null)
        {
            EditorGUILayout.HelpBox("현재 씬에 BuildingPlacer가 없어.", MessageType.Warning);
            return;
        }

        EditorGUILayout.HelpBox("연구 및 재료 비용 무시 · 설치 위치 제한 유지 · 무료 건물 해체 시 재료 반환 없음", MessageType.Info);
        if (!string.IsNullOrEmpty(status))
            EditorGUILayout.HelpBox(status, MessageType.None);

        scroll = EditorGUILayout.BeginScrollView(scroll);
        foreach (var group in placer.AvailableBuildings.Where(b => b != null)
                     .OrderBy(b => b.CategoryOrder).ThenBy(b => b.DisplayOrder)
                     .GroupBy(b => b.Category))
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(group.Key, EditorStyles.boldLabel);
            foreach (var building in group)
            {
                if (building.BuildingId == "power_line") continue;
                using (new EditorGUI.DisabledScope(building.Prefab == null))
                {
                    string label = building.DisplayName;
                    if (building.Prefab == null) label += " (프리팹 없음)";
                    if (GUILayout.Button(label, GUILayout.Height(26)))
                        EnterMode(placer, building);
                }
            }
        }
        EditorGUILayout.EndScrollView();
    }

    private void EnterMode(BuildingPlacer placer, BuildingData building)
    {
        MoteUIPreviewWindow.CloseAllPreviews();
        var menu = Object.FindFirstObjectByType<BuildingMenuUI>();
        if (menu != null && menu.IsOpen) menu.Close();

        var inventory = Object.FindFirstObjectByType<InventoryUI>();
        if (GameUIState.IsModalOpen || (inventory != null && inventory.IsOpen))
        {
            status = "게임에서 열린 UI를 먼저 닫아줘.";
            return;
        }

        status = placer.StartDeveloperBuildMode(building)
            ? building.DisplayName + " 설치 모드 · Game 뷰에서 설치해."
            : "설치 모드에 진입하지 못했어. Console을 확인해.";
    }
}
