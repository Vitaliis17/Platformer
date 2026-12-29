using System;
using System.Collections.Generic;
using UnityEngine;
using static RopeGeometry;

internal sealed class RopeCollisionDetector
{
    private static readonly Vector2[] CircleOffsets = CreateCircleOffsets();

    private readonly float _clearance;
    private readonly ContactFilter2D _obstacleFilter;
    private readonly List<Obstacle> _obstacles = new();
    private readonly List<Node> _nodes = new();
    private readonly List<Obstacle> _nearbyObstacles = new();

    public bool HasObstacles => _obstacles.Count != 0;

    public RopeCollisionDetector(float radius, float surfaceOffset, LayerMask layers)
    {
        _clearance = radius + surfaceOffset;

        _obstacleFilter = new ContactFilter2D { useTriggers = false };
        _obstacleFilter.SetLayerMask(layers);
    }

    public void Capture(Vector2 origin, float maxLength)
    {
        const double ShapePadding = 0.0001;
        const int EdgeVertexCount = 2;
        const float BoundsPadding = 0.001f;
        const float HalfExtentToSize = 2f;

        _obstacles.Clear();
        _nodes.Clear();
        _nearbyObstacles.Clear();

        if (_obstacleFilter.layerMask.value == 0 || maxLength == 0f)
            return;

        Vector2 reach = Vector2.one * (maxLength + BoundsPadding);
        Area reachable = new(origin - reach, origin + reach);
        Vector2 querySize = (reach + Vector2.one * _clearance) * HalfExtentToSize;

        List<Collider2D> colliders = new();

        if (Physics2D.OverlapBox(origin, querySize, 0f, _obstacleFilter, colliders) == 0)
            return;

        PhysicsShapeGroup2D shapes = new();
        List<Vector2> vertices = new();
        List<Vector2> samples = new();
        List<Vector2> hull = new();

        foreach (Collider2D collider in colliders)
        {
            if (IsStaticObstacle(collider) == false)
                continue;

            shapes.Clear();
            collider.GetShapes(shapes);

            Matrix4x4 matrix = shapes.localToWorldMatrix;

            for (int i = 0; i < shapes.shapeCount; i++)
            {
                PhysicsShape2D shape = shapes.GetShape(i);

                vertices.Clear();
                shapes.GetShapeVertices(i, vertices);

                for (int j = 0; j < vertices.Count; j++)
                    vertices[j] = matrix.MultiplyPoint3x4(vertices[j]);

                float radius = (float)(shape.radius + _clearance + ShapePadding);

                if (shape.shapeType != PhysicsShapeType2D.Edges)
                {
                    AddObstacle(vertices, 0, vertices.Count, radius, reachable, samples, hull);

                    continue;
                }

                // Edges describe a chain. Closing or filling its convex hull would seal corridors.
                for (int j = 1; j < vertices.Count; j++)
                    AddObstacle(vertices, j - 1, EdgeVertexCount, radius, reachable, samples, hull);
            }
        }

        if (HasObstacles)
            BuildNode(0, _obstacles.Count);
    }

    public double FirstBlock(Vector2 start, Vector2 end)
    {
        Query(new Area(start, end));

        double firstHitTime = double.PositiveInfinity;

        foreach (Obstacle obstacle in _nearbyObstacles)
        {
            if (obstacle.TryEnter(start, end, out double contactTime))
                firstHitTime = Math.Min(firstHitTime, contactTime);
        }

        return firstHitTime;
    }

    public bool TryFindWrap(Vector2 pivot, Vector2 previousTip, Vector2 nextTip,
        out Vector2 wrapPoint, out double contactTime, out int wrapSide)
    {
        const double HitTimeTolerance = 1e-9;

        wrapPoint = default;
        contactTime = double.PositiveInfinity;

        Vector2 previousSegment = previousTip - pivot;
        Vector2 nextSegment = nextTip - pivot;
        double sweep = Cross(previousSegment, nextSegment);
        wrapSide = Math.Sign(sweep);

        double previousSegmentLength = Distance(previousTip, pivot);
        double nextSegmentLength = Distance(nextTip, pivot);

        if (Math.Abs(sweep) <= PositionTolerance * Math.Max(previousSegmentLength, nextSegmentLength))
            return false;

        Query(new Area(pivot, previousTip, nextTip));

        Vector2 motion = nextTip - previousTip;
        double furthestDistance = 0;

        foreach (Obstacle obstacle in _nearbyObstacles)
        {
            Vector2[] vertices = obstacle.Vertices;

            for (int i = 0; i < vertices.Length; i++)
            {
                Vector2 candidate = vertices[i];
                Vector2 ray = candidate - pivot;
                double rayLength = Distance(candidate, pivot);

                if (rayLength <= PositionTolerance)
                    continue;

                double denominator = Cross(ray, motion);

                if (wrapSide * denominator <= 0)
                    continue;

                double hitTime = -Cross(ray, previousSegment) / denominator;

                if (hitTime >= 1 || hitTime > contactTime + HitTimeTolerance ||
                    Cross(ray, previousSegment) * wrapSide > PositionTolerance * rayLength)
                    continue;

                double projectedDistanceProduct = Dot(ray, previousSegment) + hitTime * Dot(ray, motion);

                if (projectedDistanceProduct < (rayLength - PositionTolerance) * rayLength)
                    continue;

                Vector2 previous = vertices[(i + vertices.Length - 1) % vertices.Length];
                Vector2 next = vertices[(i + 1) % vertices.Length];

                // A vertex left behind by an unwrap must not immediately catch the same ray.
                if (Math.Max(wrapSide * Cross(ray, previous - candidate), wrapSide * Cross(ray, next - candidate))
                    <= PositionTolerance * rayLength)
                    continue;

                hitTime = Math.Max(0, hitTime);

                if (Math.Abs(hitTime - contactTime) <= HitTimeTolerance && rayLength <= furthestDistance)
                    continue;

                contactTime = hitTime;
                wrapPoint = candidate;
                furthestDistance = rayLength;
            }
        }

        return double.IsPositiveInfinity(contactTime) == false;
    }

    private bool IsStaticObstacle(Collider2D collider)
    {
        Rigidbody2D body = collider.attachedRigidbody;

        return body == null || body.bodyType == RigidbodyType2D.Static;
    }

    private void AddObstacle(List<Vector2> vertices, int start, int count, float radius, Area reachable,
        List<Vector2> samples, List<Vector2> hull)
    {
        const int MinimumPolygonVertices = 3;

        if (count == 0)
            return;

        Vector2 min = vertices[start];
        Vector2 max = min;

        for (int i = start + 1; i < start + count; i++)
        {
            min = Vector2.Min(min, vertices[i]);
            max = Vector2.Max(max, vertices[i]);
        }

        Vector2 padding = Vector2.one * (radius * CircleOffsets[0].magnitude);

        if (reachable.HasIntersection(new Area(min - padding, max + padding)) == false)
            return;

        // Minkowski sum with a circumscribed polygon. Every chord stays outside the required disc.
        samples.Clear();

        for (int i = start; i < start + count; i++)
        {
            foreach (Vector2 offset in CircleOffsets)
                samples.Add(vertices[i] + radius * offset);
        }

        samples.Sort(PointOrder.Instance);

        hull.Clear();
        AddHullSide(samples, hull, 0, samples.Count, 1);
        hull.RemoveAt(hull.Count - 1);

        AddHullSide(samples, hull, samples.Count - 1, -1, -1);
        hull.RemoveAt(hull.Count - 1);

        if (hull.Count >= MinimumPolygonVertices)
            _obstacles.Add(new Obstacle(hull.ToArray()));
    }

    private void AddHullSide(List<Vector2> samples, List<Vector2> hull, int start, int end, int step)
    {
        const int PointsForDirection = 2;
        int initialCount = hull.Count;

        for (int i = start; i != end; i += step)
        {
            Vector2 point = samples[i];

            while (hull.Count >= initialCount + PointsForDirection &&
                   Cross(hull[^1] - hull[^2], point - hull[^1]) <= 0)
                hull.RemoveAt(hull.Count - 1);

            hull.Add(point);
        }
    }

    private void Query(Area area)
    {
        _nearbyObstacles.Clear();

        if (_nodes.Count != 0)
            QueryNode(0, area);
    }

    private void QueryNode(int nodeIndex, Area area)
    {
        Node node = _nodes[nodeIndex];

        if (node.Bounds.HasIntersection(area) == false)
            return;

        if (node.IsLeaf == false)
        {
            QueryNode(nodeIndex + 1, area);
            QueryNode(node.RightNodeIndex, area);

            return;
        }

        int endIndex = node.FirstObstacleIndex + node.ObstacleCount;

        for (int i = node.FirstObstacleIndex; i < endIndex; i++)
        {
            if (_obstacles[i].Bounds.HasIntersection(area))
            {
                _nearbyObstacles.Add(_obstacles[i]);
            }
        }
    }

    private int BuildNode(int firstObstacleIndex, int obstacleCount)
    {
        const int LeafSize = 8;
        const int ChildCount = 2;

        Area bounds = _obstacles[firstObstacleIndex].Bounds;

        int endIndex = firstObstacleIndex + obstacleCount;

        for (int i = firstObstacleIndex + 1; i < endIndex; i++)
            bounds = bounds.Union(_obstacles[i].Bounds);

        int nodeIndex = _nodes.Count;
        _nodes.Add(new Node(bounds, firstObstacleIndex, obstacleCount, 0));

        if (obstacleCount <= LeafSize)
            return nodeIndex;

        Vector2 size = bounds.Max - bounds.Min;
        ObstacleOrder order = size.x >= size.y ? ObstacleOrder.ByX : ObstacleOrder.ByY;

        _obstacles.Sort(firstObstacleIndex, obstacleCount, order);

        int leftObstacleCount = obstacleCount / ChildCount;

        BuildNode(firstObstacleIndex, leftObstacleCount);
        int rightNodeIndex = BuildNode(firstObstacleIndex + leftObstacleCount, obstacleCount - leftObstacleCount);

        _nodes[nodeIndex] = new Node(bounds, 0, 0, rightNodeIndex);

        return nodeIndex;
    }

    private static Vector2[] CreateCircleOffsets()
    {
        const int CircleSides = 32;
        const double HalfStep = 0.5;
        const double FullTurn = 2 * Math.PI;

        Vector2[] vertices = new Vector2[CircleSides];
        double circumscribedRadius = 1 / Math.Cos(Math.PI / CircleSides);

        for (int i = 0; i < vertices.Length; i++)
        {
            double angle = (i + HalfStep) * FullTurn / CircleSides;

            vertices[i] = new Vector2(
                (float)(Math.Cos(angle) * circumscribedRadius),
                (float)(Math.Sin(angle) * circumscribedRadius));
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
            Bounds = new Area(vertices[0], vertices[0]);

            for (int i = 0; i < vertices.Length; i++)
            {
                Vector2 point = vertices[i];
                Vector2 edge = vertices[(i + 1) % vertices.Length] - point;
                double length = Distance(edge, Vector2.zero);

                _normals[i] = new Vector2((float)(-edge.y / length), (float)(edge.x / length));
                Bounds = Bounds.Union(new Area(point, point));
            }
        }

        public bool TryEnter(Vector2 start, Vector2 end, out double entryTime)
        {
            entryTime = 0;
            double exitTime = 1;

            for (int i = 0; i < Vertices.Length; i++)
            {
                // Use open interiors so the solver can keep segments on supporting faces.
                double startDistance = Dot(_normals[i], start - Vertices[i]) - PositionTolerance;
                double endDistance = Dot(_normals[i], end - Vertices[i]) - PositionTolerance;

                if (startDistance <= 0 && endDistance <= 0)
                    return false;

                if (startDistance > 0 && endDistance > 0)
                    continue;

                double time = startDistance / (startDistance - endDistance);

                if (startDistance <= 0)
                    entryTime = Math.Max(entryTime, time);
                else
                    exitTime = Math.Min(exitTime, time);

                if (entryTime >= exitTime)
                    return false;
            }

            return true;
        }
    }

    private readonly struct Area
    {
        public readonly Vector2 Min;
        public readonly Vector2 Max;

        public Area(Vector2 start, Vector2 end)
        {
            Min = Vector2.Min(start, end);
            Max = Vector2.Max(start, end);
        }

        public Area(Vector2 pivot, Vector2 previousTip, Vector2 nextTip)
        {
            Min = Vector2.Min(pivot, Vector2.Min(previousTip, nextTip));
            Max = Vector2.Max(pivot, Vector2.Max(previousTip, nextTip));
        }

        public Area Union(Area other)
            => new(Vector2.Min(Min, other.Min), Vector2.Max(Max, other.Max));

        public bool HasIntersection(Area other)
            => Min.x <= other.Max.x && Max.x >= other.Min.x
               && Min.y <= other.Max.y && Max.y >= other.Min.y;
    }

    private readonly struct Node
    {
        public readonly Area Bounds;
        public readonly int FirstObstacleIndex;
        public readonly int ObstacleCount;
        public readonly int RightNodeIndex;

        public bool IsLeaf => ObstacleCount > 0;

        public Node(Area bounds, int firstObstacleIndex, int obstacleCount, int rightNodeIndex)
        {
            Bounds = bounds;
            FirstObstacleIndex = firstObstacleIndex;
            ObstacleCount = obstacleCount;
            RightNodeIndex = rightNodeIndex;
        }
    }

    private sealed class PointOrder : System.Collections.Generic.IComparer<Vector2>
    {
        public static readonly PointOrder Instance = new();

        public int Compare(Vector2 firstPoint, Vector2 secondPoint)
            => firstPoint.x == secondPoint.x
                ? firstPoint.y.CompareTo(secondPoint.y)
                : firstPoint.x.CompareTo(secondPoint.x);
    }

    private sealed class ObstacleOrder : System.Collections.Generic.IComparer<Obstacle>
    {
        public static readonly ObstacleOrder ByX = new(true);
        public static readonly ObstacleOrder ByY = new(false);

        private readonly bool _byX;

        private ObstacleOrder(bool byX)
            => _byX = byX;

        public int Compare(Obstacle firstObstacle, Obstacle secondObstacle)
        {
            Area firstBounds = firstObstacle.Bounds;
            Area secondBounds = secondObstacle.Bounds;

            if (_byX)
                return (firstBounds.Min.x + firstBounds.Max.x).CompareTo(secondBounds.Min.x + secondBounds.Max.x);

            return (firstBounds.Min.y + firstBounds.Max.y).CompareTo(secondBounds.Min.y + secondBounds.Max.y);
        }
    }
}
