using Zenject;

public sealed class ItemHoldBehaviour : IHoldBehaviour
{
    [Inject] private IRaycaster<IInventoryContainer> _inventories;

    public bool TryBegin(ITransferable item, IInventoryContainer storage)
    {
        if (storage != null && storage.IsEqual(item))
            storage.Get().TurnOffTrigger();

        return true;
    }

    public bool TryContinue(ITransferable item)
        => true;

    public void Release(ITransferable item)
    {
        IInventoryContainer slot = _inventories.Raycast();

        if (slot != null && slot.TrySet(item))
            item.TurnOnTrigger();
        else
            item.EnablePhysics();
    }
}
