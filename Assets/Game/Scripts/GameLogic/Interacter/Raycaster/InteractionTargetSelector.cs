using Zenject;

public sealed class InteractionTargetSelector : IInteractionTargetSelector
{
    [Inject] private IRaycaster<ICableSource> _sources;
    [Inject] private IRaycaster<ICableSocket> _sockets;
    [Inject] private IRaycaster<IInventoryContainer> _inventories;
    [Inject] private IRaycaster<IPointerInteractable> _items;

    [Inject] private IInventoryContainer _inventory;

    public PointerTarget Select()
    {
        ICableSource source = _sources.Raycast();

        if (source != null)
            return new PointerTarget(source);

        ICableSocket socket = _sockets.Raycast();

        if (socket?.Occupant is ICable cable)
            return new PointerTarget(cable.End, socket);

        IInventoryContainer slot = _inventories.Raycast();

        if (slot?.Peek() is ITransferable stored)
            return new PointerTarget(stored, slot, slot);

        IPointerInteractable target = _items.Raycast();

        if (target is ITransferable item && _inventory.IsEqual(item))
            return new PointerTarget(target, storage: _inventory);

        return new PointerTarget(target);
    }
}
