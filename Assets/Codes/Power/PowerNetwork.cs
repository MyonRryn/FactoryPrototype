using System.Collections.Generic;
using UnityEngine;

public class PowerNetwork
{
    private static int nextId = 1;

    private readonly HashSet<PowerNode> nodes = new();
    private readonly List<PowerProducer> producers = new();
    private readonly List<PowerConsumer> consumers = new();

    public int Id { get; }

    public IReadOnlyCollection<PowerNode> Nodes => nodes;

    public int NodeCount => nodes.Count;
    public bool IsEmpty => nodes.Count == 0;

    public float MaxGeneration { get; private set; }
    public float CurrentGeneration { get; private set; }
    public float AvailableGeneration { get; private set; }
    public bool IsTripped { get; private set; }

    public float MaxConsumption { get; private set; }
    public float CurrentConsumption { get; private set; }

    public bool HasEnoughPower =>
        !IsTripped && CurrentGeneration >= CurrentConsumption;


    public PowerNetwork()
    {
        Id = nextId++;
    }


    public bool AddNode(PowerNode node, bool recalculate = true)
    {
        if (node == null)
            return false;

        if (nodes.Contains(node))
            return false;

        if (node.Network != null &&
            node.Network != this)
        {
            node.Network.RemoveNode(node, recalculate);
        }

        nodes.Add(node);
        node.SetNetwork(this);

        if (recalculate) RecalculatePower(false);

        return true;
    }


    public bool RemoveNode(PowerNode node, bool recalculate = true)
    {
        if (node == null)
            return false;

        if (!nodes.Remove(node))
            return false;

        if (node.Network == this)
            node.SetNetwork(null);

        if (recalculate) RecalculatePower(false);

        return true;
    }


    public bool Contains(PowerNode node)
    {
        return node != null &&
               nodes.Contains(node);
    }


    public void Merge(PowerNetwork other)
    {
        if (other == null)
            return;

        if (other == this)
            return;

        PowerNode[] otherNodes =
            new PowerNode[other.nodes.Count];

        other.nodes.CopyTo(otherNodes);

        foreach (PowerNode node in otherNodes)
        {
            AddNode(node, false);
        }

        other.Clear();
        RecalculatePower(false);
    }


    public void Clear()
    {
        foreach (PowerNode node in nodes)
            if (node != null && node.Network == this) node.SetNetwork(null);
        nodes.Clear();
        producers.Clear();
        consumers.Clear();
        ResetPowerValues();
    }

    /// <summary>
    /// 현재 전력망의 발전량 / 소비량을 다시 계산하고,
    /// Consumer들에게 실제 전력 공급 여부를 전달해.
    /// </summary>
    public void RecalculatePower(bool allowTrip = true)
    {
        float maxGeneration = 0f;
        float currentGeneration = 0f;
        float availableGeneration = 0f;
        bool isTripped = false;
        producers.Clear();

        float maxConsumption = 0f;
        float currentConsumption = 0f;

        consumers.Clear();


        foreach (PowerNode node in nodes)
        {
            if (node == null)
                continue;


            PowerProducer producer = node.Producer;
            if (producer != null)
            {
                maxGeneration += producer.MaxGeneration;
                currentGeneration += producer.CurrentGeneration;
                availableGeneration += producer.AvailableGeneration;
                isTripped |= producer.IsTripped;
                producers.Add(producer);
            }


            PowerConsumer consumer = node.Consumer;
            if (consumer != null)
            {
                maxConsumption += consumer.MaxConsumption;
                currentConsumption += consumer.CurrentConsumption;

                consumers.Add(consumer);
            }
        }


        // 연소기들의 Update 순서 때문에 아직 켜지지 않은 발전기를
        // 과부하로 오판하지 않도록 연료가 준비된 공급 가능량과 비교해.
        if (allowTrip && availableGeneration > 0.001f &&
            currentConsumption > availableGeneration + 0.001f)
        {
            isTripped = true;
        }

        if (isTripped)
        {
            foreach (PowerProducer producer in producers)
                producer.Trip();
            currentGeneration = 0f;
        }

        IsTripped = isTripped;
        AvailableGeneration = availableGeneration;
        MaxGeneration = maxGeneration;
        CurrentGeneration = currentGeneration;

        MaxConsumption = maxConsumption;
        CurrentConsumption = currentConsumption;


        bool hasEnoughPower =
            !IsTripped && CurrentGeneration >= CurrentConsumption;


        foreach (PowerConsumer consumer in consumers)
        {
            if (consumer == null)
                continue;

            consumer.SetPowerState(hasEnoughPower);
        }
    }


    public bool TryRestart()
    {
        // 연료 투입이나 부하 변경을 즉시 반영해서 재가동 가능 여부를 검사해.
        RecalculatePower(false);
        if (!IsTripped)
            return true;
        if (AvailableGeneration <= 0.001f ||
            CurrentConsumption > AvailableGeneration + 0.001f)
            return false;

        foreach (PowerNode node in nodes)
        {
            if (node != null && node.Producer != null)
                node.Producer.ResetTrip();
        }
        RecalculatePower(false);
        return true;
    }

    private void ResetPowerValues()
    {
        IsTripped = false;
        AvailableGeneration = 0f;
        MaxGeneration = 0f;
        CurrentGeneration = 0f;

        MaxConsumption = 0f;
        CurrentConsumption = 0f;
    }
}

