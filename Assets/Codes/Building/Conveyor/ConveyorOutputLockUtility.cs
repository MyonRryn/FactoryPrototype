using UnityEngine;

public static class ConveyorOutputLockUtility
{
    public static bool TryApplyOutputLockToCell(Vector3Int receiverCell, Direction incomingMoveDirection)
    {
        if (!LogisticsRegistry.TryGetReceiver(receiverCell, out IBeltReceiver receiver))
        {
            return false;
        }

        return TryApplyOutputLockToReceiver(receiver, incomingMoveDirection);
    }

    public static bool TryApplyOutputLockToReceiver(IBeltReceiver receiver, Direction incomingMoveDirection)
    {
        if (receiver == null)
        {
            return false;
        }

        if (receiver is Component component)
        {
            ConveyorBuilding conveyorBuilding = component.GetComponent<ConveyorBuilding>();
            if (conveyorBuilding != null)
            {
                conveyorBuilding.SetFixedInputDirection(incomingMoveDirection);
                return true;
            }

            ConveyorTransport conveyorTransport = component.GetComponent<ConveyorTransport>();
            if (conveyorTransport != null)
            {
                conveyorTransport.SetFixedInputDirection(incomingMoveDirection);
                return true;
            }
        }

        if (receiver is ConveyorTransport directTransport)
        {
            directTransport.SetFixedInputDirection(incomingMoveDirection);
            return true;
        }

        return false;
    }
}
