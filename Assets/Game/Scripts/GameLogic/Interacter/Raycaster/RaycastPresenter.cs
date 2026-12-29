using R3;
using System;
using UnityEngine;
using Zenject;

public class RaycastPresenter : IInitializable, IFixedTickable, IDisposable
{
    [Inject] private ITouchReader _touchReader;
    [Inject] private IHoldReader _holdReader;
    [Inject] private IZoneChecker _zoneChecker;
    [Inject] private IHavePosition _origin;

    [Inject] private IRaycaster<ITransferable> _transferableRaycaster;
    [Inject] private IRaycaster<IInventoryContainer> _inventoryContainerRaycaster;
    [Inject] private IRaycaster<ICableSource> _sourceRaycaster;
    [Inject] private IRaycaster<ICableSocket> _socketRaycaster;

    [Inject] private ITransferator<ITransferable> _transferator;

    [Inject] private IContainer _container;
    [Inject] private IInventoryContainer _inventoryContainer;

    private bool _isPressing;
    private IDisposable _pressSubscription;

    public void Initialize()
        => _pressSubscription = _touchReader.PressChanged.Subscribe(OnPressChanged);

    public void Dispose()
    {
        _pressSubscription?.Dispose();
        _container.Dispose();
    }

    public void FixedTick()
    {
        if (_isPressing && _container.IsEmpty() == false)
            TransferHeld(_holdReader.HoldChanged.CurrentValue);
    }

    private void TransferHeld(Vector2 pixelPosition)
    {
        ITransferable item = _container.Get();

        if (item is ICableHandle handle)
        {
            if (handle.Cable == null || handle.Cable.State != CableState.Held)
            {
                _container.SetEmpty();

                return;
            }

            if (_origin is Player player && player.IsFalling && IsInside(item.Rigidbody.position) == false)
            {
                _container.SetEmpty();
                handle.Cable.ReturnToSource();

                return;
            }
        }

        Vector2 worldPosition = _transferator.TranslatePixelPosition(pixelPosition);
        Vector2 targetPosition = _zoneChecker.ReadPoint(_origin.Position, worldPosition);

        _transferator.Transfer(targetPosition, item);
    }

    private void OnPressChanged(bool isPressed)
    {
        if (isPressed == _isPressing)
            return;

        _isPressing = isPressed;

        if (isPressed && _container.IsEmpty())
            TakeItem();
        else if (isPressed == false && _container.IsEmpty() == false)
            ReleaseItem();
    }

    private void TakeItem()
    {
        ICableSource source = _sourceRaycaster.Raycast();

        if (source != null)
        {
            if (IsInside(source.Position) == false)
            {
                return;
            }

            if (source.CableState == CableState.Inactive && source.TryTake(out ITransferable end))
            {
                _container.Set(end);
            }
            else if (source.CableState == CableState.Carried || source.CableState == CableState.Connected)
            {
                source.TryRecall();
            }

            return;
        }

        ICableSocket socket = _socketRaycaster.Raycast();

        if (socket?.Occupant is ICable connected)
        {
            if (IsInside(socket.ConnectionPoint.position))
            {
                TryGrabCable(connected, CableState.Connected);
            }

            return;
        }

        IInventoryContainer inventory = _inventoryContainerRaycaster.Raycast();
        ITransferable item = _transferableRaycaster.Raycast();

        if (inventory != null && inventory.IsEmpty() == false)
        {
            ICableHandle carried = FindStoredHandle(inventory, item);

            if (carried != null)
            {
                if (ReferenceEquals(inventory, _inventoryContainer))
                {
                    TryGrabCable(carried.Cable, CableState.Carried);
                }

                return;
            }

            // Keep the ordinary extraction sequence, including releasing the trigger before the item ray.
            ITransferable extracted = inventory.Get();
            extracted.TurnOffTrigger();
            item = _transferableRaycaster.Raycast();
        }

        if (item == null || IsInside(item.Position) == false)
            return;

        if (item is ICableHandle handle)
        {
            if (handle.Cable != null && handle.Cable.State == CableState.Connected)
            {
                TryGrabCable(handle.Cable, CableState.Connected);
            }
            else if (handle.Cable != null && handle.Cable.State == CableState.Carried && _inventoryContainer.IsEqual(item))
            {
                TryGrabCable(handle.Cable, CableState.Carried);
            }

            return;
        }

        item.DisablePhysics();
        _container.Set(item);
    }

    private static ICableHandle FindStoredHandle(IInventoryContainer inventory, ITransferable hit)
    {
        if (hit is ICableHandle handle && inventory.IsEqual(hit))
            return handle;

        if (inventory is Component component)
        {
            foreach (ICableHandle child in component.GetComponentsInChildren<ICableHandle>(true))
            {
                if (child is ITransferable item && inventory.IsEqual(item))
                {
                    return child;
                }
            }
        }

        return null;
    }

    private void TryGrabCable(ICable cable, CableState expectedState)
    {
        if (cable != null && cable.State == expectedState && IsInside(cable.End.Position) && cable.TryGrab())
            _container.Set(cable.End);
    }

    private void ReleaseItem()
    {
        ITransferable item = _container.Get();

        if (item is ICableHandle handle)
        {
            if (handle.Cable != null &&
                handle.Cable.State == CableState.Held &&
                TryPlaceCable(handle.Cable, item.Rigidbody.position) == false)
            {
                handle.Cable.ReturnToSource();
            }
        }
        else
        {
            IInventoryContainer inventory = _inventoryContainerRaycaster.Raycast();

            if (inventory != null && inventory.IsEmpty())
            {
                item.TurnOnTrigger();
                inventory.Set(item);
            }
            else
            {
                item.EnablePhysics();
            }
        }

        _container.SetEmpty();
    }

    private bool TryPlaceCable(ICable cable, Vector2 endPosition)
    {
        if (cable.Tracking != RopeTrackingState.Following)
            return false;

        ICableSocket socket = _socketRaycaster.Raycast();

        if (socket != null)
        {
            return socket.Occupant == null &&
                HasReachedTarget(socket, socket.ConnectionPoint, endPosition) &&
                cable.TryDock(socket);
        }

        IInventoryContainer inventory = _inventoryContainerRaycaster.Raycast();

        return inventory is Component slot && ReferenceEquals(inventory, _inventoryContainer) &&
            inventory.IsEmpty() && HasReachedTarget(slot, slot.transform, endPosition) &&
            cable.TryCarry(inventory, slot.transform);
    }

    private bool HasReachedTarget(object target, Transform mount, Vector2 endPosition)
    {
        if (IsInside(mount.position) == false || IsInside(endPosition) == false)
            return false;

        if (target is Component component)
        {
            foreach (Collider2D collider in component.GetComponents<Collider2D>())
            {
                if (collider.enabled && collider.OverlapPoint(endPosition))
                {
                    return true;
                }
            }
        }

        const float positionTolerance = 0.001f;

        return (endPosition - (Vector2)mount.position).sqrMagnitude <= positionTolerance * positionTolerance;
    }

    private bool IsInside(Vector2 position)
        => _zoneChecker.IsInside(_origin.Position, position);
}
