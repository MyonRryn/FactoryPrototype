using UnityEngine;

public sealed class FluidMachineInteractable : ProximityInteractableBehaviour
{
    private FluidMachine machine;
    private BuildingInstance building;
    private Grid grid;

    public override bool SupportsAutomaticSelection => false;
    public override string InteractionName => building != null && building.BuildingData != null
        ? building.BuildingData.DisplayName : "유체 시설";

    public void Initialize(FluidMachine target, BuildingInstance instance, Grid worldGrid)
    {
        machine = target;
        building = instance;
        grid = worldGrid;
    }

    public override bool ContainsPointer(Vector3 worldPosition)
    {
        if (building == null || grid == null) return false;
        var cell = grid.WorldToCell(worldPosition);
        foreach (var occupied in building.OccupiedCells)
            if (occupied == cell) return true;
        return false;
    }

    public override bool CanInteract(PlayerInventory playerInventory)
        => base.CanInteract(playerInventory) && machine != null && machine.kind != FluidMachine.Kind.Generator;

    public override void Interact(PlayerInventory playerInventory)
    {
        if (CanInteract(playerInventory))
            FluidMachineUIController.OpenFor(machine, InteractionName);
    }
}
