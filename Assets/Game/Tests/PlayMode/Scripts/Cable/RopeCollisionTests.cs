using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Tilemaps;

public sealed class RopeCollisionTests
{
    private const int Ground = 30;
    private readonly List<Object> _created = new();

    [TearDown]
    public void TearDown()
    {
        for (int i = _created.Count - 1; i >= 0; i--)
            Object.DestroyImmediate(_created[i]);

        _created.Clear();
    }

    [Test]
    public void SweptTipStopsAtNearestStaticWallAfterIgnoringOtherHits()
    {
        Box(new Vector2(-2, 0), new Vector2(0.02f, 3)).isTrigger = true;
        Box(new Vector2(-1, 0), new Vector2(0.02f, 3))
            .gameObject.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Dynamic;
        Box(new Vector2(-0.5f, 0), new Vector2(0.02f, 3))
            .gameObject.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
        Box(new Vector2(-0.25f, 0), new Vector2(0.02f, 3)).gameObject.layer = 0;
        Box(Vector2.zero, new Vector2(0.02f, 3));
        Box(new Vector2(1, 0), new Vector2(0.02f, 3));

        ICablePath path = Create(new Vector2(-3, 0));
        CableMove preview = path.Evaluate(new Vector2(100, 0), false);
        CableMove applied = path.Evaluate(new Vector2(100, 0), true);

        Assert.That(applied.Position, Is.EqualTo(preview.Position));
        Assert.That(applied.Position.x, Is.EqualTo(-0.07f).Within(0.001f));
        Assert.That(applied.HitObstacle, Is.True);
        Assert.That(applied.LengthLimited, Is.False);
        Assert.That(path.Evaluate(new Vector2(0.2f, 0), false).HitObstacle, Is.True);
        Assert.That(path.Evaluate(new Vector2(-0.2f, 0), false).HitObstacle, Is.False);
    }

    [TestCase(1f, false)]
    [TestCase(2.93f, true)]
    [TestCase(4f, true)]
    public void FirstLimitWinsAndWallWinsTie(float maxLength, bool obstacle)
    {
        Box(Vector2.zero, new Vector2(0.02f, 3));
        ICablePath path = Create(new Vector2(-3, 0), maxLength);
        CableMove stop = path.Evaluate(new Vector2(10, 0), true);
        Assert.That(stop.HitObstacle, Is.EqualTo(obstacle));
        Assert.That(stop.LengthLimited, Is.EqualTo(!obstacle));
        Assert.That(path.Length, Is.LessThanOrEqualTo(maxLength + 0.001f));
    }

    [Test]
    public void ResetRefreshesNearbyWallsBetweenCableUses()
    {
        BoxCollider2D wall = Box(Vector2.right, Vector2.one);
        ICablePath path = Create(Vector2.zero, 2f);

        Assert.That(path.Evaluate(Vector2.right, false).HitObstacle, Is.True);

        wall.enabled = false;
        path.Reset(Vector2.zero);
        Assert.That(path.Evaluate(Vector2.right, false).HitObstacle, Is.False);

        wall.enabled = true;
        Physics2D.SyncTransforms();
        path.Reset(Vector2.zero);
        Assert.That(path.Evaluate(Vector2.right, false).HitObstacle, Is.True);
    }

    [Test]
    public void NarrowGapCannotPassCable()
    {
        Box(new Vector2(0, 0.55f), Vector2.one);
        Box(new Vector2(0, -0.55f), Vector2.one);
        ICablePath path = Create(new Vector2(-2, 0));
        Assert.That(path.Evaluate(new Vector2(2, 0), true).HitObstacle, Is.True);
        Assert.That(path.Tip.x, Is.LessThan(-0.5f));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void TransformedRoundObstacleHasClearSupportingSegments(bool capsule)
    {
        GameObject obstacle = NewObject("Round obstacle", Vector2.zero);
        obstacle.transform.rotation = Quaternion.Euler(0, 0, 35);
        obstacle.transform.localScale = new Vector3(0.8f, 1.3f, 1f);
        obstacle.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
        Collider2D collider;

        if (capsule)
        {
            CapsuleCollider2D shape = obstacle.AddComponent<CapsuleCollider2D>();
            shape.size = new Vector2(1.1f, 2f);
            collider = shape;
        }
        else
        {
            CircleCollider2D shape = obstacle.AddComponent<CircleCollider2D>();
            shape.radius = 0.85f;
            collider = shape;
        }

        collider.offset = new Vector2(0.15f, -0.1f);

        ICablePath path = Create(new Vector2(-3, 0));
        Move(path, new Vector2(-2.5f, 2.5f));
        Move(path, new Vector2(2.5f, 2.5f));
        Move(path, new Vector2(3, 0));

        Assert.That(path.Points.Count, Is.GreaterThan(4));
        AssertClear(path, collider);
    }

    [Test]
    public void ConcavePolygonAndSecondObstacleRetainContactOrder()
    {
        PolygonCollider2D concave = NewObject("Concave L", Vector2.zero).AddComponent<PolygonCollider2D>();
        concave.points = new[]
        {
            new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 0), Vector2.zero,
            new Vector2(0, 1), new Vector2(-1, 1)
        };
        BoxCollider2D next = Box(new Vector2(2.5f, 0), new Vector2(1, 2));
        ICablePath path = Create(new Vector2(-3, 0));
        Move(path, new Vector2(-2, 2));
        Move(path, new Vector2(4, 2));
        Move(path, new Vector2(4, -2));

        Assert.That(path.Points.Count, Is.GreaterThan(4));
        Assert.That(path.Points[1].x, Is.LessThan(0));
        Assert.That(path.LastPivot.x, Is.GreaterThan(2));
        AssertClear(path, concave);
        AssertClear(path, next);
    }

    [Test]
    public void LengthLimitedAroundLastBendStillAllowsInwardMotion()
    {
        Box(Vector2.zero, new Vector2(2, 2));
        ICablePath path = Create(new Vector2(-3, 0), 7f);
        Move(path, new Vector2(-2, 2));
        Move(path, new Vector2(2, 2));

        CableMove stop = path.Evaluate(new Vector2(5, 2), true);
        Assert.That(stop.LengthLimited, Is.True);
        Assert.That(stop.HitObstacle, Is.False);
        Assert.That(path.LastPivot, Is.Not.EqualTo(path.Points[0]));
        Assert.That(Vector2.Distance(path.LastPivot, path.Tip), Is.EqualTo(path.FreeRadius).Within(0.001f));

        Vector2 inward = Vector2.Lerp(path.LastPivot, path.Tip, 0.5f);
        Move(path, inward);
        Assert.That(path.RemainingLength, Is.GreaterThan(0.1f));
    }

    [Test]
    public void IndependentWallSharingBodyWithCompositeStillBlocksCable()
    {
        GameObject ground = NewObject("Mixed ground", Vector2.zero);
        ground.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
        CompositeCollider2D composite = ground.AddComponent<CompositeCollider2D>();

        AddCompositeBox(ground, new Vector2(4f, 0f), Vector2.one);
        composite.GenerateGeometry();

        BoxCollider2D wall = Box(new Vector2(2f, 0f), Vector2.one);
        wall.transform.SetParent(ground.transform, false);
        wall.compositeOperation = Collider2D.CompositeOperation.None;

        ICablePath path = Create(Vector2.zero);
        CableMove stop = path.Evaluate(Vector2.right * 5f, true);

        Assert.That(wall.attachedRigidbody, Is.SameAs(composite.attachedRigidbody));
        Assert.That(stop.HitObstacle, Is.True);
        Assert.That(stop.Position.x, Is.EqualTo(1.44f).Within(0.001f));

        wall.enabled = false;
        path.Reset(Vector2.zero);
        CableMove compositeStop = path.Evaluate(Vector2.right * 5f, true);

        Assert.That(compositeStop.HitObstacle, Is.True);
        Assert.That(compositeStop.Position.x, Is.EqualTo(3.44f).Within(0.001f));
    }

    [Test]
    public void CompositeTilemapIgnoresSeamsAcrossAdjacentTiles()
    {
        GameObject grid = NewObject("Grid", Vector2.zero);
        grid.AddComponent<Grid>();
        GameObject mapObject = NewObject("Map", Vector2.zero);
        mapObject.transform.SetParent(grid.transform, false);
        Tilemap map = mapObject.AddComponent<Tilemap>();
        mapObject.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
        TilemapCollider2D source = mapObject.AddComponent<TilemapCollider2D>();
        CompositeCollider2D composite = mapObject.AddComponent<CompositeCollider2D>();
        composite.geometryType = CompositeCollider2D.GeometryType.Outlines;
        source.compositeOperation = Collider2D.CompositeOperation.Merge;

        Tile tile = ScriptableObject.CreateInstance<Tile>();
        _created.Add(tile);
        tile.colliderType = Tile.ColliderType.Grid;

        for (int x = 0; x < 5; x++)
            map.SetTile(new Vector3Int(x, 0, 0), tile);

        source.ProcessTilemapChanges();
        composite.GenerateGeometry();
        Assert.That(composite.pathCount, Is.GreaterThan(0));

        ICablePath path = Create(new Vector2(-2, 0.5f));
        Move(path, new Vector2(-1, 2));

        for (int x = 0; x <= 5; x++)
        {
            Move(path, new Vector2(x, 2));
            Assert.That(path.Points.Count, Is.LessThanOrEqualTo(5));
            Assert.That(path.LastPivot.x, Is.LessThanOrEqualTo(0.001f));
        }

        Move(path, new Vector2(6, 0.5f));
        Assert.That(path.LastPivot.x, Is.GreaterThan(4.9f));
        Assert.That(path.Points.Count, Is.LessThanOrEqualTo(16));
        AssertClear(path, composite);
    }

    [TestCase(CompositeCollider2D.GeometryType.Outlines)]
    [TestCase(CompositeCollider2D.GeometryType.Polygons)]
    public void CompositeHoleRemainsOpenAndBoundaryStopsTheTip(CompositeCollider2D.GeometryType geometry)
    {
        GameObject ring = NewObject("Composite ring", new Vector2(4, 6));
        ring.transform.rotation = Quaternion.Euler(0, 0, 30);
        ring.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Static;
        CompositeCollider2D composite = ring.AddComponent<CompositeCollider2D>();
        composite.geometryType = geometry;
        AddCompositeBox(ring, new Vector2(0, -1.5f), new Vector2(4, 1));
        AddCompositeBox(ring, new Vector2(0, 1.5f), new Vector2(4, 1));
        AddCompositeBox(ring, new Vector2(-1.5f, 0), new Vector2(1, 2.2f));
        AddCompositeBox(ring, new Vector2(1.5f, 0), new Vector2(1, 2.2f));
        composite.GenerateGeometry();

        ICablePath path = Create(ring.transform.position);
        Move(path, ring.transform.TransformPoint(new Vector2(0.5f, 0.5f)));
        CableMove blocked = path.Evaluate(ring.transform.TransformPoint(new Vector2(0.5f, 3)), true);
        Assert.That(blocked.HitObstacle, Is.True);
        Assert.That(ring.transform.InverseTransformPoint(blocked.Position).y, Is.EqualTo(0.94f).Within(0.02f));
    }

    private void AddCompositeBox(GameObject ground, Vector2 localPosition, Vector2 size)
    {
        BoxCollider2D box = Box(Vector2.zero, size);

        box.transform.SetParent(ground.transform, false);
        box.transform.localPosition = localPosition;
        box.compositeOperation = Collider2D.CompositeOperation.Merge;
    }

    private BoxCollider2D Box(Vector2 center, Vector2 size)
    {
        BoxCollider2D collider = NewObject("Test wall", center).AddComponent<BoxCollider2D>();
        collider.size = size;
        return collider;
    }

    private GameObject NewObject(string name, Vector2 position)
    {
        GameObject instance = new GameObject(name) { layer = Ground };
        instance.transform.position = position;
        _created.Add(instance);
        return instance;
    }

    private static ICablePath Create(Vector2 origin, float maxLength = 30f)
    {
        Physics2D.SyncTransforms();
        ICablePath path = new RopePathFactory().Create(maxLength, 0.05f, 0.01f, 1 << Ground);
        path.Reset(origin);
        return path;
    }

    private static void Move(ICablePath path, Vector2 target)
    {
        CableMove move = path.Evaluate(target, true);
        Assert.That(move.HitObstacle, Is.False, target.ToString());
        Assert.That(move.LengthLimited, Is.False, target.ToString());
        Assert.That(Vector2.Distance(move.Position, target), Is.LessThan(0.001f), target.ToString());
    }

    private static void AssertClear(ICablePath path, Collider2D collider)
    {
        for (int i = 1; i < path.Points.Count; i++)
        {
            Vector2 from = path.Points[i - 1];
            Vector2 to = path.Points[i];
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, to) / 0.025f));

            for (int sample = 0; sample <= steps; sample++)
            {
                Vector2 point = Vector2.Lerp(from, to, sample / (float)steps);
                Assert.That(Vector2.Distance(point, collider.ClosestPoint(point)),
                    Is.GreaterThanOrEqualTo(0.049f), point.ToString());
            }
        }
    }
}
