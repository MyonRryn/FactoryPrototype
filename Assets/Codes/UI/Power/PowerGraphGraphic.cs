using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// PowerGraphUI가 전달한 4개 시계열을
/// UI Mesh로 직접 그리는 그래프야.
/// 별도 LineRenderer나 그래프 플러그인이 필요 없어.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class PowerGraphGraphic : MaskableGraphic
{
    [SerializeField, Min(1f)]
    private float lineWidth = 2f;

    private IReadOnlyList<float> maxGenerationValues;
    private IReadOnlyList<float> currentGenerationValues;
    private IReadOnlyList<float> maxConsumptionValues;
    private IReadOnlyList<float> currentConsumptionValues;

    private float graphMaxValue = 1f;

    private Color maxGenerationColor = Color.gray;
    private Color currentGenerationColor =
        new Color(1f, 0.55f, 0.15f, 1f);
    private Color maxConsumptionColor = Color.black;
    private Color currentConsumptionColor =
        new Color(0.35f, 0.75f, 1f, 1f);


    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false;
    }


    public void SetSeriesColors(
        Color maxGeneration,
        Color currentGeneration,
        Color maxConsumption,
        Color currentConsumption)
    {
        maxGenerationColor = maxGeneration;
        currentGenerationColor = currentGeneration;
        maxConsumptionColor = maxConsumption;
        currentConsumptionColor = currentConsumption;

        SetVerticesDirty();
    }


    public void SetData(
        IReadOnlyList<float> maxGeneration,
        IReadOnlyList<float> currentGeneration,
        IReadOnlyList<float> maxConsumption,
        IReadOnlyList<float> currentConsumption,
        float maxValue)
    {
        maxGenerationValues = maxGeneration;
        currentGenerationValues = currentGeneration;
        maxConsumptionValues = maxConsumption;
        currentConsumptionValues = currentConsumption;

        graphMaxValue =
            Mathf.Max(1f, maxValue);

        SetVerticesDirty();
    }


    protected override void OnPopulateMesh(
        VertexHelper vh)
    {
        vh.Clear();

        Rect plot = rectTransform.rect;
        var grid = new Color32(80, 88, 100, 115);
        for (int i = 0; i <= 8; i++)
        {
            float x = Mathf.Lerp(plot.xMin, plot.xMax, i / 8f);
            AddLineQuad(vh, new Vector2(x, plot.yMin), new Vector2(x, plot.yMax), grid);
        }
        for (int i = 0; i <= 4; i++)
        {
            float y = Mathf.Lerp(plot.yMin, plot.yMax, i / 4f);
            AddLineQuad(vh, new Vector2(plot.xMin, y), new Vector2(plot.xMax, y), grid);
        }

        DrawSeries(
            vh,
            maxGenerationValues,
            maxGenerationColor
        );

        DrawSeries(
            vh,
            currentGenerationValues,
            currentGenerationColor
        );

        DrawSeries(
            vh,
            maxConsumptionValues,
            maxConsumptionColor
        );

        DrawSeries(
            vh,
            currentConsumptionValues,
            currentConsumptionColor
        );
    }


    private void DrawSeries(
        VertexHelper vh,
        IReadOnlyList<float> values,
        Color lineColor)
    {
        if (values == null ||
            values.Count < 2)
        {
            return;
        }

        Rect rect =
            rectTransform.rect;

        float width =
            Mathf.Max(1f, rect.width);

        float height =
            Mathf.Max(1f, rect.height);

        int pointCount =
            values.Count;

        for (int i = 0;
             i < pointCount - 1;
             i++)
        {
            float t0 =
                (float)i /
                (pointCount - 1);

            float t1 =
                (float)(i + 1) /
                (pointCount - 1);

            float y0 =
                Mathf.Clamp01(
                    values[i] /
                    graphMaxValue
                );

            float y1 =
                Mathf.Clamp01(
                    values[i + 1] /
                    graphMaxValue
                );

            Vector2 a =
                new Vector2(
                    rect.xMin + width * t0,
                    rect.yMin + height * y0
                );

            Vector2 b =
                new Vector2(
                    rect.xMin + width * t1,
                    rect.yMin + height * y1
                );

            AddLineQuad(
                vh,
                a,
                b,
                lineColor
            );
        }
    }


    private void AddLineQuad(
        VertexHelper vh,
        Vector2 a,
        Vector2 b,
        Color lineColor)
    {
        Vector2 direction =
            b - a;

        if (direction.sqrMagnitude <
            0.000001f)
        {
            return;
        }

        Vector2 normal =
            new Vector2(
                -direction.y,
                direction.x
            ).normalized *
            (lineWidth * 0.5f);

        int startIndex =
            vh.currentVertCount;

        UIVertex vertex =
            UIVertex.simpleVert;

        vertex.color =
            lineColor;

        vertex.position =
            a - normal;
        vh.AddVert(vertex);

        vertex.position =
            a + normal;
        vh.AddVert(vertex);

        vertex.position =
            b + normal;
        vh.AddVert(vertex);

        vertex.position =
            b - normal;
        vh.AddVert(vertex);

        vh.AddTriangle(
            startIndex + 0,
            startIndex + 1,
            startIndex + 2
        );

        vh.AddTriangle(
            startIndex + 0,
            startIndex + 2,
            startIndex + 3
        );
    }
}
