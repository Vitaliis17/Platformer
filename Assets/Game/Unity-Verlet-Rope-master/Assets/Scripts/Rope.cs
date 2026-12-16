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
