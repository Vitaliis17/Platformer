using UnityEngine;

internal sealed class CableTracking
{
    private const float PositionTolerance = 0.001f;
    private const float SquaredPositionTolerance = PositionTolerance * PositionTolerance;

    private readonly ICablePath _path;
    private readonly CableEnd _end;
    private readonly LayerMask _obstacleLayers;

    private Vector2 _positionBeforeBlocking;
    private bool _isAwaitingPhysicsStep;
    private Vector2? _safeCarriedPosition;
    private bool _isRecoveringFromObstacle;

    public RopeTrackingState State { get; private set; }

    public CableTracking(ICablePath path, CableEnd end, LayerMask obstacleLayers)
    {
        _path = path;
        _end = end;
        _obstacleLayers = obstacleLayers;
    }

    public void Reset()
    {
        State = RopeTrackingState.Following;
        _isAwaitingPhysicsStep = false;
        _isRecoveringFromObstacle = false;
        _safeCarriedPosition = null;
    }

    public void FinishPhysicsStep()
        => _isAwaitingPhysicsStep = false;

    public bool IsTaut()
        => State == RopeTrackingState.Following && _path.RemainingLength <= PositionTolerance;

    public Vector2 GetAllowedPosition(Vector2 target)
    {
        if (State == RopeTrackingState.Blocked)
            return target;

        CableMove preview = _path.Evaluate(target, false);

        if (_isRecoveringFromObstacle)
        {
            if (preview.HitObstacle || _end.OverlapsObstacle(preview.Position, _obstacleLayers))
            {
                return _end.Rigidbody.position;
            }

            _isRecoveringFromObstacle = false;
        }

        if (preview.HitObstacle == false)
            return preview.Position;

        _path.Evaluate(target, true);

        State = RopeTrackingState.Blocked;
        _positionBeforeBlocking = _end.Rigidbody.position;
        _isAwaitingPhysicsStep = true;

        return target;
    }

    public void Attach(Vector2 destination, bool carried)
    {
        Reset();
        _path.Evaluate(destination, true);

        if (carried && _end.OverlapsObstacle(destination, _obstacleLayers) == false)
            _safeCarriedPosition = destination;
    }

    public void TrackMount(Vector2 position, bool carried, float reconnectDistance)
    {
        if (carried == false)
        {
            if (position.Equals(_path.Tip) == false)
            {
                _path.Evaluate(position, true);
            }

            return;
        }

        TrackFreeEnd(position, reconnectDistance);

        if (State == RopeTrackingState.Following &&
            _end.OverlapsObstacle(position, _obstacleLayers) == false &&
            (position - _path.Tip).sqrMagnitude <= SquaredPositionTolerance)
            _safeCarriedPosition = position;
    }

    public void TrackFreeEnd(Vector2 position, float reconnectDistance)
    {
        if (State == RopeTrackingState.Blocked)
        {
            // Input can request a crossing before physics has moved the handle.
            if (_isAwaitingPhysicsStep && position.Equals(_positionBeforeBlocking))
            {
                return;
            }

            float squaredReconnectDistance = reconnectDistance * reconnectDistance;

            if ((position - _path.Tip).sqrMagnitude > squaredReconnectDistance ||
                IsReachable(position) == false)
            {
                return;
            }

            _path.Evaluate(position, true);
            State = RopeTrackingState.Following;

            return;
        }

        if (position.Equals(_path.Tip) == false && _path.Evaluate(position, true).HitObstacle)
            State = RopeTrackingState.Blocked;
    }

    public bool TryGetGrabPosition(bool carried, float planeZ, out Vector3 position, out bool recover)
    {
        position = _end.transform.position;
        recover = carried && _end.OverlapsObstacle(position, _obstacleLayers);

        if (recover == false)
            return true;

        Vector2 safe = _safeCarriedPosition ?? _path.Tip;
        position = new Vector3(safe.x, safe.y, planeZ);

        return _end.OverlapsObstacle(position, _obstacleLayers) == false && IsReachable(position);
    }

    public void RecoverAt(Vector2 position)
    {
        _isRecoveringFromObstacle = true;
        _path.Evaluate(position, true);
        State = RopeTrackingState.Following;
    }

    public bool CanMount(Transform mount)
        => mount != null && mount.IsChildOf(_end.transform) == false && IsReachable(mount.position);

    private bool IsReachable(Vector2 target)
    {
        CableMove move = _path.Evaluate(target, false);

        return move.HitObstacle == false && move.LengthLimited == false &&
               (move.Position - target).sqrMagnitude <= SquaredPositionTolerance;
    }
}
