using R3;
using System;
using UnityEngine;
using Zenject;

public class PlayerMovementController : IInitializable, IDisposable
{
    [Inject] private IMovementReader _movementReader;
    [Inject] private IJumpReader _jumpReader;

    [Inject] private Player _player;
    [Inject] private IVelocitySetter _setter;

    [Inject] private ICurrentAnimationNameContainer _animationNameContainer;

    [Inject(Id = TriggerNames.GroundChecker)] private IHaveTriggerEvent _groundChecker;

    [Inject(Id = TriggerNames.Ladder)] private IHaveTriggerEvent _ladderMap;

    private DisposableBag _bag;

    public void Initialize()
    {
        const float VerticalOffset = 0.5f;
        const float NoMovement = 0f;

        _bag.Add(_movementReader.Moved.Subscribe(direction => _player.ReadHorizontalInput(direction.x)));

        Observable<Vector2> observable = _movementReader.Moved
            .Where(direction => direction.sqrMagnitude != NoMovement)
            .Where(_ => _animationNameContainer.CurrentAnimationName != AnimationNames.Falling)
            .Where(_ => _animationNameContainer.CurrentAnimationName != AnimationNames.Landing);

        _bag.Add(observable.Subscribe(direction => _player.MoveHorizontal(direction.x)));


        _bag.Add(observable.Where(_ => _ladderMap.IsTriggered.CurrentValue)
            .Where(direction => Mathf.Abs(direction.y) > VerticalOffset)
            .Subscribe(direction => _player.MoveVertical(direction.y)));

        _bag.Add(_jumpReader.Jumped.Subscribe(_ =>
        {
            bool allowGroundJump = _animationNameContainer.CurrentAnimationName != AnimationNames.Falling
                && _animationNameContainer.CurrentAnimationName != AnimationNames.Landing
                && _groundChecker.HaveTriggered();

            if (!_player.TryQueueCableJump(allowGroundJump) && allowGroundJump)
                _player.Jump();
        }));

        _bag.Add(Observable.Interval(TimeSpan.FromSeconds(Time.fixedDeltaTime))
            .Subscribe(_ => _setter.SetVelocity(_ladderMap.HaveTriggered())));
    }

    public void Dispose()
        => _bag.Dispose();
}
