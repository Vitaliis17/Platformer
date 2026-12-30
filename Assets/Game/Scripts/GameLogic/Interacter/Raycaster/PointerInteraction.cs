using Zenject;

public sealed class PointerInteraction : IPointerInteraction
{
    [Inject] private IInteractionTargetSelector _targets;
    [Inject] private IInventoryContainer _inventory;
    [Inject] private IZoneChecker _zone;
    [Inject] private IHavePosition _player;

    public ITransferable Press()
    {
        PointerTarget hit = _targets.Select();

        if (CanInteract(hit) == false)
            return null;

        ITransferable item = hit.Target.OnPointerPress();

        if (item == null || item is ICableHandle)
            return item;

        if (hit.Storage != null)
        {
            if (hit.Storage.TryExtract(item) == false)
            {
                return null;
            }

            item.TurnOffTrigger();
        }

        item.DisablePhysics();

        return item;
    }

    private bool CanInteract(in PointerTarget hit)
    {
        if (hit.Target == null || _zone.IsInside(_player.Position, hit.Target.Position) == false)
            return false;

        if (hit.Mount != null && _zone.IsInside(_player.Position, hit.Mount.ConnectionPoint.position) == false)
            return false;

        if (hit.Target is not ICableHandle handle)
            return true;

        if (hit.Storage != null)
            return ReferenceEquals(hit.Storage, _inventory);

        return handle.Cable.State != CableState.Carried;
    }
}
