using System.Collections.Generic;
using UnityEngine;

public sealed class FluidMachine : MonoBehaviour, IDirectionalReceiver
{
    public enum Kind { Pump, Tank, Valve, Generator }
    public Kind kind;
    public Sprite waterTile;
    public Sprite[] frames;
    public int Capacity => kind == Kind.Tank ? 100 : kind == Kind.Valve ? 2 : 20;
    public float Rate { get; private set; } = 60;
    public int Coal { get; private set; }
    public bool CanGenerate => (coalTime > 0 || Coal > 0) && (waterTime > 0 || Stored > 0);
    public int Stored { get; private set; }
    public bool Running { get; private set; }

    // UI observations; these values do not change the simulation or its scheduling.
    public float CapacityLiters => Capacity * 0.5f;
    public float StoredLiters { get; private set; }
    public int LinkedPortCount { get; private set; }
    public bool InputConnected { get; private set; }
    public bool OutputConnected { get; private set; }
    public float InflowLitersPerMinute { get; private set; }
    public float OutflowLitersPerMinute { get; private set; }
    public int NetFlowDirection { get; private set; } // local port 0 = left, port 1 = right
    public bool HasFlowSample => flowSamples > 0;
    public float PumpPowerMW => motor != null && motor.HasPower ? motor.CurrentConsumption : 0f;
    public float PumpMaxPowerMW => motor != null ? motor.MaxConsumption : 3f;
    public bool PumpHasPower => motor != null && motor.HasPower;
    public IReadOnlyList<float> StorageHistory => storageHistory;

    private const int FlowWindow = 5;
    private const int MaxHistorySamples = 61;
    private readonly int[] incomingSamples = new int[FlowWindow];
    private readonly int[] outgoingSamples = new int[FlowWindow];
    private readonly int[] directionSamples = new int[FlowWindow];
    private readonly float[] secondsSamples = new float[FlowWindow];
    private readonly List<float> storageHistory = new List<float>(MaxHistorySamples);
    private int incomingPackets, outgoingPackets, outgoingDirection, flowSamples, flowWrite;
    private float sampleSeconds;

    internal void RecordFluidIncoming()
    {
        if (kind != Kind.Generator) incomingPackets++;
    }

    internal void RecordFluidOutgoing(int portIndex)
    {
        if (kind == Kind.Generator) return;
        outgoingPackets++;
        if (kind == Kind.Valve)
            outgoingDirection += portIndex == 0 ? -1 : portIndex == 1 ? 1 : 0;
    }

    internal void ObserveFluid(float seconds, int packets, int linked, bool input, bool output)
    {
        StoredLiters = packets * 0.5f;
        LinkedPortCount = linked;
        InputConnected = input;
        OutputConnected = output;
        sampleSeconds += seconds;
        if (sampleSeconds < 0.9999f) return;

        incomingSamples[flowWrite] = incomingPackets;
        outgoingSamples[flowWrite] = outgoingPackets;
        directionSamples[flowWrite] = outgoingDirection;
        secondsSamples[flowWrite] = sampleSeconds;
        flowWrite = (flowWrite + 1) % FlowWindow;
        flowSamples = Mathf.Min(flowSamples + 1, FlowWindow);
        incomingPackets = outgoingPackets = outgoingDirection = 0;
        sampleSeconds = 0f;

        int received = 0, sent = 0, direction = 0;
        float elapsed = 0f;
        for (int i = 0; i < flowSamples; i++)
        {
            received += incomingSamples[i];
            sent += outgoingSamples[i];
            direction += directionSamples[i];
            elapsed += secondsSamples[i];
        }
        InflowLitersPerMinute = elapsed > 0 ? received * 30f / elapsed : 0f;
        OutflowLitersPerMinute = elapsed > 0 ? sent * 30f / elapsed : 0f;
        NetFlowDirection = direction > 0 ? 1 : direction < 0 ? -1 : 0;

        if (kind == Kind.Tank)
        {
            if (storageHistory.Count >= MaxHistorySamples) storageHistory.RemoveAt(0);
            storageHistory.Add(StoredLiters);
        }
    }

    private float coalTime, waterTime, extraction;
    private PowerConsumer motor;
    private PowerProducer plant;
    private Direction incoming;
    private Vector3Int inlet;
    private ItemData fuel;
    private SpriteRenderer visual;
    private Sprite idle;

    private void Awake()
    {
        visual = GetComponent<SpriteRenderer>();
        // A reimported or missing idle sprite must not break placement.
        if (visual != null && visual.sprite == null && frames != null)
            foreach (var frame in frames)
                if (frame != null)
                {
                    visual.sprite = frame;
                    break;
                }
    }

    internal void Install(Vector3Int anchor, int turns)
    {
        visual = GetComponent<SpriteRenderer>();
        idle = visual != null ? visual.sprite : null;
        if (kind == Kind.Tank) storageHistory.Add(0f);
        if (kind == Kind.Pump)
            gameObject.AddComponent<PowerConsumer>().SetMaxConsumption(3);
        motor = GetComponent<PowerConsumer>();
        if (kind != Kind.Generator) return;
        plant = gameObject.AddComponent<PowerProducer>();
        plant.SetMaxGeneration(120);
        plant.SetProducing(false);
        GetComponent<PowerNode>().SetConnectionLimit(2);
        inlet = anchor;
        incoming = Direction.Right;
        for (int i = 0; i < turns; i++) incoming = DirectionUtility.TurnLeft(incoming);
        LogisticsRegistry.Register(inlet, this);
    }

    public bool CanReceiveCoalFrom(Direction movement) => plant != null && movement == incoming;

    public bool TryReceive(ItemOnBelt item) => TryReceiveFromDirection(item, incoming);
    public bool TryReceiveFromDirection(ItemOnBelt item, Direction movement, float initialTimer = 0)
    {
        if (!CanReceiveCoalFrom(movement) || item == null || item.Item == null ||
            item.Item.ItemId != "coal" || Coal >= item.Item.MaxStack) return false;
        fuel = item.Item;
        Coal++;
        Destroy(item.gameObject);
        return true;
    }

    private void OnDisable()
    {
        if (plant != null) LogisticsRegistry.Unregister(inlet, this);
    }

    internal void Recover(PlayerInventory inventory)
    {
        if (Coal > 0) inventory.AddItem(fuel, Coal);
        Coal = 0;
    }

    public void SetRate(float value) => Rate = Mathf.Clamp(Mathf.Round(value * 2) / 2, 0, 120);

    internal int Step(float seconds, int units, bool connected)
    {
        Stored = units;
        if (motor != null)
        {
            bool demand = connected && units < Capacity;
            motor.SetPowerDemand(demand);
            Running = demand && motor.HasPower;
            if (Running && (extraction += seconds) >= 0.999999f)
            {
                extraction = Mathf.Max(0, extraction - 1);
                Stored++;
            }
        }
        if (plant != null)
        {
            Running = !plant.IsTripped && CanGenerate;
            plant.SetProducing(Running);
            if (Running)
            {
                if (coalTime <= 0) { Coal--; coalTime = 15; }
                if (waterTime <= 0) { Stored--; waterTime = 1; }
                float elapsed = Mathf.Min(seconds, Mathf.Min(coalTime, waterTime));
                coalTime -= elapsed;
                waterTime -= elapsed;
                if (coalTime < 0.0001f) coalTime = 0;
                if (waterTime < 0.0001f) waterTime = 0;
            }
        }
        if (visual != null && (motor != null || plant != null))
        {
            Sprite frame = Running && frames != null && frames.Length > 0
                ? frames[(int)(Time.time * 8) % frames.Length] : idle;
            if (frame != null) visual.sprite = frame;
        }
        return Stored;
    }
}
