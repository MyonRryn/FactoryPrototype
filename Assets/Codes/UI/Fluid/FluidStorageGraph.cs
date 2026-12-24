using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasRenderer))]
public sealed class FluidStorageGraph : MaskableGraphic
{
    private IReadOnlyList<float> samples;
    private float capacity = 1f;

    public void SetData(IReadOnlyList<float> values, float maximum)
    {
        samples = values;
        capacity = Mathf.Max(1f, maximum);
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect r = GetPixelAdjustedRect();
        if (r.width <= 0f || r.height <= 0f) return;
        Color grid = new Color32(118, 127, 140, 105);
        for (int i = 0; i <= 6; i++)
        {
            float x = Mathf.Lerp(r.xMin, r.xMax, i / 6f);
            Line(mesh, new Vector2(x, r.yMin), new Vector2(x, r.yMax), 1f, grid);
        }
        for (int i = 0; i <= 2; i++)
        {
            float y = Mathf.Lerp(r.yMin, r.yMax, i / 2f);
            Line(mesh, new Vector2(r.xMin, y), new Vector2(r.xMax, y), 1f, grid);
        }
        if (samples == null || samples.Count == 0) return;
        int first = Mathf.Max(0, samples.Count - 61);
        Vector2 Point(int i)
        {
            // Keep the time axis fixed at 60 seconds and leave unknown history blank.
            float age = samples.Count - 1 - i;
            return new Vector2(r.xMax - r.width * age / 60f,
                Mathf.Lerp(r.yMin, r.yMax, Mathf.Clamp01(samples[i] / capacity)));
        }
        for (int i = first + 1; i < samples.Count; i++)
        {
            Vector2 a = Point(i - 1), b = Point(i);
            Color fill = color;
            fill.a *= 0.18f;
            Quad(mesh, new Vector2(a.x, r.yMin), a, b, new Vector2(b.x, r.yMin), fill);
            Line(mesh, a, b, 2.5f, color);
        }
        Vector2 last = Point(samples.Count - 1);
        Quad(mesh, last + new Vector2(-2, -2), last + new Vector2(-2, 2),
            last + new Vector2(2, 2), last + new Vector2(2, -2), color);
    }

    private static void Line(VertexHelper mesh, Vector2 a, Vector2 b, float width, Color tint)
    {
        Vector2 d = b - a;
        if (d.sqrMagnitude < 0.00001f) return;
        Vector2 n = new Vector2(-d.y, d.x).normalized * (width * 0.5f);
        Quad(mesh, a - n, a + n, b + n, b - n, tint);
    }

    private static void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color tint)
    {
        int i = mesh.currentVertCount;
        mesh.AddVert(a, tint, Vector2.zero);
        mesh.AddVert(b, tint, Vector2.zero);
        mesh.AddVert(c, tint, Vector2.zero);
        mesh.AddVert(d, tint, Vector2.zero);
        mesh.AddTriangle(i, i + 1, i + 2);
        mesh.AddTriangle(i, i + 2, i + 3);
    }
}
