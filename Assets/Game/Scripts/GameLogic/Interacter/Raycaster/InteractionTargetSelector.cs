using UnityEngine;
using Zenject;

public sealed class InteractionTargetSelector
{
    [Inject] private IRaycaster<ICableSource> _sources;
    [Inject] private IRaycaster<ICableSocket> _sockets;
    [Inject] private IRaycaster<IInventoryContainer> _inventories;
    [Inject] private IRaycaster<IPointerInteractable> _items;

    [Inject] private IInventoryContainer _inventory;
    [Inject] private IZoneChecker _zone;
    [Inject] private IHavePosition _player;

    public IPointerInteractable Select(out IInventoryContainer storage)
    {
        storage = null;
        ICableSource source = _sources.Raycast();

        if (source != null)
            return source;

        ICableSocket socket = _sockets.Raycast();

        if (socket?.Occupant is ICable cable)
            return IsInside(socket.ConnectionPoint.position) ? cable.End as IPointerInteractable : null;

        IInventoryContainer slot = _inventories.Raycast();

        if (slot?.Peek() is ITransferable stored)
        {
            if (IsInside(slot.ConnectionPoint.position) == false ||
                stored is ICableHandle && ReferenceEquals(slot, _inventory) == false)
            {
                return null;
            }

            storage = slot;

            return stored as IPointerInteractable;
        }

        IPointerInteractable target = _items.Raycast();

        if (target is ITransferable item && _inventory.IsEqual(item))
            storage = _inventory;

        if (target is ICableHandle handle && handle.Cable?.State == CableState.Carried && storage == null)
            return null;

        return target;
    }

    private bool IsInside(Vector2 position)
        => _zone.IsInside(_player.Position, position);
}
