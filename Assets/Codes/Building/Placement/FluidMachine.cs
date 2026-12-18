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
    private float coalTime, waterTime, extraction;
    private PowerConsumer motor;
    private PowerProducer plant;
    private Direction incoming;
    private Vector3Int inlet;
    private ItemData fuel;
    private SpriteRenderer visual;
    private Sprite idle;

    internal void Install(Vector3Int anchor, int turns)
    {
        visual = GetComponent<SpriteRenderer>();
        idle = visual.sprite;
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

    public bool TryReceive(ItemOnBelt item) => TryReceiveFromDirection(item, incoming);
    public bool TryReceiveFromDirection(ItemOnBelt item, Direction movement, float initialTimer = 0)
    {
        if (plant == null || movement != incoming || item == null || item.Item == null ||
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
        if (motor != null || plant != null)
            visual.sprite = Running && frames.Length > 0 ? frames[(int)(Time.time * 8) % frames.Length] : idle;
        return Stored;
    }
}
