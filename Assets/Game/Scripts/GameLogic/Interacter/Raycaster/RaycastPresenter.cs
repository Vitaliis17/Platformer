using R3;
using System;
using UnityEngine;
using Zenject;

public class RaycastPresenter : IInitializable, IDisposable
{
    [Inject] private ITouchReader _touchReader;
    [Inject] private IHoldReader _holdReader;
    [Inject] private IZoneChecker _zoneChecker;
    [Inject] private IHavePosition _origin;

    [Inject] private IRaycaster<ITransferable> _transferableRaycaster;
    [Inject] private IRaycaster<IInventoryContainer> _inventoryContainerRaycaster;

    [Inject] private ITransferator<ITransferable> _transferator;

    [Inject] private IContainer _container;
    [Inject] private IInventoryContainer _inventoryContainer;

    private bool _isPressing;

    private DisposableBag _bag;

    public void Initialize()
    {
        SubscribeGettingContainerItem();
        SubscribeSettingContainerItem();

        SubscribeGettingItem();
        SubscribeTransferItem();
    }

    public void Dispose()
    {
        _container.Dispose();
        _bag.Dispose();
    }

    private bool IsInventoryContanerItem(ITransferable transferable)
    {
        IInventoryContainer container = _inventoryContainerRaycaster.Raycast();

        if (container == null)
            return false;

        return container.IsEqual(transferable);
    }

    private bool TrySetInventoryContainer()
    {
        if (_container.IsEmpty())
            return false;

        IInventoryContainer inventoryContainer = _inventoryContainerRaycaster.Raycast();

        if (inventoryContainer == null || inventoryContainer.IsEmpty() == false)
            return false;

        ITransferable transferable = _container.Get();
        transferable.TurnOnTrigger();

        if (transferable is CableEnd end)
            end.IsContained = true;

        inventoryContainer.Set(transferable);
        _container.SetEmpty();

        return true;
    }

    private void SubscribeGettingContainerItem()
    {
        _bag.Add(_touchReader.PressChanged
            .Where(isPressed => _isPressing == false && isPressed)
            .Where(_ => _container == null || _container.IsEmpty())
            .Select(_ => _inventoryContainerRaycaster.Raycast())
            .Where(container => container != null && container.IsEmpty() == false)
            .Subscribe(inventoryContainer =>
            {
                ITransferable transferable = inventoryContainer.Get();

                if (transferable is CableEnd end)
                    end.IsContained = false;

                transferable.TurnOffTrigger();
            }));
    }

    private void SubscribeSettingContainerItem()
    {
        _bag.Add(_touchReader.PressChanged
            .Where(isPressed => _isPressing && isPressed == false)
            .Subscribe(isPressed =>
            {
                if (_container.IsEmpty() == false && TrySetInventoryContainer() == false)
                {
                    ITransferable interactable = _container.Get();
                    interactable.EnablePhysics();
                    _container.SetEmpty();
                }

                _isPressing = isPressed;
            }));
    }

    private void SubscribeGettingItem()
    {
        Observable<bool> pressChanged = _touchReader.PressChanged
            .Where(isPressed => _isPressing == false && isPressed);

        _bag.Add(pressChanged
            .Select(_ => _transferableRaycaster.Raycast())
            .Where(transferable => transferable != null)
            .Where(transferable => IsInventoryContanerItem(transferable) == false)
            .Where(transferable => _zoneChecker.IsInside(_origin.Position, transferable.Position))
            .Subscribe(transferable =>
            {
                transferable.DisablePhysics();

                _container.Set(transferable);
            }));

        _bag.Add(pressChanged
            .Subscribe(_ => _isPressing = true));
    }

    private void SubscribeTransferItem()
    {
        _bag.Add(_touchReader.PressChanged
            .Where(isPressing => isPressing)
            .Where(_ => _container.IsEmpty() == false)
            .Select(_ => _holdReader.HoldChanged.CurrentValue)
            .Select(pixelPosition => _transferator.TranslatePixelPosition(pixelPosition))
            .Select(worldPosition => _zoneChecker.ReadPoint(_origin.Position, worldPosition))
            .ThrottleFirst(TimeSpan.FromSeconds(Time.fixedDeltaTime))
            .Subscribe(targetPosition => _transferator.Transfer(targetPosition, _container.Get())));
    }
}