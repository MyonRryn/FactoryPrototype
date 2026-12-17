using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class ItemOverlay : MonoBehaviour
{
    private static ItemOverlay current;
    private static int closed = -1;
    private static MoteTheme Theme => MoteTheme.Shared;
    private RectTransform tip, root;
    private TMP_Text hint;
    private GameObject modal;
    private Behaviour owner, hovered;
    private ItemData shown;
    private string lastPage;
    private bool dragging, waitShift;
    private RectTransform ghost;
    private Image ghostIcon;
    private TMP_Text ghostCount, ghostFallback;
    private InventorySlotData dragStack;
    private ItemData dragItem;
    private float until;
    private Action keys;

    public static bool Blocking => (current && current.modal) || closed == Time.frameCount;

    private static ItemOverlay Get()
    {
        if (current) return current;
        var go = new GameObject("Item Overlay", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 31000;
        canvas.pixelPerfect = true;
        var scale = go.GetComponent<CanvasScaler>();
        scale.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scale.referenceResolution = new Vector2(1920, 1080);
        scale.matchWidthOrHeight = .5f;
        current = go.AddComponent<ItemOverlay>();
        current.root = (RectTransform)go.transform;
        current.tip = Box(current.root, 0, 0, 350, 90, MoteSurface.Kind.Tooltip);
        current.hint = Label(current.tip, 0, 0, 324, 84, 22, Theme.ink);
        current.tip.gameObject.SetActive(false);
        return current;
    }

    private static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
    {
        var r = (RectTransform)new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer)).transform;
        r.SetParent(parent, false);
        r.sizeDelta = new Vector2(w,h);
        r.anchoredPosition = new Vector2(x,y);
        return r;
    }

    private static RectTransform Box(Transform p, float x, float y, float w, float h, MoteSurface.Kind kind)
    {
        var r = Rect(p, kind.ToString(), x,y,w,h);
        var surface = r.gameObject.AddComponent<MoteSurface>();
        surface.Style = kind;
        surface.raycastTarget = false;
        return r;
    }

    private static TMP_Text Label(Transform p, float x, float y, float w, float h, float size, Color color, string value = "")
    {
        var label = Rect(p,"Label",x,y,w,h).gameObject.AddComponent<TextMeshProUGUI>();
        if (Theme.font) label.font = Theme.font;
        label.raycastTarget = false;
        label.alignment = TextAlignmentOptions.Center;
        label.fontSize = size;
        label.color = color;
        label.text = value;
        return label;
    }

    private static void ButtonAt(Transform p, float x, float y, float w, string text, Action click, bool primary = false)
    {
        var r = Box(p,x,y,w,50,primary ? MoteSurface.Kind.Primary : MoteSurface.Kind.Button);
        var surface = r.GetComponent<MoteSurface>();
        surface.raycastTarget = true;
        var button = r.gameObject.AddComponent<MoteButton>();
        button.targetGraphic = surface;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        button.onClick.AddListener(() => click());
        Label(r,0,0,w-4,46,23,primary ? Theme.shadow : Theme.ink,text);
    }

    public static void Hover(Behaviour source, ItemData item, string page)
    {
        var ui = Get();
        if (Blocking || ui.dragging || Time.unscaledTime < ui.until) return;
        if (ui.hovered == source && ui.shown == item && ui.lastPage == page) return;
        ui.hovered = source;
        ui.shown = item;
        ui.lastPage = page;
        ui.hint.text = $"<color=#{ColorUtility.ToHtmlStringRGB(Theme.accent)}>{item.DisplayName}</color>\n{ItemGuide.Brief(item)}"
            + (page == null ? "" : "\n<size=17>" + page + "</size>");
        ui.tip.gameObject.SetActive(true);
    }

    public static void Leave(Behaviour source)
    {
        if (!current || current.hovered != source) return;
        current.hovered = null;
        current.tip.gameObject.SetActive(false);
    }

    public static void Notice(string message)
    {
        var ui = Get();
        ui.hovered = null;
        ui.until = Time.unscaledTime + 1.2f;
        ui.hint.text = message;
        ui.tip.gameObject.SetActive(true);
    }

    private void BuildGhost()
    {
        ghost = Box(root, 0, 0, 76, 76, MoteSurface.Kind.Slot);
        var group = ghost.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        group.alpha = .82f;
        ghostIcon = Rect(ghost, "Icon", 0, 5, 56, 56).gameObject.AddComponent<Image>();
        ghostIcon.preserveAspect = true;
        ghostIcon.raycastTarget = false;
        ghostFallback = Label(ghost, 0, 7, 70, 46, 16, Theme.ink);
        ghostFallback.enableAutoSizing = true;
        ghostFallback.fontSizeMin = 10;
        ghostFallback.fontSizeMax = 16;
        var badge = Box(ghost, 13, -24, 50, 24, MoteSurface.Kind.Panel);
        ghostCount = Label(badge, 0, 0, 48, 23, 19, Theme.ink);
    }

    public static void BeginDrag(InventorySlotData stack, Sprite sprite)
    {
        var ui = Get();
        if (!ui.ghost) ui.BuildGhost();
        ui.hovered = null;
        ui.tip.gameObject.SetActive(false);
        ui.dragStack = stack;
        ui.dragItem = stack.Item;
        ui.ghostIcon.sprite = sprite ? sprite : stack.Item.Icon;
        ui.ghostIcon.enabled = ui.ghostIcon.sprite != null;
        ui.ghostFallback.text = ui.ghostIcon.enabled ? "" : stack.Item.DisplayName;
        ui.dragging = true;
        ui.ghost.gameObject.SetActive(true);
        ui.UpdateGhost();
    }

    private void UpdateGhost()
    {
        if (dragStack.IsEmpty || dragStack.Item != dragItem) { EndDrag(); return; }
        ghostCount.SetText("{0}", dragStack.Amount);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(root, Input.mousePosition, null, out var point);
        var bounds = root.rect;
        ghost.anchoredPosition = new Vector2(
            Mathf.Clamp(point.x + 24, bounds.xMin + 40, bounds.xMax - 40),
            Mathf.Clamp(point.y - 24, bounds.yMin + 40, bounds.yMax - 40));
    }

    public static void EndDrag()
    {
        if (!current) return;
        current.dragging = false;
        current.dragStack = null;
        current.dragItem = null;
        if (current.ghost) current.ghost.gameObject.SetActive(false);
        current.until = 0;
        current.tip.gameObject.SetActive(false);
    }

    private RectTransform Open(Behaviour source, string title)
    {
        owner = source;
        hovered = null;
        until = 0;
        tip.gameObject.SetActive(false);
        var shield = Rect(root,"Backdrop",0,0,0,0);
        shield.anchorMin = Vector2.zero;
        shield.anchorMax = Vector2.one;
        modal = shield.gameObject;
        modal.AddComponent<Image>().color = new Color(0,0,0,.5f);
        var panel = Box(shield,0,0,620,412,MoteSurface.Kind.Window);
        Label(panel,-20,163,480,56,30,Theme.accent,title);
        Box(panel,0,126,588,2,MoteSurface.Kind.Divider);
        ButtonAt(panel,265,164,50,"X",Close);
        return panel;
    }

    private void Close()
    {
        if (!modal) return;
        modal.SetActive(false);
        Destroy(modal);
        modal = null;
        keys = null;
        owner = null;
        closed = Time.frameCount;
        GameUIState.BlockPlayerInteractionForCurrentFrame();
    }

    public static void Guide(Behaviour source, ItemData item)
    {
        var ui = Get();
        if (Blocking || ui.dragging || (ui.waitShift && !Input.GetMouseButtonDown(2))) return;
        ui.waitShift = true;
        var panel = ui.Open(source,"도감   /   " + item.DisplayName);
        var pages = ItemGuide.Pages(item);
        var body = Label(panel,0,12,572,208,25,Theme.ink);
        var count = Label(panel,0,-150,200,52,22,Theme.muted);
        int index = 0;
        void Show(int delta)
        {
            index = (index + delta + pages.Count) % pages.Count;
            body.text = pages[index];
            count.text = $"{index + 1} / {pages.Count}";
        }
        Show(0);
        if (pages.Count > 1)
        {
            ButtonAt(panel,-179,-150,130,"이전",() => Show(-1));
            ButtonAt(panel,179,-150,130,"다음",() => Show(1));
        }
    }

    public static void Split(InventorySlotUI source, InventorySlotData part, Func<int,bool> divide)
    {
        if (Blocking) return;
        var ui = Get();
        int total = part.Amount, amount = total / 2;
        var item = part.Item;
        var panel = ui.Open(source,"분할   /   " + item.DisplayName);
        var value = Label(panel,0,48,230,68,40,Theme.ink);
        var info = Label(panel,0,-48,576,84,22,Theme.muted);
        bool replace = true;
        void Set(int number)
        {
            amount = Mathf.Clamp(number,0,total-1);
            value.text = amount.ToString();
            info.text = $"남는 수량  {total - amount}    /    나눌 수량  {amount}\n숫자 입력 후 Enter로 확인";
        }
        bool Valid() => part.Item == item && part.Amount == total && source && source.isActiveAndEnabled;
        void Confirm()
        {
            if (!Valid()) { ui.Close(); return; }
            if (amount <= 0) return;
            if (divide(amount)) ui.Close();
            else info.text = "빈 슬롯이 필요해";
        }
        Set(amount);
        ButtonAt(panel,-176,48,74,"-",() => Set(Mathf.Max(1,amount-1)));
        ButtonAt(panel,176,48,74,"+",() => Set(amount+1));
        ButtonAt(panel,-121,-150,210,"취소",ui.Close);
        ButtonAt(panel,121,-150,210,"분할",Confirm,true);
        ui.keys = () =>
        {
            if (!Valid()) { ui.Close(); return; }
            foreach (char c in Input.inputString)
            {
                if (c == '\b') Set(amount/10);
                else if (c >= '0' && c <= '9') Set((replace ? 0 : amount)*10 + (c-'0'));
                else continue;
                replace = false;
            }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) Confirm();
        };
    }

    private void LateUpdate()
    {
        if (!Input.GetKey(KeyCode.LeftShift) && !Input.GetKey(KeyCode.RightShift)) waitShift = false;
        if (modal)
        {
            if (!owner || !owner.isActiveAndEnabled || Input.GetKeyDown(KeyCode.Escape)) Close();
            else keys?.Invoke();
            return;
        }
        if (dragging) { UpdateGhost(); return; }
        if (!tip.gameObject.activeSelf) return;
        if (!dragging && !hovered && Time.unscaledTime >= until) { tip.gameObject.SetActive(false); return; }
        RectTransformUtility.ScreenPointToLocalPointInRectangle(root,Input.mousePosition,null,out var pos);
        var bounds = root.rect;
        float x = pos.x + 195 > bounds.xMax - 180 ? pos.x - 195 : pos.x + 195;
        tip.anchoredPosition = new Vector2(Mathf.Clamp(x,bounds.xMin+180,bounds.xMax-180),
            Mathf.Clamp(pos.y-58,bounds.yMin+50,bounds.yMax-50));
    }
}
