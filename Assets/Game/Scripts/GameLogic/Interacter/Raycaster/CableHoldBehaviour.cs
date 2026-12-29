using UnityEngine;
using Zenject;

public sealed class CableHoldBehaviour : IHoldBehaviour
{
    [Inject] private IRaycaster<ICableSocket> _sockets;
    [Inject] private IRaycaster<IInventoryContainer> _inventories;

    [Inject] private IInventoryContainer _inventory;
    [Inject] private IFallState _fall;
    [Inject] private IHavePosition _player;
    [Inject] private IZoneChecker _zone;

    public bool TryBegin(ITransferable item, IInventoryContainer storage)
        => item is ICableHandle;

    public bool TryContinue(ITransferable item)
    {
        ICable cable = ((ICableHandle)item).Cable;

        if (cable.State != CableState.Held)
            return false;

        if (_fall.IsFalling == false || IsInside(item.Rigidbody.position))
            return true;

        cable.ReturnToSource();

        return false;
    }

    public void Release(ITransferable item)
    {
        ICable cable = ((ICableHandle)item).Cable;

        if (cable.State == CableState.Held && TryPlace(cable, item.Rigidbody.position) == false)
            cable.ReturnToSource();
    }

    private bool TryPlace(ICable cable, Vector2 end)
    {
        if (cable.Tracking != RopeTrackingState.Following || IsInside(end) == false)
            return false;

        ICableSocket socket = _sockets.Raycast();

        if (socket != null)
            return socket.Occupant == null && HasReached(socket, end) && cable.TryDock(socket);

        return ReferenceEquals(_inventories.Raycast(), _inventory) && _inventory.IsEmpty() &&
            HasReached(_inventory, end) && cable.TryCarry(_inventory, _inventory.ConnectionPoint);
    }

    private bool HasReached(ICableMount mount, Vector2 end)
    {
        const float PositionTolerance = 0.001f;

        Vector2 position = mount.ConnectionPoint.position;

        if (IsInside(position) == false)
            return false;

        return mount.Contains(end) || (end - position).sqrMagnitude <= PositionTolerance * PositionTolerance;
    }

    private bool IsInside(Vector2 position)
        => _zone.IsInside(_player.Position, position);
}
