using NUnit.Framework;
using UnityEngine;

public sealed class RopeLengthTests
{
    private ICablePath _path;

    [SetUp]
    public void SetUp()
    {
        _path = new RopePathFactory().Create(5f, 0.05f, 0.01f, 0);
        _path.Reset(Vector2.zero);
    }

    [Test]
    public void ResetAndZeroLengthHaveOnePoint()
    {
        _path.Evaluate(new Vector2(3, 0), true);
        Vector2 origin = new Vector2(4, 7);
        _path.Reset(origin);

        Assert.That(_path.Points, Is.EqualTo(new[] { origin }));
        Assert.That(_path.Length, Is.Zero);
        Assert.That(_path.FreeRadius, Is.EqualTo(5f));
        Assert.That(_path.LastPivot, Is.EqualTo(origin));
    }

    [Test]
    public void MovesOutwardAndInwardAndStopsAtLimit()
    {
        _path.Evaluate(new Vector2(2, 0), true);
        Assert.That(_path.Length, Is.EqualTo(2f).Within(0.001f));

        CableMove stop = _path.Evaluate(new Vector2(20, 0), true);
        Assert.That(stop.LengthLimited, Is.True);
        Assert.That(stop.HitObstacle, Is.False);
        Assert.That(_path.Length, Is.EqualTo(5f).Within(0.001f));

        _path.Evaluate(new Vector2(3, 0), true);
        Assert.That(_path.RemainingLength, Is.EqualTo(2f).Within(0.001f));
    }

    [Test]
    public void ExtremeFiniteRequestStillFindsTheLengthLimit()
    {
        CableMove move = _path.Evaluate(new Vector2(float.MaxValue, 0), true);
        Assert.That(move.LengthLimited, Is.True);
        Assert.That(move.Position.x, Is.EqualTo(5f).Within(0.001f));
    }

    [Test]
    public void TangentialRequestAtLimitKeepsTangentialDisplacement()
    {
        _path.Evaluate(new Vector2(5, 0), true);
        CableMove move = _path.Evaluate(new Vector2(5, 1), true);

        Assert.That(move.LengthLimited, Is.True);
        Assert.That(move.Position.y, Is.GreaterThan(0.95f));
        Assert.That(_path.Length, Is.EqualTo(5f).Within(0.001f));
        Assert.That(_path.Evaluate(move.Position, true).Position, Is.EqualTo(move.Position));
    }

    [Test]
    public void ZeroMaximumAndNonFiniteInputLeaveFiniteState()
    {
        ICablePath zero = new RopePathFactory().Create(0f, 0.05f, 0.01f, 0);
        zero.Reset(Vector2.one);
        Assert.That(zero.Evaluate(Vector2.zero, true).LengthLimited, Is.True);
        Assert.That(zero.Evaluate(new Vector2(float.NaN, 1), true).Position, Is.EqualTo(Vector2.one));
        Assert.That(zero.Points, Has.Count.EqualTo(1));
    }

    [Test]
    public void RetractConsumesDistanceAtConstantRateAndClampsAtOrigin()
    {
        _path.Evaluate(new Vector2(4, 0), true);
        _path.Retract(1.25f);
        Assert.That(_path.Length, Is.EqualTo(2.75f).Within(0.001f));
        _path.Retract(10f);
        Assert.That(_path.Tip, Is.EqualTo(Vector2.zero));
        Assert.That(_path.Points, Has.Count.EqualTo(1));
    }
}
