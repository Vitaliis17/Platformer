using System;
using System.Collections.Generic;
using UnityEngine;
using static RopeGeometry;

internal sealed class RopePathSolver : ICablePath
{
    private const double StopClearance = 0.000005;
    private const double StepSize = 0.5;
    private const int MaxSteps = 64;
    private const int MaxContactEvents = 256;
    private const int LimitIterations = 24;

    private readonly float _maxLength;
    private readonly RopeCollisionDetector _collision;
    private readonly List<Vector2> _points = new();
    private List<RopeContact> _live = new();
    private List<RopeContact> _working = new();
    private List<RopeContact> _trial = new();
    private List<RopeContact> _atLimit = new();
    private Vector2 _origin;

    public RopePathSolver(float maxLength, RopeCollisionDetector collision)
    {
        _maxLength = NonNegative(maxLength);
        _collision = collision;
        Points = _points.AsReadOnly();
        _points.Add(Vector2.zero);
    }

    public IReadOnlyList<Vector2> Points { get; }
    public Vector2 Tip { get; private set; }
    public Vector2 LastPivot => Pivot(_live);
    public float Length { get; private set; }
    public float RemainingLength => Mathf.Max(0f, _maxLength - Length);
    public float FreeRadius => (float)Math.Max(0, _maxLength - Prefix(_live));

    public void Reset(Vector2 origin)
    {
        _origin = IsFinite(origin) ? origin : Vector2.zero;
        _collision.Capture(_origin, _maxLength);
        _live.Clear();
        Publish(_origin);
    }

    public CableMove Evaluate(Vector2 target, bool commit)
    {
        if (!IsFinite(target) || target.Equals(Tip))
            return new CableMove(Tip, false, false);

        _working.Clear();
        _working.AddRange(_live);
        Vector2 position = Tip;
        Stop stop = Advance(ref position, target);

        if (stop == Stop.Length)
            TryTangentialMotion(ref position, target);

        if (commit)
        {
            (_live, _working) = (_working, _live);
            Publish(position);
        }

        return new CableMove(position, stop == Stop.Obstacle, stop == Stop.Length);
    }

    private void TryTangentialMotion(ref Vector2 position, Vector2 target)
    {
        Vector2 pivot = Pivot(_working);
        double available = Math.Max(0, _maxLength - Prefix(_working));
        double distance = Distance(pivot, target);

        if (available <= PositionTolerance || distance <= available)
            return;

        Vector2 projected = Interpolate(pivot, target, (available - PositionTolerance) / distance);
        // The caller moves directly from Tip to the returned position. Replay that chord
        // from the live history before accepting the projection.
        (_atLimit, _working) = (_working, _atLimit);
        _working.Clear();
        _working.AddRange(_live);
        Vector2 tangentPosition = Tip;

        if (Advance(ref tangentPosition, projected) == Stop.None)
            position = tangentPosition;
        else
            (_atLimit, _working) = (_working, _atLimit);
    }

    public void Retract(float distance)
    {
        if (float.IsNaN(distance) || distance <= 0f)
            return;

        Vector2 position = Tip;
        double remaining = distance;

        while (_live.Count != 0)
        {
            Vector2 bend = Pivot(_live);
            double segment = Distance(position, bend);

            if (remaining < segment)
            {
                Publish(Interpolate(position, bend, remaining / segment));
                return;
            }

            remaining -= segment;
            position = bend;
            _live.RemoveAt(_live.Count - 1);
        }

        double last = Distance(position, _origin);
        Publish(remaining < last ? Interpolate(position, _origin, remaining / last) : _origin);
    }

    private Stop Advance(ref Vector2 position, Vector2 target)
    {
        Vector2 start = position;
        double distance = Distance(start, target);

        if (distance == 0)
            return Stop.None;

        // Both endpoints of any feasible motion are within MaxLength of the origin.
        // Cap the sweep along extreme inputs so bisection keeps world-space precision.
        double horizon = 2.0 * _maxLength + StepSize;

        if (distance > horizon)
        {
            target = Interpolate(start, target, horizon / distance);
            distance = Distance(start, target);
        }

        double hit = _collision.FirstBlock(start, target);
        bool blocked = hit <= 1;
        double fraction = blocked ? Math.Max(0, hit - StopClearance / distance) : 1;
        int steps = _collision.HasObstacles
            ? (int)Math.Min(MaxSteps, Math.Ceiling(distance * fraction / StepSize))
            : 1;

        for (int step = 1; step <= steps; step++)
        {
            Vector2 next = Interpolate(start, target, fraction * step / steps);
            Stop stop = TryStep(ref position, next);

            if (stop == Stop.None)
                continue;

            if (blocked && Distance(position, Interpolate(start, target, hit)) <= 2 * StopClearance)
                return Stop.Obstacle;

            return stop;
        }

        return blocked ? Stop.Obstacle : Stop.None;
    }

    private Stop TryStep(ref Vector2 position, Vector2 target)
    {
        Stop result = TraceCandidate(position, target);

        if (result == Stop.None)
        {
            Accept(ref position, target);
            return Stop.None;
        }

        // Failure is transactional. Search the prefix of the same swept step for a safe endpoint.
        double low = 0;
        double high = 1;
        double distance = Distance(position, target);

        for (int i = 0; i < LimitIterations && (high - low) * distance > PositionTolerance; i++)
        {
            double mid = (low + high) * 0.5;
            Stop trial = TraceCandidate(position, Interpolate(position, target, mid));

            if (trial == Stop.None)
                low = mid;
            else
            {
                high = mid;
                result = trial;
            }
        }

        if (low > 0)
        {
            Vector2 safe = Interpolate(position, target, low);

            if (TraceCandidate(position, safe) == Stop.None)
                Accept(ref position, safe);
        }

        return result;
    }

    private Stop TraceCandidate(Vector2 from, Vector2 to)
    {
        _trial.Clear();
        _trial.AddRange(_working);

        if (from.Equals(to))
            return Stop.None;

        for (int i = 0; i < MaxContactEvents; i++)
        {
            Vector2 pivot = Pivot(_trial);
            double unwrap = FindUnwrap(pivot, from, to);
            bool wraps = _collision.FindWrap(pivot, from, to, out Vector2 bend, out double wrap, out int side);

            if (unwrap <= 1 && unwrap <= wrap)
            {
                Vector2 eventTip = Interpolate(from, to, unwrap);
                Vector2 previous = _trial.Count > 1 ? _trial[^2].Point : _origin;

                if (HasBlock(previous, eventTip))
                    return Stop.Unresolved;

                _trial.RemoveAt(_trial.Count - 1);
                from = eventTip;
                continue;
            }

            if (!wraps)
            {
                if (HasBlock(pivot, to))
                    return Stop.Unresolved;

                return Prefix(_trial) + Distance(pivot, to) <= _maxLength ? Stop.None : Stop.Length;
            }

            Vector2 wrapTip = Interpolate(from, to, wrap);

            if (HasBlock(pivot, bend) || HasBlock(bend, wrapTip))
                return Stop.Unresolved;

            _trial.Add(new RopeContact(bend, side, Prefix(_trial) + Distance(pivot, bend)));
            from = wrapTip;
        }

        return Stop.Unresolved;
    }

    private double FindUnwrap(Vector2 pivot, Vector2 from, Vector2 to)
    {
        if (_trial.Count == 0)
            return double.PositiveInfinity;

        RopeContact contact = _trial[^1];
        Vector2 previous = _trial.Count > 1 ? _trial[^2].Point : _origin;
        Vector2 incoming = pivot - previous;
        double start = contact.Side * Cross(incoming, from - pivot);
        double end = contact.Side * Cross(incoming, to - pivot);
        double epsilon = PositionTolerance * Distance(pivot, previous);

        if (end >= -epsilon)
            return double.PositiveInfinity;

        double time = start <= 0 ? 0 : start / (start - end);
        Vector2 eventTip = Interpolate(from, to, time);
        return Dot(incoming, eventTip - pivot) >= -epsilon ? time : double.PositiveInfinity;
    }

    private bool HasBlock(Vector2 start, Vector2 end)
        => _collision.FirstBlock(start, end) <= 1;

    private void Accept(ref Vector2 position, Vector2 target)
    {
        (_working, _trial) = (_trial, _working);
        position = target;
    }

    private Vector2 Pivot(List<RopeContact> contacts) => contacts.Count == 0 ? _origin : contacts[^1].Point;
    private static double Prefix(List<RopeContact> contacts) => contacts.Count == 0 ? 0 : contacts[^1].PrefixLength;

    private void Publish(Vector2 position)
    {
        Tip = position;
        Length = (float)(Prefix(_live) + Distance(LastPivot, Tip));
        _points.Clear();
        _points.Add(_origin);

        foreach (RopeContact contact in _live)
            _points.Add(contact.Point);

        if (!LastPivot.Equals(Tip))
            _points.Add(Tip);
    }

    private enum Stop
    {
        None,
        Obstacle,
        Length,
        Unresolved
    }
}
