using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Sprites;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class MoteSurface : MaskableGraphic
{
    public enum Kind { Window, Header, Panel, Slot, Button, Primary, Row, Divider, ScrollTrack, ScrollThumb, Tooltip }
    [SerializeField] private Kind kind;
    [SerializeField] private bool selected;
    private bool hot, down, disabled;
    private bool slotPointer, dropTarget;

    public Kind Style
    {
        get => kind;
        set { kind = value; SetAllDirty(); }
    }

    public void SetSelected(bool value)
    {
        selected = value;
        SetAllDirty();
    }

    public void SetInteraction(bool highlight, bool pressed, bool inactive)
    {
        hot = highlight;
        down = pressed;
        disabled = inactive;
        SetAllDirty();
    }

    public void SetSlotPointer(bool value)
    {
        if (slotPointer == value) return;
        slotPointer = value;
        SetAllDirty();
    }

    public void SetDropTarget(bool value)
    {
        if (dropTarget == value) return;
        dropTarget = value;
        SetAllDirty();
    }

    private Sprite ActiveSprite
    {
        get
        {
            var t = MoteTheme.Shared;
            if (!t) return null;
            if (kind == Kind.Window) return t.windowSprite;
            if (kind == Kind.Panel) return t.panelSprite;
            if (kind != Kind.Slot) return null;
            if (disabled && t.disabledSlotSprite) return t.disabledSlotSprite;
            if ((selected || dropTarget || down) && t.selectedSlotSprite) return t.selectedSlotSprite;
            if ((hot || slotPointer) && t.hoveredSlotSprite) return t.hoveredSlotSprite;
            return t.slotSprite;
        }
    }

    public override Texture mainTexture
    {
        get
        {
            var sprite = ActiveSprite;
            return sprite ? sprite.texture : base.mainTexture;
        }
    }

    // Keep border and screw pixels fixed while stretching only the center and edge strips.
    private void DrawSprite(VertexHelper mesh, Sprite sprite, Rect rect, float pixelSize)
    {
        Vector4 border = sprite.border;
        Vector4 outer = DataUtility.GetOuterUV(sprite);
        Vector4 inner = DataUtility.GetInnerUV(sprite);
        if (canvas && canvas.scaleFactor > 0f)
            pixelSize = Mathf.Max(1f, Mathf.Round(pixelSize * canvas.scaleFactor)) / canvas.scaleFactor;
        float sx = Mathf.Min(pixelSize, rect.width / Mathf.Max(1f, border.x + border.z));
        float sy = Mathf.Min(pixelSize, rect.height / Mathf.Max(1f, border.y + border.w));
        float[] x = { rect.xMin, rect.xMin + border.x * sx, rect.xMax - border.z * sx, rect.xMax };
        float[] y = { rect.yMin, rect.yMin + border.y * sy, rect.yMax - border.w * sy, rect.yMax };
        float[] u = { outer.x, inner.x, inner.z, outer.z };
        float[] v = { outer.y, inner.y, inner.w, outer.w };
        Color32 tint = color;
        for (int row = 0; row < 3; row++)
        for (int col = 0; col < 3; col++)
        {
            if (x[col+1] <= x[col] || y[row+1] <= y[row]) continue;
            int i = mesh.currentVertCount;
            mesh.AddVert(new Vector3(x[col], y[row]), tint, new Vector2(u[col], v[row]));
            mesh.AddVert(new Vector3(x[col], y[row+1]), tint, new Vector2(u[col], v[row+1]));
            mesh.AddVert(new Vector3(x[col+1], y[row+1]), tint, new Vector2(u[col+1], v[row+1]));
            mesh.AddVert(new Vector3(x[col+1], y[row]), tint, new Vector2(u[col+1], v[row]));
            mesh.AddTriangle(i, i+1, i+2);
            mesh.AddTriangle(i, i+2, i+3);
        }
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var t = MoteTheme.Shared;
        Rect r = GetPixelAdjustedRect();
        if (!t || r.width <= 0 || r.height <= 0) return;
        var sprite = ActiveSprite;
        if (sprite)
        {
            DrawSprite(mesh, sprite, r, t.spritePixelSize);
            return;
        }
        float x = r.x, y = r.y, w = r.width, h = r.height;
        float s = Mathf.Min(t.stroke, Mathf.Min(w,h) / 2);
        // Snap the moving tooltip's inset to whole display pixels at every canvas scale.
        if (kind == Kind.Tooltip && canvas && canvas.scaleFactor > 0)
        {
            float scale = canvas.scaleFactor;
            s = Mathf.Min(Mathf.Max(1f, Mathf.Round(t.stroke * scale)) / scale, Mathf.Min(w,h) / 2);
        }
        void Quad(float left, float bottom, float width, float height, Color fill, float skew = 0)
        {
            if (width <= 0 || height <= 0) return;
            Color32 tint = fill * color;
            int i = mesh.currentVertCount;
            mesh.AddVert(new Vector3(left, bottom), tint, Vector2.zero);
            mesh.AddVert(new Vector3(left + skew, bottom + height), tint, Vector2.zero);
            mesh.AddVert(new Vector3(left + width + skew, bottom + height), tint, Vector2.zero);
            mesh.AddVert(new Vector3(left + width, bottom), tint, Vector2.zero);
            mesh.AddTriangle(i, i+1, i+2);
            mesh.AddTriangle(i, i+2, i+3);
        }

        // Draw inside the full hit rectangle so a narrow rail stays easy to grab.
        if (kind == Kind.ScrollTrack || kind == Kind.ScrollThumb)
        {
            float rail = Mathf.Min(w, kind == Kind.ScrollTrack ? 6f : 14f);
            float mid = x + w * 0.5f;
            if (kind == Kind.ScrollTrack)
                Quad(mid - rail / 2, y, rail, h, t.shadow);
            else
            {
                // The Scrollbar ColorBlock tints the handle for hover and drag.
                Quad(mid - rail / 2, y, rail, h, Color.white);
                if (h >= 28)
                    for (int line = -1; line <= 1; line++)
                        Quad(mid - rail / 4, y + h / 2 + line * 5 - 1, rail / 2, 2, t.shadow);
            }
            return;
        }
        if (kind == Kind.Divider) { Quad(x,y,w,h,t.border); return; }
        if (kind == Kind.Header)
        {
            Quad(x,y,w,h,t.background);
            Quad(x,y,w,s,t.border);
            float unit = Mathf.Min(h / 8, w / 14);
            for (int i = 0; i < 3; i++)
                Quad(x + (2 + i*2)*unit, y + h/2 - unit*1.5f, unit, unit*3, t.accent, unit*2);
            return;
        }

        Color fill = kind switch
        {
            Kind.Primary => t.accent,
            Kind.Slot or Kind.Row => t.slot,
            Kind.Panel or Kind.Button => t.panel,
            _ => t.background
        };
        Color edge = kind == Kind.Tooltip ? Color.white :
            kind == Kind.Window ? t.muted : t.border;
        if (selected)
        {
            edge = t.accent;
            fill = Color.Lerp(fill, t.accent, 0.18f);
        }
        if (hot) { edge = t.accent; fill = Color.Lerp(fill, t.ink, 0.1f); }
        if (down) fill = Color.Lerp(fill, t.shadow, 0.26f);
        if (disabled)
        {
            fill = kind == Kind.Primary ? t.muted : t.background;
            edge = t.panel;
        }
        Quad(x,y,w,h,edge);
        Quad(x+s,y+s,w-2*s,h-2*s,fill);
        if (kind == Kind.Slot || down)
            Quad(x+s,y+h-2*s,w-2*s,s,t.shadow);
        if (selected && !disabled) Quad(x,y,Mathf.Min(w,t.marker),h,t.accent);
        if (kind == Kind.Window && Mathf.Min(w,h) >= 16*s)
        {
            for (int i = 0; i < 4; i++)
            {
                float bx = (i & 1) == 0 ? x+2*s : x+w-5*s;
                float by = i < 2 ? y+2*s : y+h-5*s;
                Quad(bx,by,3*s,3*s,t.shadow);
                Quad(bx+s,by+s,s,s,t.muted);
            }
        }
    }
}
