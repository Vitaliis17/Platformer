using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

public sealed class RopePathSolverTests
{
    private const int Layer = 30;
    private static readonly Vector2 Origin = new(-3f, 0f);
    private static readonly Vector2[] Loop =
    {
        new(-2.5f, 2.5f), new(2.5f, 2.5f), new(2.5f, -2.5f), new(-2.5f, -2.5f), Origin
    };

    private GameObject _obstacle;
    private ICablePath _path;

    [SetUp]
    public void SetUp()
    {
        _obstacle = new GameObject("Test rope obstacle") { layer = Layer };
        _obstacle.AddComponent<BoxCollider2D>().size = new Vector2(2, 2);
        Physics2D.SyncTransforms();
        _path = new RopePathFactory().Create(60f, 0.05f, 0.01f, 1 << Layer);
        _path.Reset(Origin);
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(_obstacle);

    [Test]
    public void PreviewPreservesTheLiveListAndHistoryUntilCommit()
    {
        Move(_path, Loop[0]);
        IReadOnlyList<Vector2> live = _path.Points;
        Vector2[] before = live.ToArray();
        float length = _path.Length;
        Vector2 pivot = _path.LastPivot;

        CableMove preview = _path.Evaluate(Loop[1], false);
        Assert.That(preview.Position, Is.EqualTo(Loop[1]));
        Assert.That(live, Is.EqualTo(before));
        Assert.That(_path.Length, Is.EqualTo(length));
        Assert.That(_path.LastPivot, Is.EqualTo(pivot));

        CableMove committed = _path.Evaluate(Loop[1], true);
        Assert.That(committed.Position, Is.EqualTo(preview.Position));
        Assert.That(committed.HitObstacle, Is.EqualTo(preview.HitObstacle));
        Assert.That(committed.LengthLimited, Is.EqualTo(preview.LengthLimited));
        Assert.That(_path.Points, Is.SameAs(live));
        Assert.That(live.Count, Is.GreaterThan(2));
        AssertStable();
    }

    [TestCase(false)]
    [TestCase(true)]
    public void ThreeLoopsRepeatContactsAndUndoOnlyInReverseOrder(bool mirror)
    {
        Vector2[] loop = Loop.Select(point => mirror ? new Vector2(point.x, -point.y) : point).ToArray();

        foreach (Vector2 point in loop)
            Move(_path, point);

        float turn = _path.Length;
        Assert.That(turn, Is.GreaterThan(8f));
        Vector2[] firstTurn = _path.Points.ToArray();

        for (int count = 0; count < 2; count++)
        {
            foreach (Vector2 point in loop)
                Move(_path, point);
        }

        Assert.That(_path.Points.Count(point => point.Equals(firstTurn[2])), Is.EqualTo(3));
        Assert.That(_path.Points[0], Is.EqualTo(_path.Tip));
        Assert.That(_path.Length, Is.GreaterThan(turn + 16f));
        AssertLengthMatchesPolyline(_path);

        for (int count = 0; count < 3; count++)
        {
            float before = _path.Length;

            for (int i = loop.Length - 2; i >= 0; i--)
                Move(_path, loop[i]);

            Move(_path, Origin);
            Assert.That(_path.Length, Is.LessThan(before - 8f));
        }

        Assert.That(_path.Points, Is.EqualTo(new[] { Origin }));
        Assert.That(_path.Length, Is.Zero);
    }

    [Test]
    public void RetractShortensTheTailAndDoesNotSkipCorners()
    {
        foreach (Vector2 point in Loop)
            Move(_path, point);

        foreach (Vector2 point in Loop)
            Move(_path, point);

        Vector2[] original = _path.Points.ToArray();
        float tail = Vector2.Distance(original[^2], original[^1]);
        float before = _path.Length;
        _path.Retract(tail + 0.01f);

        Assert.That(_path.Points.Take(original.Length - 2), Is.EqualTo(original.Take(original.Length - 2)));
        Assert.That(Vector2.Distance(_path.Tip, original[^2]), Is.EqualTo(0.01f).Within(0.001f));
        Assert.That(_path.Length, Is.EqualTo(before - tail - 0.01f).Within(0.001f));
        _path.Retract(before);
        Assert.That(_path.Points, Is.EqualTo(new[] { Origin }));
    }

    [Test]
    public void PathsAreIndependentAndMayCross()
    {
        ICablePath other = new RopePathFactory().Create(60f, 0.05f, 0.01f, 1 << Layer);
        other.Reset(new Vector2(-4, 1));
        Move(_path, new Vector2(-2, 2));
        Move(other, new Vector2(-2, -1));
        Vector2[] before = other.Points.ToArray();

        foreach (Vector2 point in Loop)
            Move(_path, point);

        _path.Reset(Origin);
        Assert.That(other.Points, Is.EqualTo(before));
        Assert.That(other.Length, Is.GreaterThan(0f));
    }

    [Test]
    public void TangentialProjectionCannotTakeAShortcutThroughAWall()
    {
        _obstacle.transform.position = new Vector2(4.6f, 1.3f);
        _obstacle.GetComponent<BoxCollider2D>().size = new Vector2(0.08f, 0.4f);
        Physics2D.SyncTransforms();
        ICablePath path = new RopePathFactory().Create(5f, 0.05f, 0.01f, 1 << Layer);
        path.Reset(Vector2.zero);
        Move(path, new Vector2(5, 0));

        CableMove move = path.Evaluate(new Vector2(6, 4), true);
        Assert.That(move.LengthLimited, Is.True);
        Assert.That(move.HitObstacle, Is.False);
        Assert.That(Vector2.Distance(move.Position, new Vector2(5, 0)), Is.LessThan(0.001f));
    }

    [Test]
    public void ACompleteSweepCatchesAnObstacleEvenWhenBothEndpointChordsAreClear()
    {
        _obstacle.transform.position = new Vector2(3, 0);
        _obstacle.GetComponent<BoxCollider2D>().size = new Vector2(0.4f, 0.4f);
        Physics2D.SyncTransforms();
        _path.Reset(Vector2.zero);
        Vector2 above = new(6, 2);
        Vector2 below = new(6, -2);

        Move(_path, above);
        Assert.That(_path.Points, Has.Count.EqualTo(2));
        Move(_path, below);
        Assert.That(_path.Points.Count, Is.GreaterThan(2));
        Assert.That(_path.Points[1].y, Is.GreaterThan(0));
        Move(_path, above);
        Assert.That(_path.Points, Has.Count.EqualTo(2));
    }

    private void AssertStable()
    {
        Vector2[] before = _path.Points.ToArray();

        for (int i = 0; i < 10; i++)
            _path.Evaluate(_path.Tip, true);

        Assert.That(_path.Points, Is.EqualTo(before));
    }

    private static void Move(ICablePath path, Vector2 target)
    {
        CableMove move = path.Evaluate(target, true);
        Assert.That(move.HitObstacle, Is.False, target.ToString());
        Assert.That(move.LengthLimited, Is.False, target.ToString());
        Assert.That(Vector2.Distance(move.Position, target), Is.LessThan(0.001f), target.ToString());
    }

    private static void AssertLengthMatchesPolyline(ICablePath path)
    {
        float sum = 0f;

        for (int i = 1; i < path.Points.Count; i++)
            sum += Vector2.Distance(path.Points[i - 1], path.Points[i]);

        Assert.That(path.Length, Is.EqualTo(sum).Within(0.001f));
    }
}
