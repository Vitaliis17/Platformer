using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(100)]
[RequireComponent(typeof(LineRenderer))]
public sealed class Rope : MonoBehaviour
{
    [SerializeField] private Transform _ropeNodePrefab;
    [SerializeField] private Transform _startAnchor;
    [SerializeField] private Transform _endObject;
    [SerializeField, Min(1)] private int _linkCount = 13;
    [SerializeField, Min(0.01f)] private float _ropeLength = 12.89f;
    [SerializeField] private LayerMask _obstacleLayers;
    [SerializeField, Min(0.01f)] private float _radius = 0.05f;
    [SerializeField, Min(0.1f)] private float _reelSpeed = 8f;

    // Static socket, followed by bends in the order the player made them.
    private readonly List<Vector2> _path = new();
    private readonly RaycastHit2D[] _hit = new RaycastHit2D[1];
    private ContactFilter2D _ground;
    private Transform[] _nodes;
    private LineRenderer _line;
    private Vector2 _tip;
    private Transform _attachment;
    private Rigidbody2D _carrier;
    private bool _pickingUp;
    public bool IsAttached => _attachment != null;

    private void Awake()
    {
        if (!_startAnchor) _startAnchor = transform;
        _line = GetComponent<LineRenderer>();
        _line.useWorldSpace = true;
        _line.startWidth = _line.endWidth = _radius * 2f;
        _line.numCornerVertices = 3;
        _line.numCapVertices = 3;
        _line.positionCount = 0;
        _ground = new ContactFilter2D { useTriggers = false };
        _ground.SetLayerMask(_obstacleLayers);
        _tip = _startAnchor.position;
        _path.Add(_tip);
        _nodes = new Transform[Mathf.Max(1, _linkCount)];
        if (_ropeNodePrefab)
        {
            for (int i = 0; i < _nodes.Length; i++)
            {
                _nodes[i] = Instantiate(_ropeNodePrefab, transform);
                _nodes[i].gameObject.SetActive(false);
            }
        }
        Draw();
    }

    public bool TryAttach(Transform attachment, Rigidbody2D carrier)
    {
        if (!isActiveAndEnabled || !attachment || !carrier || IsAttached ||
            _path.Count != 1 || Vector2.Distance(_path[0], _tip) > 0.001f ||
            Blocked(_tip, attachment.position))
            return false;

        _attachment = attachment;
        _carrier = carrier;
        _pickingUp = true;
        return true;
    }

    public void Release()
    {
        _attachment = null;
        _carrier = null;
    }

    private void FixedUpdate()
    {
        _path[0] = _startAnchor.position;
        if (!IsAttached || !_carrier)
        {
            Retract(_reelSpeed * Time.fixedDeltaTime);
            Draw();
            return;
        }

        Vector2 target = _attachment.position;
        Vector2 desired = _pickingUp
            ? Vector2.MoveTowards(_tip, target, _reelSpeed * Time.fixedDeltaTime)
            : target;
        // Sample the actual hand movement. Each local path edit sweeps less
        // than a cable radius, including during a fast jump around a ledge.
        Vector2 origin = _tip;
        int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(origin, desired) / (_radius * 0.5f)));
        for (int i = 1; i <= steps; i++)
        {
            Vector2 next = Vector2.Lerp(origin, desired, i / (float)steps);
            if (!Advance(next)) break;
        }

        if (_pickingUp && (_tip - desired).sqrMagnitude < 0.000001f && desired != target)
        {
            Draw();
            return;
        }
        _pickingUp = false;
        Vector2 correction = _tip - target;
        if (correction.sqrMagnitude > 0.000001f)
        {
            _carrier.position += correction;
            Vector2 outward = -correction.normalized;
            float speed = Vector2.Dot(_carrier.linearVelocity, outward);
            if (speed > 0f) _carrier.linearVelocity -= outward * speed;
        }
        Draw();
    }

    private bool Advance(Vector2 next)
    {
        if (Blocked(_tip, next)) return false;
        Vector2 pivot = _path[_path.Count - 1];
        if (Blocked(pivot, next) && (pivot - _tip).sqrMagnitude > 0.00000001f)
            _path.Add(_tip);

        // Slide bends locally, staying on the side from which the cable arrived.
        // A clear chord alone is insufficient: it could skip an entire platform.
        float step = Mathf.Min(Vector2.Distance(next, _tip), _radius * 0.5f);
        for (int i = _path.Count - 1; i > 0; i--)
        {
            Vector2 a = _path[i - 1];
            Vector2 b = _path[i];
            Vector2 c = i + 1 < _path.Count ? _path[i + 1] : next;
            Vector2 ab = Vector2.MoveTowards(b, a, step);
            Vector2 cb = Vector2.MoveTowards(b, c, step);
            bool towardA = !Blocked(ab, c);
            bool towardC = !Blocked(a, cb);
            if (!towardA && !towardC) continue;
            Vector2 bend = towardA && (!towardC || LengthVia(a, ab, c) <= LengthVia(a, cb, c)) ? ab : cb;
            if (bend == a || bend == c) _path.RemoveAt(i);
            else _path[i] = bend;
        }

        float remaining = Mathf.Max(0f, _ropeLength - WoundLength());
        pivot = _path[_path.Count - 1];
        _tip = pivot + Vector2.ClampMagnitude(next - pivot, remaining);
        return (_tip - next).sqrMagnitude < 0.000001f;
    }

    private static float LengthVia(Vector2 a, Vector2 b, Vector2 c) =>
        Vector2.Distance(a, b) + Vector2.Distance(b, c);

    private float WoundLength()
    {
        float length = 0f;
        for (int i = 1; i < _path.Count; i++)
            length += Vector2.Distance(_path[i - 1], _path[i]);
        return length;
    }

    private bool Blocked(Vector2 from, Vector2 to)
    {
        Vector2 delta = to - from;
        float distance = delta.magnitude;
        return distance > 0.00001f &&
            Physics2D.CircleCast(from, _radius, delta / distance, _ground, _hit, distance) > 0;
    }

    private void Retract(float distance)
    {
        while (_path.Count > 0)
        {
            int last = _path.Count - 1;
            float segment = Vector2.Distance(_tip, _path[last]);
            _tip = Vector2.MoveTowards(_tip, _path[last], distance);
            if (distance < segment || last == 0) break;
            distance -= segment;
            _path.RemoveAt(last);
        }
    }

    private Vector3 World(Vector2 p) => new(p.x, p.y, _startAnchor.position.z);

    private void Draw()
    {
        if (_endObject) _endObject.position = World(_tip);
        float length = WoundLength() + Vector2.Distance(_path[_path.Count - 1], _tip);
        bool visible = length > 0.001f;
        _line.positionCount = visible ? _path.Count + 1 : 0;
        if (visible)
        {
            for (int i = 0; i < _path.Count; i++) _line.SetPosition(i, World(_path[i]));
            _line.SetPosition(_path.Count, World(_tip));
        }

        // Nodes emerge from the socket with fixed spacing measured from the tip.
        int segment = _path.Count - 1;
        Vector2 from = _tip;
        float walked = 0f;
        for (int i = 0; i < _nodes.Length; i++)
        {
            Transform node = _nodes[i];
            if (!node) continue;
            float at = i * (_ropeLength / _nodes.Length);
            bool shown = visible && at < length;
            if (node.gameObject.activeSelf != shown) node.gameObject.SetActive(shown);
            if (!shown) continue;
            while (segment > 0 && walked + Vector2.Distance(from, _path[segment]) < at)
            {
                walked += Vector2.Distance(from, _path[segment]);
                from = _path[segment--];
            }
            node.position = World(Vector2.MoveTowards(from, _path[segment], at - walked));
        }
    }
}
