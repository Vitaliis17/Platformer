using System;
using System.Collections.Generic;
using UnityEngine;
using static RopeGeometry;

internal sealed class RopePathSolver : ICablePath
{
    private readonly float _maxLength;
    private readonly RopeCollisionDetector _collision;
    private readonly List<Vector2> _points = new();

    private List<RopeContact> _committedContacts = new();
    private List<RopeContact> _movementContacts = new();
    private List<RopeContact> _candidateContacts = new();
    private List<RopeContact> _lengthLimitContacts = new();

    private Vector2 _origin;

    public Vector2 Tip { get; private set; }
    public float Length { get; private set; }

    public IReadOnlyList<Vector2> Points { get; }

    public Vector2 LastPivot => GetLastPivot(_committedContacts);
    public float RemainingLength => Mathf.Max(0f, _maxLength - Length);
    public float FreeRadius => (float)Math.Max(0, _maxLength - GetLengthToLastPivot(_committedContacts));

    public RopePathSolver(float maxLength, RopeCollisionDetector collision)
    {
        _maxLength = NonNegative(maxLength);
        _collision = collision;

        Points = _points.AsReadOnly();
        _points.Add(Vector2.zero);
    }

    public void Reset(Vector2 origin)
    {
        _origin = origin;
        _collision.Capture(_origin, _maxLength);

        _committedContacts.Clear();
        UpdatePath(_origin);
    }

    public CableMove Evaluate(Vector2 target, bool commit)
    {
        if (IsFinite(target) == false || target.Equals(Tip))
            return new CableMove(Tip, false, false);

        _movementContacts.Clear();
        _movementContacts.AddRange(_committedContacts);

        Vector2 position = Tip;
        MovementStopReason stopReason = AdvanceTowardsTarget(ref position, target);

        if (stopReason == MovementStopReason.Length)
            ApplyTangentialMotion(ref position, target);

        if (commit)
        {
            (_committedContacts, _movementContacts) = (_movementContacts, _committedContacts);
            UpdatePath(position);
        }

        return new CableMove(position,
            stopReason == MovementStopReason.Obstacle,
            stopReason == MovementStopReason.Length);
    }

    public void Retract(float distance)
    {
        if (float.IsNaN(distance) || distance <= 0f)
            return;

        Vector2 position = Tip;
        double remainingDistance = distance;

        while (_committedContacts.Count != 0)
        {
            Vector2 bendPoint = GetLastPivot(_committedContacts);
            double segmentLength = Distance(position, bendPoint);

            if (remainingDistance < segmentLength)
            {
                UpdatePath(Interpolate(position, bendPoint, remainingDistance / segmentLength));

                return;
            }

            remainingDistance -= segmentLength;
            position = bendPoint;
            _committedContacts.RemoveAt(_committedContacts.Count - 1);
        }

        double distanceToOrigin = Distance(position, _origin);

        UpdatePath(remainingDistance < distanceToOrigin
            ? Interpolate(position, _origin, remainingDistance / distanceToOrigin)
            : _origin);
    }

    private void UpdatePath(Vector2 position)
    {
        Tip = position;
        Length = (float)(GetLengthToLastPivot(_committedContacts) + Distance(LastPivot, Tip));

        _points.Clear();
        _points.Add(_origin);

        foreach (RopeContact contact in _committedContacts)
            _points.Add(contact.Point);

        if (LastPivot.Equals(Tip) == false)
            _points.Add(Tip);
    }

    private MovementStopReason AdvanceTowardsTarget(ref Vector2 position, Vector2 target)
    {
        const double StopClearance = 0.000005;
        const double StepSize = 0.5;
        const int MaxSteps = 64;
        const double DiameterMultiplier = 2.0;
        const int HitToleranceMultiplier = 2;

        Vector2 start = position;
        double distance = Distance(start, target);

        if (distance == 0)
            return MovementStopReason.None;

        // Both endpoints of any feasible motion are within MaxLength of the origin.
        // Cap the sweep along extreme inputs so bisection keeps world-space precision.
        double sweepLimit = DiameterMultiplier * _maxLength + StepSize;

        if (distance > sweepLimit)
        {
            target = Interpolate(start, target, sweepLimit / distance);
            distance = Distance(start, target);
        }

        double hitTime = _collision.FirstBlock(start, target);
        bool isBlocked = hitTime <= 1;
        double movementFraction = isBlocked ? Math.Max(0, hitTime - StopClearance / distance) : 1;

        int stepCount = _collision.HasObstacles
            ? (int)Math.Min(MaxSteps, Math.Ceiling(distance * movementFraction / StepSize))
            : 1;

        for (int i = 1; i <= stepCount; i++)
        {
            Vector2 next = Interpolate(start, target, movementFraction * i / stepCount);
            MovementStopReason stopReason = AdvanceStep(ref position, next);

            if (stopReason == MovementStopReason.None)
                continue;

            if (isBlocked && Distance(position, Interpolate(start, target, hitTime)) <=
                HitToleranceMultiplier * StopClearance)
                return MovementStopReason.Obstacle;

            return stopReason;
        }

        return isBlocked ? MovementStopReason.Obstacle : MovementStopReason.None;
    }

    private void ApplyTangentialMotion(ref Vector2 position, Vector2 target)
    {
        Vector2 pivot = GetLastPivot(_movementContacts);
        double availableLength = Math.Max(0, _maxLength - GetLengthToLastPivot(_movementContacts));
        double distance = Distance(pivot, target);

        if (availableLength <= PositionTolerance || distance <= availableLength)
            return;

        Vector2 projectedTarget = Interpolate(pivot, target, (availableLength - PositionTolerance) / distance);

        // Check the direct move to the projection against the original contact history.
        (_lengthLimitContacts, _movementContacts) = (_movementContacts, _lengthLimitContacts);
        _movementContacts.Clear();
        _movementContacts.AddRange(_committedContacts);

        Vector2 tangentialPosition = Tip;

        if (AdvanceTowardsTarget(ref tangentialPosition, projectedTarget) == MovementStopReason.None)
            position = tangentialPosition;
        else
            (_lengthLimitContacts, _movementContacts) = (_movementContacts, _lengthLimitContacts);
    }

    private MovementStopReason AdvanceStep(ref Vector2 position, Vector2 target)
    {
        const int LimitIterations = 24;
        const double MidpointFactor = 0.5;

        MovementStopReason stopReason = EvaluateCandidatePath(position, target);

        if (stopReason == MovementStopReason.None)
        {
            AcceptCandidate(ref position, target);

            return MovementStopReason.None;
        }

        // Find the furthest reachable point without changing the accepted contacts.
        double reachableFraction = 0;
        double blockedFraction = 1;

        double distance = Distance(position, target);

        for (int i = 0; i < LimitIterations &&
             (blockedFraction - reachableFraction) * distance > PositionTolerance; i++)
        {
            double middleFraction = (reachableFraction + blockedFraction) * MidpointFactor;
            Vector2 candidatePosition = Interpolate(position, target, middleFraction);
            MovementStopReason candidateStop = EvaluateCandidatePath(position, candidatePosition);

            if (candidateStop == MovementStopReason.None)
            {
                reachableFraction = middleFraction;

                continue;
            }

            blockedFraction = middleFraction;
            stopReason = candidateStop;
        }

        if (reachableFraction > 0)
        {
            Vector2 safePosition = Interpolate(position, target, reachableFraction);

            if (EvaluateCandidatePath(position, safePosition) == MovementStopReason.None)
            {
                AcceptCandidate(ref position, safePosition);
            }
        }

        return stopReason;
    }

    private MovementStopReason EvaluateCandidatePath(Vector2 startPosition, Vector2 targetPosition)
    {
        const int MaxContactEvents = 256;

        _candidateContacts.Clear();
        _candidateContacts.AddRange(_movementContacts);

        if (startPosition.Equals(targetPosition))
            return MovementStopReason.None;

        for (int i = 0; i < MaxContactEvents; i++)
        {
            Vector2 pivot = GetLastPivot(_candidateContacts);
            double unwrapTime = GetUnwrapTime(pivot, startPosition, targetPosition);
            bool hasWrap = _collision.TryFindWrap(pivot, startPosition, targetPosition,
                out Vector2 bendPoint, out double wrapTime, out int wrapSide);

            if (unwrapTime <= 1 && unwrapTime <= wrapTime)
            {
                Vector2 tipAtUnwrap = Interpolate(startPosition, targetPosition, unwrapTime);
                Vector2 previousPivot = GetPreviousPivot();

                if (HasBlock(previousPivot, tipAtUnwrap))
                {
                    return MovementStopReason.Unresolved;
                }

                _candidateContacts.RemoveAt(_candidateContacts.Count - 1);
                startPosition = tipAtUnwrap;

                continue;
            }

            if (hasWrap == false)
            {
                if (HasBlock(pivot, targetPosition))
                {
                    return MovementStopReason.Unresolved;
                }

                return GetLengthToLastPivot(_candidateContacts) + Distance(pivot, targetPosition) <= _maxLength
                    ? MovementStopReason.None
                    : MovementStopReason.Length;
            }

            Vector2 tipAtWrap = Interpolate(startPosition, targetPosition, wrapTime);

            if (HasBlock(pivot, bendPoint) || HasBlock(bendPoint, tipAtWrap))
                return MovementStopReason.Unresolved;

            _candidateContacts.Add(new RopeContact(bendPoint, wrapSide,
                GetLengthToLastPivot(_candidateContacts) + Distance(pivot, bendPoint)));
            startPosition = tipAtWrap;
        }

        return MovementStopReason.Unresolved;
    }

    private double GetUnwrapTime(Vector2 pivot, Vector2 startPosition, Vector2 targetPosition)
    {
        if (_candidateContacts.Count == 0)
            return double.PositiveInfinity;

        RopeContact contact = _candidateContacts[^1];
        Vector2 previousPivot = GetPreviousPivot();
        Vector2 incomingSegment = pivot - previousPivot;

        double startCross = contact.Side * Cross(incomingSegment, startPosition - pivot);
        double endCross = contact.Side * Cross(incomingSegment, targetPosition - pivot);
        double crossTolerance = PositionTolerance * Distance(pivot, previousPivot);

        if (endCross >= -crossTolerance)
            return double.PositiveInfinity;

        double unwrapTime = startCross <= 0 ? 0 : startCross / (startCross - endCross);
        Vector2 tipAtUnwrap = Interpolate(startPosition, targetPosition, unwrapTime);

        return Dot(incomingSegment, tipAtUnwrap - pivot) >= -crossTolerance
            ? unwrapTime
            : double.PositiveInfinity;
    }

    private Vector2 GetPreviousPivot()
        => _candidateContacts.Count > 1 ? _candidateContacts[^2].Point : _origin;

    private bool HasBlock(Vector2 start, Vector2 end)
        => _collision.FirstBlock(start, end) <= 1;

    private void AcceptCandidate(ref Vector2 position, Vector2 target)
    {
        (_movementContacts, _candidateContacts) = (_candidateContacts, _movementContacts);
        position = target;
    }

    private Vector2 GetLastPivot(List<RopeContact> contacts)
        => contacts.Count == 0 ? _origin : contacts[^1].Point;

    private double GetLengthToLastPivot(List<RopeContact> contacts)
        => contacts.Count == 0 ? 0 : contacts[^1].PrefixLength;

    private enum MovementStopReason
    {
        None = 0,
        Obstacle,
        Length,
        Unresolved
    }
}
