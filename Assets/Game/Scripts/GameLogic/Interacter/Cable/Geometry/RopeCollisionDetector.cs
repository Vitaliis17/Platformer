using System;
using System.Collections.Generic;
using UnityEngine;
using static RopeGeometry;

internal sealed class RopeCollisionDetector
{
    private const int CircleSides = 32;
    private const double ShapePadding = 0.0001;
    private const int LeafSize = 8;
    private static readonly Vector2[] Circle = CreateCircle();

    private readonly float _clearance;
    private readonly LayerMask _layers;
    private readonly List<Obstacle> _obstacles = new();
    private readonly List<Node> _nodes = new();
    private readonly List<Obstacle> _nearby = new();

    public RopeCollisionDetector(float radius, float surfaceOffset, LayerMask layers)
    {
        _clearance = NonNegative(radius) + NonNegative(surfaceOffset);
        _layers = layers;
    }

    public bool HasObstacles => _obstacles.Count != 0;

    public void Capture(Vector2 origin, float maxLength)
    {
        _obstacles.Clear();
        _nodes.Clear();
        _nearby.Clear();

        if (_layers.value == 0 || maxLength == 0f)
            return;

        Vector2 reach = Vector2.one * (maxLength + 0.001f);
        Area area = new Area(origin - reach, origin + reach, origin);
        PhysicsShapeGroup2D shapes = new PhysicsShapeGroup2D();
        List<Vector2> vertices = new List<Vector2>();
        List<Vector2> samples = new List<Vector2>();
        List<Vector2> hull = new List<Vector2>();

        foreach (Collider2D collider in UnityEngine.Object.FindObjectsByType<Collider2D>(FindObjectsSortMode.None))
        {
            if (!IsObstacle(collider))
                continue;

            Bounds bounds = collider.bounds;
            Vector2 padding = Vector2.one * (_clearance + 0.001f);
            Vector2 lower = (Vector2)bounds.min - padding;

            if (!area.Intersects(new Area(lower, (Vector2)bounds.max + padding, lower)))
                continue;

            shapes.Clear();
            collider.GetShapes(shapes);
            Matrix4x4 matrix = shapes.localToWorldMatrix;

            for (int index = 0; index < shapes.shapeCount; index++)
            {
                PhysicsShape2D shape = shapes.GetShape(index);
                vertices.Clear();
                shapes.GetShapeVertices(index, vertices);

                for (int vertex = 0; vertex < vertices.Count; vertex++)
                    vertices[vertex] = matrix.MultiplyPoint3x4(vertices[vertex]);

                // Edges describe a chain. Closing or filling its convex hull would seal corridors.
                float radius = (float)(shape.radius + _clearance + ShapePadding);

                if (shape.shapeType == PhysicsShapeType2D.Edges)
                {
                    for (int vertex = 1; vertex < vertices.Count; vertex++)
                        AddObstacle(vertices, vertex - 1, 2, radius, area, samples, hull);
                }
                else
                    AddObstacle(vertices, 0, vertices.Count, radius, area, samples, hull);
            }
        }

        if (_obstacles.Count > 0)
            BuildNode(0, _obstacles.Count);
    }

    private bool IsObstacle(Collider2D collider)
        => collider.enabled && !collider.isTrigger && collider.composite == null
           && collider.gameObject.scene.GetPhysicsScene2D() == Physics2D.defaultPhysicsScene
           && (_layers.value & (1 << collider.gameObject.layer)) != 0
           && (collider.attachedRigidbody == null ||
               (collider.attachedRigidbody.simulated && collider.attachedRigidbody.bodyType == RigidbodyType2D.Static));

    private void AddObstacle(List<Vector2> vertices, int start, int count, float radius, Area reachable,
        List<Vector2> samples, List<Vector2> hull)
    {
        if (count == 0)
            return;

        Vector2 min = vertices[start];
        Vector2 max = min;

        for (int index = start + 1; index < start + count; index++)
        {
            min = Vector2.Min(min, vertices[index]);
            max = Vector2.Max(max, vertices[index]);
        }

        Vector2 padding = Vector2.one * (radius * Circle[0].magnitude);

        if (!reachable.Intersects(new Area(min - padding, max + padding, min)))
            return;

        // Minkowski sum with a circumscribed polygon. Every chord stays outside the required disc.
        samples.Clear();

        for (int index = start; index < start + count; index++)
        {
            foreach (Vector2 offset in Circle)
                samples.Add(vertices[index] + radius * offset);
        }

        samples.Sort(PointOrder.Instance);
        hull.Clear();
        AddHullSide(samples, hull, 0, samples.Count, 1);
        hull.RemoveAt(hull.Count - 1);
        AddHullSide(samples, hull, samples.Count - 1, -1, -1);
        hull.RemoveAt(hull.Count - 1);

        if (hull.Count >= 3)
            _obstacles.Add(new Obstacle(hull.ToArray()));
    }

    private static void AddHullSide(List<Vector2> samples, List<Vector2> hull, int start, int end, int step)
    {
        int initialCount = hull.Count;

        for (int index = start; index != end; index += step)
        {
            Vector2 point = samples[index];

            while (hull.Count >= initialCount + 2 &&
                   Cross(hull[^1] - hull[^2], point - hull[^1]) <= 0)
                hull.RemoveAt(hull.Count - 1);

            hull.Add(point);
        }
    }

    public double FirstBlock(Vector2 start, Vector2 end)
    {
        Query(new Area(start, end, start));
        double first = double.PositiveInfinity;

        foreach (Obstacle obstacle in _nearby)
        {
            if (obstacle.TryEnter(start, end, out double time))
                first = Math.Min(first, time);
        }

        return first;
    }

    public bool FindWrap(Vector2 pivot, Vector2 from, Vector2 to, out Vector2 point, out double time, out int side)
    {
        point = default;
        time = double.PositiveInfinity;
        Vector2 oldLeg = from - pivot;
        Vector2 newLeg = to - pivot;
        double sweep = Cross(oldLeg, newLeg);
        side = Math.Sign(sweep);
        double oldLength = Distance(from, pivot);
        double newLength = Distance(to, pivot);

        if (Math.Abs(sweep) <= PositionTolerance * Math.Max(oldLength, newLength))
            return false;

        Query(new Area(pivot, from, to));
        Vector2 motion = to - from;
        double furthest = 0;

        foreach (Obstacle obstacle in _nearby)
        {
            Vector2[] vertices = obstacle.Vertices;

            for (int index = 0; index < vertices.Length; index++)
            {
                Vector2 candidate = vertices[index];
                Vector2 ray = candidate - pivot;
                double rayLength = Distance(candidate, pivot);

                if (rayLength <= PositionTolerance)
                    continue;

                double denominator = Cross(ray, motion);

                if (side * denominator <= 0)
                    continue;

                double hitTime = -Cross(ray, oldLeg) / denominator;

                if (hitTime >= 1 || hitTime > time + 1e-9 || Cross(ray, oldLeg) * side > PositionTolerance * rayLength)
                    continue;

                double along = Dot(ray, oldLeg) + hitTime * Dot(ray, motion);

                if (along < (rayLength - PositionTolerance) * rayLength)
                    continue;

                Vector2 previous = vertices[(index + vertices.Length - 1) % vertices.Length];
                Vector2 next = vertices[(index + 1) % vertices.Length];

                // A vertex left behind by an unwrap must not immediately catch the same ray.
                if (Math.Max(side * Cross(ray, previous - candidate), side * Cross(ray, next - candidate))
                    <= PositionTolerance * rayLength)
                    continue;

                hitTime = Math.Max(0, hitTime);

                if (Math.Abs(hitTime - time) <= 1e-9 && rayLength <= furthest)
                    continue;

                time = hitTime;
                point = candidate;
                furthest = rayLength;
            }
        }

        return !double.IsPositiveInfinity(time);
    }

    private void Query(Area area)
    {
        _nearby.Clear();

        if (_nodes.Count != 0)
            QueryNode(0, area);
    }

    private void QueryNode(int index, Area area)
    {
        Node node = _nodes[index];

        if (!node.Bounds.Intersects(area))
            return;

        if (node.Count == 0)
        {
            QueryNode(index + 1, area);
            QueryNode(node.Right, area);
            return;
        }

        for (int i = node.First; i < node.First + node.Count; i++)
        {
            if (_obstacles[i].Bounds.Intersects(area))
                _nearby.Add(_obstacles[i]);
        }
    }

    private int BuildNode(int first, int count)
    {
        Area bounds = _obstacles[first].Bounds;

        for (int i = first + 1; i < first + count; i++)
            bounds = bounds.Union(_obstacles[i].Bounds);

        int index = _nodes.Count;
        _nodes.Add(new Node(bounds, first, count, 0));

        if (count <= LeafSize)
            return index;

        Vector2 size = bounds.Max - bounds.Min;
        _obstacles.Sort(first, count, size.x >= size.y ? ObstacleOrder.ByX : ObstacleOrder.ByY);
        int half = count / 2;
        BuildNode(first, half);
        int right = BuildNode(first + half, count - half);
        _nodes[index] = new Node(bounds, 0, 0, right);
        return index;
    }

    private static Vector2[] CreateCircle()
    {
        Vector2[] vertices = new Vector2[CircleSides];
        double factor = 1 / Math.Cos(Math.PI / CircleSides);

        for (int index = 0; index < vertices.Length; index++)
        {
            double angle = (index + 0.5) * 2 * Math.PI / CircleSides;
            vertices[index] = new Vector2((float)(Math.Cos(angle) * factor), (float)(Math.Sin(angle) * factor));
        }

        return vertices;
    }

    private sealed class Obstacle
    {
        public readonly Vector2[] Vertices;
        public readonly Area Bounds;
        private readonly Vector2[] _normals;

        public Obstacle(Vector2[] vertices)
        {
            Vertices = vertices;
            _normals = new Vector2[vertices.Length];
            Bounds = new Area(vertices[0], vertices[0], vertices[0]);

            for (int index = 0; index < vertices.Length; index++)
            {
                Vector2 point = vertices[index];
                Vector2 edge = vertices[(index + 1) % vertices.Length] - point;
                double length = Distance(edge, Vector2.zero);
                _normals[index] = new Vector2((float)(-edge.y / length), (float)(edge.x / length));
                Bounds = Bounds.Union(new Area(point, point, point));
            }
        }

        public bool TryEnter(Vector2 start, Vector2 end, out double enter)
        {
            enter = 0;
            double exit = 1;

            for (int index = 0; index < Vertices.Length; index++)
            {
                // Use open interiors so the solver can keep segments on supporting faces.
                double from = Dot(_normals[index], start - Vertices[index]) - PositionTolerance;
                double to = Dot(_normals[index], end - Vertices[index]) - PositionTolerance;

                if (from <= 0 && to <= 0)
                    return false;

                if (from > 0 && to > 0)
                    continue;

                double time = from / (from - to);

                if (from <= 0)
                    enter = Math.Max(enter, time);
                else
                    exit = Math.Min(exit, time);

                if (enter >= exit)
                    return false;
            }

            return true;
        }
    }

    private readonly struct Area
    {
        public readonly Vector2 Min;
        public readonly Vector2 Max;

        public Area(Vector2 a, Vector2 b, Vector2 c)
        {
            Min = Vector2.Min(a, Vector2.Min(b, c));
            Max = Vector2.Max(a, Vector2.Max(b, c));
        }

        public Area Union(Area other)
            => new(Vector2.Min(Min, other.Min), Vector2.Max(Max, other.Max), Min);

        public bool Intersects(Area other) => Min.x <= other.Max.x && Max.x >= other.Min.x
            && Min.y <= other.Max.y && Max.y >= other.Min.y;
    }

    private readonly struct Node
    {
        public readonly Area Bounds;
        public readonly int First;
        public readonly int Count;
        public readonly int Right;

        public Node(Area bounds, int first, int count, int right)
        {
            Bounds = bounds;
            First = first;
            Count = count;
            Right = right;
        }
    }

    private sealed class PointOrder : System.Collections.Generic.IComparer<Vector2>
    {
        public static readonly PointOrder Instance = new();
        public int Compare(Vector2 a, Vector2 b) => a.x == b.x ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x);
    }

    private sealed class ObstacleOrder : System.Collections.Generic.IComparer<Obstacle>
    {
        public static readonly ObstacleOrder ByX = new(true);
        public static readonly ObstacleOrder ByY = new(false);
        private readonly bool _byX;

        private ObstacleOrder(bool byX) => _byX = byX;

        public int Compare(Obstacle a, Obstacle b) => _byX
            ? (a.Bounds.Min.x + a.Bounds.Max.x).CompareTo(b.Bounds.Min.x + b.Bounds.Max.x)
            : (a.Bounds.Min.y + a.Bounds.Max.y).CompareTo(b.Bounds.Min.y + b.Bounds.Max.y);
    }
}
