using Zenject;

public sealed class PointerInteraction
{
    [Inject] private InteractionTargetSelector _targets;
    [Inject] private IInventoryContainer _inventory;
    [Inject] private IZoneChecker _zone;
    [Inject] private IHavePosition _player;

    public ITransferable Press()
    {
        IPointerInteractable target = _targets.Select(out ICableMount mount);
        IInventoryContainer storage = mount as IInventoryContainer;

        if (target == null || _zone.IsInside(_player.Position, target.Position) == false)
            return null;

        if (mount != null && _zone.IsInside(_player.Position, mount.ConnectionPoint.position) == false)
            return null;

        if (mount == null && target is ITransferable item && _inventory.IsEqual(item))
            storage = _inventory;

        if (target is ICableHandle handle && CanGrab(handle, storage) == false)
            return null;

        ITransferable selected = target.OnPointerPress();

        if (selected != null && storage != null && storage.IsEqual(selected))
            storage.Get().TurnOffTrigger();

        return selected;
    }

    private bool CanGrab(ICableHandle handle, IInventoryContainer storage)
    {
        if (storage != null)
            return ReferenceEquals(storage, _inventory);

        return handle.Cable.State != CableState.Carried;
    }
}
