using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(100)]
[RequireComponent(typeof(LineRenderer))]
public sealed class Rope : MonoBehaviour
{
    private const float PositionToleranceSquared = 0.000001f;
    private const float BendSpacingSquared = 0.00000001f;
    private const float MinimumCastDistance = 0.00001f;
    private const float MinimumVisibleLength = 0.001f;
    private const float RetractedTipTolerance = 0.001f;

    [SerializeField] private Transform _ropeNodePrefab;

    [SerializeField] private Transform _startAnchor;
    [SerializeField] private CableEnd _cableEnd;

    [SerializeField, Min(0.01f)] private float _ropeLength = 13f;

    [SerializeField] private LayerMask _obstacleLayers;

    [SerializeField, Min(0.01f)] private float _radius = 0.05f;

    [SerializeField, Min(0.1f)] private float _reelSpeed = 16f;
    [SerializeField, Min(0.1f)] private float _tighteningSpeed = 18f;

    private readonly List<Vector2> _path = new();
    private readonly RaycastHit2D[] _obstacleHits = new RaycastHit2D[1];
    private ContactFilter2D _obstacleFilter;
    private LineRenderer _lineRenderer;
    private Vector2 _tip;
    private Transform _attachment;
    private Rigidbody2D _carrier;
    private bool _isPickingUp;

    public bool IsAttached => _attachment != null;

    private Vector2 LastPathPoint => _path[_path.Count - 1];

    private void Awake()
    {
        _lineRenderer = GetComponent<LineRenderer>();

        _lineRenderer.useWorldSpace = true;

        _lineRenderer.startWidth = _radius * 2f;
        _lineRenderer.endWidth = _radius * 2f;

        _lineRenderer.numCornerVertices = 3;
        _lineRenderer.numCapVertices = 3;
        _lineRenderer.positionCount = 0;

        _obstacleFilter = new ContactFilter2D { useTriggers = false };

        _obstacleFilter.SetLayerMask(_obstacleLayers);

        _tip = _startAnchor.position;

        _path.Add(_tip);
        FollowAttachment();
        UpdateView();
    }

    private void FixedUpdate()
    {
        //_path[0] = _startAnchor.position;

        //if (IsAttached && _carrier != null)
        FollowAttachment();
        //else if ((IsAttached == false || _carrier == null) && _cableEnd.IsTransferring == false)
        //    Retract(_reelSpeed * Time.fixedDeltaTime);
        //else
        //{
        //    return;
        //}

        UpdateView();
    }

    public bool TryAttach(Transform attachment, Rigidbody2D carrier)
    {
        if (isActiveAndEnabled == false || attachment == null || carrier == null || IsAttached ||
            _path.Count != 1 || Vector2.Distance(_path[0], _tip) > RetractedTipTolerance || IsBlocked(_tip, attachment.position))
            return false;

        _attachment = attachment;
        _carrier = carrier;
        _isPickingUp = true;

        return true;
    }

    public void Release()
    {
        _attachment = null;
        _carrier = null;
    }

    private void FollowAttachment()
    {
        Vector2 attachmentPosition = _cableEnd.transform.position;

        Vector2 desiredTip = attachmentPosition;
        //Vector2 desiredTip = _isPickingUp
        //    ? Vector2.MoveTowards(_tip, attachmentPosition, _reelSpeed * Time.fixedDeltaTime)
        //    : attachmentPosition;

        MoveTipToward(desiredTip);

        _isPickingUp = false;
        //ConstrainCarrier(attachmentPosition);
    }

    private void MoveTipToward(Vector2 desiredTip)
    {
        Vector2 initialTip = _tip;

        int stepCount = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(initialTip, desiredTip) / (_radius * 0.5f)));
        
        for (int index = 1; index <= stepCount; index++)
        {
            Vector2 nextTip = Vector2.Lerp(initialTip, desiredTip, index / (float)stepCount);

            if (TryMoveTip(nextTip, _tighteningSpeed * Time.fixedDeltaTime / stepCount) == false)
                break;
        }
    }

    private void ConstrainCarrier(Vector2 attachmentPosition)
    {
        Vector2 correction = _tip - attachmentPosition;

        if (correction.sqrMagnitude > PositionToleranceSquared)
        {
            _carrier.position += correction;
            Vector2 outwardDirection = -correction.normalized;
            float outwardSpeed = Vector2.Dot(_carrier.linearVelocity, outwardDirection);

            if (outwardSpeed > 0f)
                _carrier.linearVelocity -= outwardDirection * outwardSpeed;
        }
    }

    private bool TryMoveTip(Vector2 nextTip, float tighteningDistance)
    {
        if (IsBlocked(_tip, nextTip))
            return false;

        Vector2 lastBend = LastPathPoint;

        if (IsBlocked(lastBend, nextTip) && (lastBend - _tip).sqrMagnitude > BendSpacingSquared)
            _path.Add(_tip);

        int passCount = Mathf.Max(1, Mathf.CeilToInt(tighteningDistance / (_radius * 0.5f)));

        for (int pass = 0; pass < passCount && _path.Count > 1; pass++)
            TightenBends(nextTip, tighteningDistance / passCount);

        float remainingLength = Mathf.Max(0f, _ropeLength - GetLengthToLastBend());
        lastBend = LastPathPoint;
        _tip = lastBend + Vector2.ClampMagnitude(nextTip - lastBend, remainingLength);

        return (_tip - nextTip).sqrMagnitude < PositionToleranceSquared;
    }

    private void TightenBends(Vector2 nextTip, float step)
    {
        // Work back from the player so each bend sees its updated neighbour.
        for (int index = _path.Count - 1; index > 0; index--)
        {
            Vector2 previousPoint = _path[index - 1];
            Vector2 bendPoint = _path[index];

            Vector2 nextPoint = index + 1 < _path.Count ? _path[index + 1] : nextTip;
            Vector2 chord = nextPoint - previousPoint;

            float projection = chord.sqrMagnitude > PositionToleranceSquared
                ? Mathf.Clamp01(Vector2.Dot(bendPoint - previousPoint, chord) / chord.sqrMagnitude) : 0f;

            Vector2 pointOnChord = previousPoint + chord * projection;
            Vector2 pulledBend = Vector2.MoveTowards(bendPoint, pointOnChord, step);

            if (IsBlocked(bendPoint, pulledBend) == false &&
                IsBlocked(previousPoint, pulledBend) == false &&
                IsBlocked(pulledBend, nextPoint) == false)
            {
                if (pulledBend == pointOnChord && IsBlocked(previousPoint, nextPoint) == false)
                    _path.RemoveAt(index);
                else
                    _path[index] = pulledBend;

                continue;
            }

            // At an obstacle, try sliding along either existing segment.
            Vector2 bendTowardPrevious = Vector2.MoveTowards(bendPoint, previousPoint, step);
            Vector2 bendTowardNext = Vector2.MoveTowards(bendPoint, nextPoint, step);

            bool canSlideTowardPrevious = IsBlocked(bendTowardPrevious, nextPoint) == false;
            bool canSlideTowardNext = IsBlocked(previousPoint, bendTowardNext) == false;

            if (canSlideTowardPrevious == false && canSlideTowardNext == false)
                continue;

            bool preferPrevious = canSlideTowardPrevious &&
                (!canSlideTowardNext ||
                 GetLengthThroughBend(previousPoint, bendTowardPrevious, nextPoint) <=
                 GetLengthThroughBend(previousPoint, bendTowardNext, nextPoint));
            Vector2 newBend = preferPrevious ? bendTowardPrevious : bendTowardNext;

            if (newBend == previousPoint || newBend == nextPoint)
                _path.RemoveAt(index);
            else
                _path[index] = newBend;
        }
    }

    private static float GetLengthThroughBend(Vector2 previousPoint, Vector2 bendPoint, Vector2 nextPoint) =>
        Vector2.Distance(previousPoint, bendPoint) + Vector2.Distance(bendPoint, nextPoint);

    private float GetLengthToLastBend()
    {
        float length = 0f;

        for (int index = 1; index < _path.Count; index++)
            length += Vector2.Distance(_path[index - 1], _path[index]);

        return length;
    }

    private bool IsBlocked(Vector2 segmentStart, Vector2 segmentEnd)
    {
        Vector2 delta = segmentEnd - segmentStart;
        float distance = delta.magnitude;

        return distance > MinimumCastDistance &&
            Physics2D.CircleCast(segmentStart, _radius, delta / distance, _obstacleFilter, _obstacleHits, distance) > 0;
    }

    private void Retract(float distance)
    {
        while (_path.Count > 0)
        {
            int lastPointIndex = _path.Count - 1;
            float segmentLength = Vector2.Distance(_tip, _path[lastPointIndex]);

            _tip = Vector2.MoveTowards(_tip, _path[lastPointIndex], distance);

            if (distance < segmentLength || lastPointIndex == 0)
                break;

            distance -= segmentLength;

            _path.RemoveAt(lastPointIndex);
        }
    }

    private Vector3 ToWorldPosition(Vector2 point)
        => new(point.x, point.y, _startAnchor.position.z);

    private void UpdateView()
    {
        _cableEnd.transform.position = ToWorldPosition(_tip);

        float length = GetLengthToLastBend() + Vector2.Distance(LastPathPoint, _tip);
        bool showRope = length > MinimumVisibleLength;

        UpdateLine(showRope);
    }

    private void UpdateLine(bool showRope)
    {
        _lineRenderer.positionCount = showRope ? _path.Count + 1 : 0;

        if (showRope == false)
            return;

        for (int index = 0; index < _path.Count; index++)
            _lineRenderer.SetPosition(index, ToWorldPosition(_path[index]));

        _lineRenderer.SetPosition(_path.Count, ToWorldPosition(_tip));
    }
}
