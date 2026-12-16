<<<<<<< HEAD
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

public class Rope : MonoBehaviour
{
    [FormerlySerializedAs("_lastPosition")]
    [SerializeField] private Transform _startAnchor;
    [SerializeField] private Transform _endAnchor;

    [SerializeField] private bool _simulateCollisions;
    [SerializeField] private LayerMask _collisionLayers = 1 << 9;
    [SerializeField, Range(0f, 1f)] private float _surfaceFriction = 0.35f;
    private const float ContactSkin = 0.001f;
    [SerializeField] private LineRenderer LineRenderer;

    [SerializeField, Min(3)] private int _totalNodes;
    [SerializeField, Min(0.01f)] private float _width;

    [SerializeField] private Transform _ropeNodePrefab;

    private Vector3[] LinePositions;

    private List<RopeNode> _ropeNodes;

    [SerializeField, Min(0.01f)] private float NodeDistance = 0.2f;
    [SerializeField, Min(0f)] private float _dampingPerSecond = 6f;
    public float MaxLength => (_totalNodes - 1) * NodeDistance;

    ContactFilter2D ContactFilter;
    RaycastHit2D[] RaycastHitBuffer = new RaycastHit2D[10];
    private Vector3[] _collisionOrigins;
    private Vector2[] _contactNormals;

    Vector3 Gravity = new Vector2(0f, -5f);

    void Awake()
    {
        ContactFilter = new ContactFilter2D
        {
            layerMask = _collisionLayers,
            useLayerMask = true,
            useTriggers = false,
        };

        _ropeNodes = new(_totalNodes);

        // Generate some rope nodes based on properties
        Vector3 startPosition = AnchorPosition;

        Transform ropeNodeTransform;
        RopeNode node;

        for (int i = 0; i < _totalNodes; i++)
        {
            ropeNodeTransform = Instantiate(_ropeNodePrefab);
            node = ropeNodeTransform.GetComponent<RopeNode>();

            if (_endAnchor != null)
                startPosition = Vector3.Lerp(AnchorPosition, EndPosition, (float)i / (_totalNodes - 1));

            node.transform.position = startPosition;
            node.PreviousPosition = startPosition;

            _ropeNodes.Add(node);

            startPosition.y -= NodeDistance;
        }

        // for line renderer data
        LinePositions = new Vector3[_totalNodes];
        _collisionOrigins = new Vector3[_totalNodes];
        _contactNormals = new Vector2[_totalNodes];
    }


    private Vector3 AnchorPosition => _startAnchor != null ? _startAnchor.position : transform.position;

    private Vector3 EndPosition
    {
        get
        {
            Vector3 start = AnchorPosition;
            Vector3 offset = _endAnchor.position - start;
            offset.z = 0f;
            return start + Vector3.ClampMagnitude(offset, MaxLength);
        }
    }

    private int FreeNodeEnd => _endAnchor != null ? _totalNodes - 1 : _totalNodes;

    private void Update() => DrawRope();

    private void FixedUpdate()
    {
        if (_endAnchor != null)
        {
            Vector3 start = AnchorPosition;
            Vector3 end = EndPosition;
            if (Vector3.Distance(start, end) >= MaxLength - 0.0001f)
            {
                for (int i = 0; i < _totalNodes; i++)
                {
                    Vector3 position = Vector3.Lerp(start, end, (float)i / (_totalNodes - 1));
                    _ropeNodes[i].transform.position = position;
                    _ropeNodes[i].PreviousPosition = position;
                }
                return;
            }
        }

        if (_simulateCollisions)
        {
            for (int i = 1; i < FreeNodeEnd; i++)
            {
                _collisionOrigins[i] = _ropeNodes[i].transform.position;
                _contactNormals[i] = Vector2.zero;
            }
        }

        Simulate();
        if (_simulateCollisions)
            ResolveCollisions();

        // Higher iteration results in stiffer ropes and stable simulation
        for (int i = 0; i < 80; i++)
        {
            ApplyConstraint();

            // Constraints can move nodes back into the ground.
            if (_simulateCollisions && i % 2 == 1)
                ResolveCollisions();
        }

        LimitArcLength();
        if (_simulateCollisions)
        {
            ResolveCollisions();
            ApplyContactFriction();
        }
    }

    private void Simulate()
    {
        float step = Time.fixedDeltaTime;
        float drag = Mathf.Exp(-_dampingPerSecond * step);

        for (int i = 1; i < FreeNodeEnd; i++)
        {
            RopeNode node = _ropeNodes[i];
            Vector3 position = node.transform.position;
            Vector3 displacement = position - node.PreviousPosition;
            node.PreviousPosition = position;
            node.transform.position = position + displacement * drag + Gravity * (step * step);
        }
    }

    private void ResolveCollisions()
    {
        for (int i = 1; i < FreeNodeEnd; i++)
        {
            RopeNode node = _ropeNodes[i];
            Vector3 origin = _collisionOrigins[i];
            Vector2 motion = node.transform.position - origin;
            float distance = motion.magnitude;

            if (distance < 0.000001f)
                continue;

            float radius = Mathf.Abs(node.transform.lossyScale.x) * 0.5f;
            Vector2 direction = motion / distance;
            int count = Physics2D.CircleCast(origin, radius, direction, ContactFilter, RaycastHitBuffer, distance);

            float nearestDistance = float.PositiveInfinity;
            Vector2 surfaceNormal = Vector2.zero;
            for (int hitIndex = 0; hitIndex < count; hitIndex++)
            {
                RaycastHit2D hit = RaycastHitBuffer[hitIndex];
                if (Vector2.Dot(direction, hit.normal) >= -0.0001f || hit.distance >= nearestDistance)
                    continue;

                nearestDistance = hit.distance;
                surfaceNormal = hit.normal;
            }

            if (surfaceNormal != Vector2.zero)
            {
                Vector2 center = (Vector2)origin + direction * nearestDistance;
                center += surfaceNormal * ContactSkin;
                node.transform.position = new Vector3(center.x, center.y, origin.z);
                _contactNormals[i] = surfaceNormal;
            }

            _collisionOrigins[i] = node.transform.position;
        }
    }

    private void ApplyContactFriction()
    {
        for (int i = 1; i < FreeNodeEnd; i++)
        {
            Vector2 normal = _contactNormals[i];
            if (normal == Vector2.zero)
                continue;

            RopeNode node = _ropeNodes[i];
            Vector3 position = node.transform.position;
            Vector2 displacement = position - node.PreviousPosition;
            Vector2 tangent = displacement - normal * Vector2.Dot(displacement, normal);
            // Remove contact correction from the next Verlet step's velocity.
            node.PreviousPosition = position - (Vector3)(tangent * (1f - _surfaceFriction));
        }
    }

    private void ApplyConstraint()
    {
        _ropeNodes[0].transform.position = AnchorPosition;
        if (_endAnchor != null)
            _ropeNodes[_totalNodes - 1].transform.position = EndPosition;

        for (int i = 0; i < _totalNodes - 1; i++)
        {
            RopeNode node1 = this._ropeNodes[i];
            RopeNode node2 = this._ropeNodes[i + 1];

            Vector3 delta = node2.transform.position - node1.transform.position;
            float distance = delta.magnitude;
            if (distance <= NodeDistance)
                continue;

            // Slack cable cannot push the nodes apart.
            Vector3 movement = -delta * (1f - NodeDistance / distance);

            // apply correction
            if (i == 0)
            {
                node2.transform.position += movement;
                continue;
            }

            if (_endAnchor != null && i == _totalNodes - 2)
            {
                node1.transform.position -= movement;
                continue;
            }

            node1.transform.position -= movement * 0.5f;
            node2.transform.position += movement * 0.5f;
        }
    }

    private void LimitArcLength()
    {
        Vector3 start = _ropeNodes[0].transform.position;
        Vector3 end = _ropeNodes[_totalNodes - 1].transform.position;
        float arc = 0f;
        for (int i = 1; i < _totalNodes; i++)
            arc += Vector3.Distance(_ropeNodes[i - 1].transform.position, _ropeNodes[i].transform.position);

        if (arc <= MaxLength)
            return;

        // Project toward a chord no longer than the cable. For two anchors
        // the chord and the original path have identical endpoints.
        end = start + Vector3.ClampMagnitude(end - start, MaxLength);
        float chord = Vector3.Distance(start, end);
        float blend = Mathf.Clamp01((arc - MaxLength) / (arc - chord));
        for (int i = 1; i < FreeNodeEnd; i++)
        {
            RopeNode node = _ropeNodes[i];
            Vector3 current = node.transform.position;
            Vector3 straight = Vector3.Lerp(start, end, (float)i / (_totalNodes - 1));
            Vector3 corrected = Vector3.Lerp(current, straight, blend);
            node.transform.position = corrected;
            node.PreviousPosition += corrected - current;
        }
    }

    private void DrawRope()
    {
        LineRenderer.startWidth = _width;
        LineRenderer.endWidth = _width;

        for (int i = 0; i < _totalNodes; i++)
        {
            LinePositions[i] = new Vector3(_ropeNodes[i].transform.position.x, _ropeNodes[i].transform.position.y, 0);
        }

        LineRenderer.positionCount = LinePositions.Length;
        LineRenderer.SetPositions(LinePositions);
    }

}
=======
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
>>>>>>> 34bdab640b53d972c661c23567d38ff4895ca7cc
