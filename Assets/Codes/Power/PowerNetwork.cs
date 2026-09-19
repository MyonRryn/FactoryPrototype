using System.Collections.Generic;
using UnityEngine;

public class PowerNetwork
{
    private static int nextId = 1;

    private readonly HashSet<PowerNode> nodes = new();

    public int Id { get; }

    public IReadOnlyCollection<PowerNode> Nodes => nodes;

    public int NodeCount => nodes.Count;
    public bool IsEmpty => nodes.Count == 0;

    public float MaxGeneration { get; private set; }
    public float CurrentGeneration { get; private set; }

    public float MaxConsumption { get; private set; }
    public float CurrentConsumption { get; private set; }

    public bool HasEnoughPower =>
        CurrentGeneration >= CurrentConsumption;


    public PowerNetwork()
    {
        Id = nextId++;
    }


    public bool AddNode(PowerNode node)
    {
        if (node == null)
            return false;

        if (nodes.Contains(node))
            return false;

        if (node.Network != null &&
            node.Network != this)
        {
            node.Network.RemoveNode(node);
        }

        nodes.Add(node);
        node.SetNetwork(this);

        RecalculatePower();

        return true;
    }


    public bool RemoveNode(PowerNode node)
    {
        if (node == null)
            return false;

        if (!nodes.Remove(node))
            return false;

        if (node.Network == this)
            node.SetNetwork(null);

        RecalculatePower();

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
            AddNode(node);
        }

        RecalculatePower();
    }


    public void Clear()
    {
        PowerNode[] currentNodes =
            new PowerNode[nodes.Count];

        nodes.CopyTo(currentNodes);

        foreach (PowerNode node in currentNodes)
        {
            RemoveNode(node);
        }

        ResetPowerValues();
    }


    /// <summary>
    /// 현재 전력망의 발전량 / 소비량을 다시 계산하고,
    /// Consumer들에게 실제 전력 공급 여부를 전달해.
    /// </summary>
    public void RecalculatePower()
    {
        float maxGeneration = 0f;
        float currentGeneration = 0f;

        float maxConsumption = 0f;
        float currentConsumption = 0f;

        List<PowerConsumer> consumers =
            new List<PowerConsumer>();


        foreach (PowerNode node in nodes)
        {
            if (node == null)
                continue;


            if (node.TryGetComponent(out PowerProducer producer))
            {
                maxGeneration += producer.MaxGeneration;
                currentGeneration += producer.CurrentGeneration;
            }


            if (node.TryGetComponent(out PowerConsumer consumer))
            {
                maxConsumption += consumer.MaxConsumption;
                currentConsumption += consumer.CurrentConsumption;

                consumers.Add(consumer);
            }
        }


        MaxGeneration = maxGeneration;
        CurrentGeneration = currentGeneration;

        MaxConsumption = maxConsumption;
        CurrentConsumption = currentConsumption;


        bool hasEnoughPower =
            CurrentGeneration >= CurrentConsumption;


        foreach (PowerConsumer consumer in consumers)
        {
            if (consumer == null)
                continue;

            consumer.SetPowerState(hasEnoughPower);
        }
    }


    private void ResetPowerValues()
    {
        MaxGeneration = 0f;
        CurrentGeneration = 0f;

        MaxConsumption = 0f;
        CurrentConsumption = 0f;
    }
}
