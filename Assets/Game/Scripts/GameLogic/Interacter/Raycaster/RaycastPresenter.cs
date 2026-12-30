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

    [Inject] private IPointerInteraction _interaction;
    [Inject] private IHoldBehaviour _defaultHold;
    [Inject] private List<ISpecialHoldBehaviour> _specialHolds;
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
        ITransferable item = _interaction.Press();

        if (item == null)
            return;

        _holding = SelectHold(item);
        _hands.Set(item);
    }

    private IHoldBehaviour SelectHold(ITransferable item)
    {
        foreach (ISpecialHoldBehaviour behaviour in _specialHolds)
        {
            if (behaviour.CanHandle(item))
            {
                return behaviour;
            }
        }

        return _defaultHold;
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
