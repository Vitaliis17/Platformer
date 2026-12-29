using System;
using System.Collections.Generic;
using R3;
using UnityEngine;
using Zenject;

public sealed class RaycastPresenter : IInitializable, IFixedTickable, IDisposable
{
    [Inject] private ITouchReader _touchReader;
    [Inject] private IHoldReader _holdReader;
    [Inject] private IZoneChecker _zone;
    [Inject] private IHavePosition _player;

    [Inject] private InteractionTargetSelector _targets;
    [Inject] private List<IHoldBehaviour> _behaviours;
    [Inject] private ITransferator<ITransferable> _transferator;
    [Inject] private IContainer _hands;

    private IDisposable _pressSubscription;
    private IHoldBehaviour _holding;
    private bool _isPressing;

    public void Initialize()
        => _pressSubscription = _touchReader.PressChanged.Subscribe(OnPressChanged);

    public void FixedTick()
    {
        if (_holding == null)
            return;

        ITransferable item = _hands.Get();

        if (_holding.TryContinue(item) == false)
        {
            ClearHands();

            return;
        }

        Vector2 pointer = _transferator.TranslatePixelPosition(_holdReader.HoldChanged.CurrentValue);
        Vector2 target = _zone.ReadPoint(_player.Position, pointer);

        _transferator.Transfer(target, item);
    }

    public void Dispose()
        => _pressSubscription.Dispose();

    private void OnPressChanged(bool isPressed)
    {
        if (_isPressing == isPressed)
            return;

        _isPressing = isPressed;

        if (_isPressing && _hands.IsEmpty())
            TakeItem();
        else if (_isPressing == false && _holding != null)
            ReleaseItem();
    }

    private void TakeItem()
    {
        IPointerInteractable target = _targets.Select(out IInventoryContainer storage);

        if (target == null || _zone.IsInside(_player.Position, target.Position) == false)
            return;

        ITransferable item = target.OnPointerPress();

        if (item == null)
            return;

        foreach (IHoldBehaviour behaviour in _behaviours)
        {
            if (behaviour.TryBegin(item, storage) == false)
            {
                continue;
            }

            _holding = behaviour;
            _hands.Set(item);

            return;
        }
    }

    private void ReleaseItem()
    {
        _holding.Release(_hands.Get());
        ClearHands();
    }

    private void ClearHands()
    {
        _holding = null;
        _hands.SetEmpty();
    }
}
