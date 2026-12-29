using Zenject;

public sealed class InteractionTargetSelector
{
    [Inject] private IRaycaster<ICableSource> _sources;
    [Inject] private IRaycaster<ICableSocket> _sockets;
    [Inject] private IRaycaster<IInventoryContainer> _inventories;
    [Inject] private IRaycaster<IPointerInteractable> _items;

    public IPointerInteractable Select(out ICableMount mount)
    {
        mount = null;
        ICableSource source = _sources.Raycast();

        if (source != null)
            return source;

        ICableSocket socket = _sockets.Raycast();

        if (socket?.Occupant is ICable cable)
        {
            mount = socket;

            return cable.End;
        }

        IInventoryContainer slot = _inventories.Raycast();

        if (slot?.Peek() is ITransferable stored)
        {
            mount = slot;

            return stored;
        }

        return _items.Raycast();
    }
}
