using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Kind = MoteSurface.Kind;
using Role = MoteLabel.Role;

[CustomEditor(typeof(MoteSurface)), CanEditMultipleObjects]
public sealed class MoteSurfaceInspector : Editor
{
    public override void OnInspectorGUI() => DrawDefaultInspector();
}

public static class MoteStyleTools
{
    private static GameObject preview;

    [MenuItem("MOTE/UI/Edit Theme")]
    private static void EditTheme()
    {
        Selection.activeObject = MoteTheme.Shared;
        EditorGUIUtility.PingObject(Selection.activeObject);
    }

    private static RectTransform Rect(Transform parent, string name, int x, int y, int w, int h)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.up;
        rect.anchoredPosition = new Vector2(x,-y);
        rect.sizeDelta = new Vector2(w,h);
        return rect;
    }

    private static MoteSurface Part(Transform parent, Kind kind, int x, int y, int w, int h, bool clickable = false)
    {
        var rect = Rect(parent, kind.ToString(), x,y,w,h);
        var surface = rect.gameObject.AddComponent<MoteSurface>();
        surface.Style = kind;
        surface.raycastTarget = clickable;
        if (clickable)
        {
            var button = rect.gameObject.AddComponent<MoteButton>();
            button.targetGraphic = surface;
            button.transition = Selectable.Transition.None;
        }
        return surface;
    }

    private static void Label(Transform parent, string text, Role role, int x, int y, int w, int h)
    {
        var rect = Rect(parent, role.ToString(), x,y,w,h);
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        label.text = text;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        var style = rect.gameObject.AddComponent<MoteLabel>();
        style.role = role;
        style.Apply();
    }

    [MenuItem("MOTE/UI/Add Component Samples")]
    private static void Samples()
    {
        var parent = Selection.activeTransform;
        if (!parent || !parent.GetComponentInParent<Canvas>(true) || EditorUtility.IsPersistent(parent))
        {
            Debug.LogWarning("Hierarchy에서 Canvas 또는 그 아래의 UI를 선택해 줘.");
            return;
        }
        var root = Build(parent, false);
        Undo.RegisterCreatedObjectUndo(root.gameObject, "Add MOTE UI samples");
        Selection.activeGameObject = root.gameObject;
    }

    [MenuItem("MOTE/UI/Toggle Play Preview")]
    private static void Toggle()
    {
        if (!Application.isPlaying)
        {
            Debug.LogWarning("Play 모드에서 미리보기를 열 수 있어.");
            return;
        }
        if (preview) { Object.Destroy(preview); return; }
        preview = new GameObject("MOTE Style Preview", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = preview.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 30000;
        var scaler = preview.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1000, 580);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        Build(preview.transform, true);
    }

    private static RectTransform Build(Transform parent, bool interactive)
    {
        var window = Part(parent, Kind.Window,0,0,800,374);
        window.raycastTarget = true;
        var root = window.rectTransform;
        root.anchorMin = root.anchorMax = root.pivot = Vector2.one * 0.5f;
        root.anchoredPosition = Vector2.zero;
        Part(root,Kind.Header,12,8,776,56);
        Label(root,"작업대",Role.Title,84,8,100,56);
        var close = Part(root,Kind.Button,738,16,40,36,true);
        Label(close.transform,"X",Role.Body,0,0,40,36);
        Part(root,Kind.Panel,22,82,278,268);
        Label(root,"제작 목록",Role.Body,38,92,110,36);
        var rows = new MoteSurface[3];
        string[] titles = { "전선 케이블", "철판", "철봉" };
        for (int i = 0; i < rows.Length; i++)
        {
            var row = Part(root,Kind.Row,38,138+i*66,246,54,true);
            rows[i] = row;
            row.SetSelected(i == 0);
            Label(row.transform,titles[i],Role.Body,0,0,246,54);
            if (interactive) row.GetComponent<MoteButton>().onClick.AddListener(() =>
            {
                foreach (var item in rows) item.SetSelected(item == row);
            });
        }
        Label(root,"인벤토리",Role.Title,320,86,150,44);
        for (int i = 0; i < 6; i++)
            Part(root,Kind.Slot,328+i*76,138,66,66,true);
        Part(root,Kind.Divider,328,224,446,2);
        Label(root,"제작 가능",Role.Success,328,234,208,40);
        Label(root,"재료 부족",Role.Error,566,234,208,40);
        var craft = Part(root,Kind.Primary,328,282,208,52,true);
        Label(craft.transform,"제작 [Space]",Role.Primary,0,0,208,52);
        var locked = Part(root,Kind.Button,566,282,208,52,true);
        locked.GetComponent<MoteButton>().interactable = false;
        Label(locked.transform,"비활성",Role.Hint,0,0,208,52);
        if (interactive) close.GetComponent<MoteButton>().onClick.AddListener(Toggle);
        return root;
    }
}
