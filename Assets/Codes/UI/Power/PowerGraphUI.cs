using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// 하나의 PowerNetwork에서 발전/소비 값을 일정 간격으로 샘플링하고
/// PowerGraphGraphic에 전달해.
/// </summary>
public class PowerGraphUI : MonoBehaviour
{
    [Header("Graph")]
    [SerializeField]
    private PowerGraphGraphic graphGraphic;

    [SerializeField, Min(0.05f)]
    private float sampleInterval = 0.25f;

    [SerializeField, Min(2)]
    private int maxSamples = 80;

    [SerializeField, Range(1f, 1.5f)]
    private float verticalHeadroom = 1.1f;

    [Header("Legend")]
    [SerializeField] private TMP_Text maxGenerationText;
    [SerializeField] private TMP_Text currentGenerationText;
    [SerializeField] private TMP_Text maxConsumptionText;
    [SerializeField] private TMP_Text currentConsumptionText;

    [Header("Series Colors")]
    [SerializeField]
    private Color maxGenerationColor =
        new Color(0.55f, 0.55f, 0.55f, 1f);

    [SerializeField]
    private Color currentGenerationColor =
        new Color(1f, 0.55f, 0.15f, 1f);

    [SerializeField]
    private Color maxConsumptionColor =
        new Color(0.08f, 0.08f, 0.08f, 1f);

    [SerializeField]
    private Color currentConsumptionColor =
        new Color(0.35f, 0.75f, 1f, 1f);

    private readonly List<float>
        maxGenerationHistory =
            new List<float>();

    private readonly List<float>
        currentGenerationHistory =
            new List<float>();

    private readonly List<float>
        maxConsumptionHistory =
            new List<float>();

    private readonly List<float>
        currentConsumptionHistory =
            new List<float>();

    private PowerNode targetNode;
    private float sampleTimer;


    private void Awake()
    {
        ResolveReferences();
        ApplyColors();
        ClearGraph();
    }


    private void Update()
    {
        if (targetNode == null)
        {
            return;
        }

        sampleTimer -= Time.unscaledDeltaTime;

        if (sampleTimer > 0f)
        {
            return;
        }

        sampleTimer =
            Mathf.Max(
                0.05f,
                sampleInterval
            );

        SampleNetwork();
    }


    public void Bind(
        PowerNode powerNode)
    {
        targetNode = powerNode;

        ClearHistories();

        sampleTimer = 0f;

        ResolveReferences();
        ApplyColors();

        SampleNetwork();
    }


    public void Unbind()
    {
        targetNode = null;
        sampleTimer = 0f;

        ClearGraph();
    }


    private void SampleNetwork()
    {
        PowerNetwork network =
            targetNode != null
                ? targetNode.Network
                : null;

        float maxGeneration =
            network != null
                ? network.MaxGeneration
                : 0f;

        float currentGeneration =
            network != null
                ? network.CurrentGeneration
                : 0f;

        float maxConsumption =
            network != null
                ? network.MaxConsumption
                : 0f;

        float currentConsumption =
            network != null
                ? network.CurrentConsumption
                : 0f;

        AddSample(
            maxGenerationHistory,
            maxGeneration
        );

        AddSample(
            currentGenerationHistory,
            currentGeneration
        );

        AddSample(
            maxConsumptionHistory,
            maxConsumption
        );

        AddSample(
            currentConsumptionHistory,
            currentConsumption
        );

        RefreshLegend(
            maxGeneration,
            currentGeneration,
            maxConsumption,
            currentConsumption
        );

        RefreshGraph();
    }


    private void AddSample(
        List<float> history,
        float value)
    {
        history.Add(
            Mathf.Max(0f, value)
        );

        int limit =
            Mathf.Max(2, maxSamples);

        while (history.Count > limit)
        {
            history.RemoveAt(0);
        }
    }


    private void RefreshGraph()
    {
        if (graphGraphic == null)
        {
            return;
        }

        float peak = 1f;

        peak = Mathf.Max(
            peak,
            GetPeak(maxGenerationHistory)
        );

        peak = Mathf.Max(
            peak,
            GetPeak(currentGenerationHistory)
        );

        peak = Mathf.Max(
            peak,
            GetPeak(maxConsumptionHistory)
        );

        peak = Mathf.Max(
            peak,
            GetPeak(currentConsumptionHistory)
        );

        peak *=
            Mathf.Max(
                1f,
                verticalHeadroom
            );

        graphGraphic.SetData(
            maxGenerationHistory,
            currentGenerationHistory,
            maxConsumptionHistory,
            currentConsumptionHistory,
            peak
        );
    }


    private float GetPeak(
        List<float> values)
    {
        float peak = 0f;

        for (int i = 0;
             i < values.Count;
             i++)
        {
            peak =
                Mathf.Max(
                    peak,
                    values[i]
                );
        }

        return peak;
    }


    private void RefreshLegend(
        float maxGeneration,
        float currentGeneration,
        float maxConsumption,
        float currentConsumption)
    {
        if (maxGenerationText != null)
        {
            maxGenerationText.text =
                $"최대 발전 {maxGeneration:0.#} MW";
        }

        if (currentGenerationText != null)
        {
            currentGenerationText.text =
                $"현재 발전 {currentGeneration:0.#} MW";
        }

        if (maxConsumptionText != null)
        {
            maxConsumptionText.text =
                $"최대 소비 {maxConsumption:0.#} MW";
        }

        if (currentConsumptionText != null)
        {
            currentConsumptionText.text =
                $"현재 소비 {currentConsumption:0.#} MW";
        }
    }


    private void ApplyColors()
    {
        if (graphGraphic != null)
        {
            graphGraphic.SetSeriesColors(
                maxGenerationColor,
                currentGenerationColor,
                maxConsumptionColor,
                currentConsumptionColor
            );
        }

        if (maxGenerationText != null)
        {
            maxGenerationText.color =
                maxGenerationColor;
        }

        if (currentGenerationText != null)
        {
            currentGenerationText.color =
                currentGenerationColor;
        }

        if (maxConsumptionText != null)
        {
            maxConsumptionText.color =
                maxConsumptionColor;
        }

        if (currentConsumptionText != null)
        {
            currentConsumptionText.color =
                currentConsumptionColor;
        }
    }


    private void ClearHistories()
    {
        maxGenerationHistory.Clear();
        currentGenerationHistory.Clear();
        maxConsumptionHistory.Clear();
        currentConsumptionHistory.Clear();
    }


    private void ClearGraph()
    {
        ClearHistories();

        RefreshLegend(
            0f,
            0f,
            0f,
            0f
        );

        if (graphGraphic != null)
        {
            graphGraphic.SetData(
                maxGenerationHistory,
                currentGenerationHistory,
                maxConsumptionHistory,
                currentConsumptionHistory,
                1f
            );
        }
    }


    private void ResolveReferences()
    {
        if (graphGraphic == null)
        {
            graphGraphic =
                GetComponentInChildren<
                    PowerGraphGraphic
                >(true);
        }
    }


#if UNITY_EDITOR
    private void OnValidate()
    {
        sampleInterval =
            Mathf.Max(
                0.05f,
                sampleInterval
            );

        maxSamples =
            Mathf.Max(
                2,
                maxSamples
            );

        verticalHeadroom =
            Mathf.Clamp(
                verticalHeadroom,
                1f,
                1.5f
            );

        ResolveReferences();
        ApplyColors();
    }
#endif
}
