using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class MoteSurface : MaskableGraphic
{
    public enum Kind { Window, Header, Panel, Slot, Button, Primary, Row, Divider, ScrollTrack, ScrollThumb, Tooltip }
    [SerializeField] private Kind kind;
    [SerializeField] private bool selected;
    private bool hot, down, disabled;

    public Kind Style
    {
        get => kind;
        set { kind = value; SetVerticesDirty(); }
    }

    public void SetSelected(bool value)
    {
        selected = value;
        SetVerticesDirty();
    }

    public void SetInteraction(bool highlight, bool pressed, bool inactive)
    {
        hot = highlight;
        down = pressed;
        disabled = inactive;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        var t = MoteTheme.Shared;
        Rect r = GetPixelAdjustedRect();
        if (!t || r.width <= 0 || r.height <= 0) return;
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
