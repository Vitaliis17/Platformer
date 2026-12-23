using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public sealed class CableMovementTests
{
    private const float Step = 0.02f;
    private const float Tolerance = 0.0001f;
    private static readonly Vector2 GravityDelta = Vector2.down * (9.81f * Step);
    private readonly CableMovementController _controller = new();

    [Test]
    public void SlackKeepsBothComponentsAndPreviewsTheOffsetMount()
    {
        Route cable = new Route { Tip = new Vector2(2f, 1f), FreeRadius = 5f };
        Vector2 drive = new Vector2(3f, 7f);

        Vector2 actual = Solve(cable, drive, Vector2.zero, GravityDelta, airborne: false);

        AssertVector(actual, drive);
        AssertVector(cable.LastTarget, cable.Tip + (drive + GravityDelta) * Step);
    }

    [Test]
    public void RemovesOutwardSpeedButKeepsInwardAndTangentialMotion()
    {
        Route cable = new Route { Tip = Vector2.right * 3f, FreeRadius = 3f };

        AssertVector(Solve(cable, Vector2.right * 5f), Vector2.zero);
        AssertVector(Solve(cable, Vector2.left * 5f), Vector2.left * 5f);
        Vector2 tangent = Solve(cable, Vector2.up * 5f);

        Assert.That(tangent.y, Is.GreaterThan(4.99f));
        Assert.That((cable.Tip + tangent * Step).magnitude, Is.EqualTo(3f).Within(Tolerance));
    }

    [TestCase(-3f)]
    [TestCase(3f)]
    public void AbovePivotDescentDoesNotSnapToHorizontal(float x)
    {
        Route cable = new Route { Tip = new Vector2(x, 4f), FreeRadius = 5f };
        Vector2 body = Vector2.right * Mathf.Sign(x) * 2f;
        Vector2 velocity = Solve(cable, body, body, GravityDelta, airborne: true) + GravityDelta;

        Assert.That(velocity.y, Is.LessThan(0f));
        Assert.That(velocity.magnitude, Is.LessThanOrEqualTo((body + GravityDelta).magnitude + Tolerance));
    }

    [Test]
    public void GroundLimitDoesNotConvertWalkingIntoUpwardMotion()
    {
        Route cable = new Route { Tip = new Vector2(2.4f, -1.8f), FreeRadius = 3f };
        Vector2 outward = _controller.ConstrainGroundVelocity(cable, cable.Tip, new Vector2(5f, -0.2f), Step);
        Vector2 inward = _controller.ConstrainGroundVelocity(cable, cable.Tip, Vector2.left * 5f, Step);

        AssertVector(outward, new Vector2(0f, -0.2f));
        AssertVector(inward, Vector2.left * 5f);
    }

    [Test]
    public void FallingStopsAtMaximumAndBalancesGravityAtRest()
    {
        Route cable = new Route { Tip = Vector2.down * 2.95f, FreeRadius = 3f };
        Vector2 falling = Solve(cable, Vector2.down * 8f, Vector2.down * 8f, GravityDelta, airborne: true);
        Assert.That((cable.Tip + (falling + GravityDelta) * Step).magnitude,
            Is.EqualTo(3f).Within(Tolerance));

        cable.Tip = Vector2.down * 3f;
        Vector2 hanging = Solve(cable, Vector2.zero, Vector2.zero, GravityDelta, airborne: true);
        AssertVector(hanging + GravityDelta, Vector2.zero);
    }

    [Test]
    public void TangentialInputBuildsSpeedAndRespectsTheConfiguredCap()
    {
        Route cable = new Route { Tip = Vector2.down * 3f, FreeRadius = 3f };
        CableMovementController controller = new CableMovementController(new Settings());
        Vector2 first = controller.ConstrainVelocity(cable, cable.Tip, Vector2.zero, Vector2.zero,
            GravityDelta, 1f, true, false, Step, out bool loaded);
        Vector2 clamped = controller.ConstrainVelocity(cable, cable.Tip, Vector2.zero, Vector2.right * 30f,
            GravityDelta, 1f, true, false, Step, out _);

        Assert.That(loaded, Is.True);
        Assert.That(first.x, Is.EqualTo(0.4f).Within(Tolerance));
        Assert.That((clamped + GravityDelta).magnitude, Is.InRange(3.99f, 4f + Tolerance));
    }

    [Test]
    public void RepeatedSwingStepsKeepTheRadiusAndSpeedBounded()
    {
        CableMovementController controller = new CableMovementController(new Settings());
        Route cable = new Route { Tip = Vector2.down * 3f, FreeRadius = 3f };
        Vector2 velocity = Vector2.zero;
        float peakSpeed = 0f;

        for (int stepIndex = 0; stepIndex < 600; stepIndex++)
        {
            float horizontal = stepIndex % 160 < 80 ? 1f : -1f;
            velocity = controller.ConstrainVelocity(cable, cable.Tip, velocity, velocity,
                GravityDelta, horizontal, true, false, Step, out _) + GravityDelta;
            cable.Tip += velocity * Step;
            peakSpeed = Mathf.Max(peakSpeed, velocity.magnitude);
            Assert.That(cable.Length, Is.LessThanOrEqualTo(3f + Tolerance), $"Step {stepIndex}");
        }

        Assert.That(peakSpeed, Is.InRange(3.95f, 4f + Tolerance));
    }

    [TestCase(3f, true, true)]
    [TestCase(4f, true, false)]
    [TestCase(3f, false, false)]
    public void JumpPreservesExactBodyVelocityOnlyWhileHeldInAir(float radius, bool airborne, bool held)
    {
        Route cable = new Route { Tip = Vector2.down * 3f, FreeRadius = radius };
        Vector2 bodyVelocity = new Vector2(5f, -1f);
        Vector2 result = _controller.ConstrainVelocity(cable, cable.Tip, Vector2.zero, bodyVelocity,
            GravityDelta, 1f, airborne, true, Step, out bool loaded);

        Assert.That(loaded, Is.EqualTo(held));

        if (held)
            AssertVector(result, bodyVelocity);
        else
            Assert.That(result.x, Is.Zero.Within(Tolerance));
    }

    [Test]
    public void InwardMotionAndObstacleStopDoNotAuthorizeRelease()
    {
        Route cable = new Route { Tip = Vector2.down * 3f, FreeRadius = 3f };
        _controller.ConstrainVelocity(cable, cable.Tip, Vector2.up, Vector2.up, GravityDelta,
            0f, true, true, Step, out bool loadedInward);
        cable.Obstacle = true;
        _controller.ConstrainVelocity(cable, cable.Tip, Vector2.down, Vector2.down, GravityDelta,
            0f, true, true, Step, out bool loadedAtObstacle);

        Assert.That(loadedInward, Is.False);
        Assert.That(loadedAtObstacle, Is.False);
    }

    [Test]
    public void LatestPivotDefinesTheTangentAndCorrectionCannotAddSpeed()
    {
        Route cable = new Route { LastPivot = new Vector2(3f, 2f), Tip = new Vector2(3f, -1f), FreeRadius = 3f };
        Vector2 swing = _controller.ConstrainVelocity(cable, cable.Tip, Vector2.zero, Vector2.zero,
            GravityDelta, 1f, true, false, Step, out _);
        Assert.That(swing.x, Is.EqualTo(1.67f * Step).Within(Tolerance));

        cable.LastPivot = new Vector2(7f, 2f);
        Vector2 corrected = Solve(cable, Vector2.down);
        Assert.That(corrected.magnitude, Is.LessThanOrEqualTo(1f + Tolerance));
    }

    [Test]
    public void ZeroRadiusProducesFiniteVelocityAndNoDisplacement()
    {
        Route cable = new Route();
        Vector2 predicted = Solve(cable, Vector2.right, Vector2.zero, GravityDelta, airborne: true) + GravityDelta;
        AssertVector(predicted, Vector2.zero);
    }

    [Test]
    public void AirCorrectionPreservesVerticalSpeedAndDoesNotBrakeExistingFastFlight()
    {
        CableMovementController controller = new CableMovementController(new Settings());
        Vector2 momentum = new Vector2(9f, -2f);

        AssertVector(controller.ApplyAirControl(momentum, 0f, Step), momentum);
        AssertVector(controller.ApplyAirControl(momentum, 1f, Step), momentum);
        AssertVector(controller.ApplyAirControl(momentum, -1f, Step), new Vector2(8.8f, -2f));
    }

    [TestCase(5f)]
    [TestCase(15f)]
    public void TimedReversalsReachHorizontalThenCoastToRest(float radius)
    {
        Route cable = new Route { Tip = Vector2.down * radius, FreeRadius = radius };
        Vector2 velocity = Vector2.zero;
        float direction = 1f;
        int swings = 1;
        int turns = 0;
        bool coasting = false;

        for (int i = 0; i < 5000; i++)
        {
            Vector2 previous = cable.Tip;
            float input = coasting ? 0f : direction;
            velocity = _controller.ConstrainVelocity(cable, previous, velocity, velocity,
                GravityDelta, input, true, false, Step, out _) + GravityDelta;
            cable.Tip += velocity * Step;
            Assert.That(cable.Tip.y, Is.LessThan(0.0001f));

            if (!coasting && cable.Tip.y >= -0.001f)
            {
                Assert.That(swings, Is.InRange(4, 6));
                coasting = true;
            }

            if (Vector2.Dot(velocity, Vector2.Perpendicular(previous)) * direction < 0f)
            {
                direction = -direction;

                if (coasting)
                    turns++;
                else
                    swings++;
            }

            if (coasting && Mathf.Abs(cable.Tip.x) < radius * 0.005f && velocity.magnitude < 0.05f)
            {
                Assert.That(turns, Is.InRange(10, 13));
                return;
            }
        }

        Assert.Fail($"Swings {swings}, turns {turns}, final position {cable.Tip}");
    }

    private Vector2 Solve(Route cable, Vector2 drive, Vector2 body = default,
        Vector2 gravity = default, bool airborne = false)
        => _controller.ConstrainVelocity(cable, cable.Tip, drive, body, gravity, 0f, airborne, false, Step, out _);

    private static void AssertVector(Vector2 actual, Vector2 expected)
        => Assert.That((actual - expected).magnitude, Is.LessThan(Tolerance));

    private sealed class Settings : ICableMovementData
    {
        public float MaxSwingSpeed => 4f;
        public float SwingDamping => 0.76f;
        public float SwingAcceleration => 20f;
        public float AirControlAcceleration => 10f;
    }

    private sealed class Route : ICable, ICablePath
    {
        public Vector2 Tip { get; set; }
        public Vector2 LastPivot { get; set; }
        public Vector2 LastTarget { get; private set; }
        public float FreeRadius { get; set; }
        public bool Obstacle { get; set; }
        public float Length => (Tip - LastPivot).magnitude;
        public float RemainingLength => Mathf.Max(0f, FreeRadius - Length);
        public bool IsTaut => RemainingLength <= 0.001f;
        public float MaxLength => FreeRadius;
        public ICablePath Path => this;
        public CableState State => CableState.Carried;
        public RopeTrackingState Tracking => RopeTrackingState.Following;
        public IReadOnlyList<Vector2> Points => throw new NotSupportedException();
        public ICableButton Button => null;
        public ITransferable End => null;
        public float ReconnectDistance => 0f;
        public float Radius => 0f;
        public float PlaneZ => 0f;

        public CableMove Evaluate(Vector2 target, bool commit)
        {
            Assert.That(commit, Is.False);
            LastTarget = target;
            Vector2 radial = target - LastPivot;
            bool limited = radial.sqrMagnitude > FreeRadius * FreeRadius;
            return Obstacle
                ? new CableMove(Tip, true, false)
                : new CableMove(LastPivot + Vector2.ClampMagnitude(radial, FreeRadius), false, limited);
        }

        public void Reset(Vector2 origin) => throw new NotSupportedException();
        public void Retract(float distance) => throw new NotSupportedException();
        public bool TryBegin(ICableButton button) => throw new NotSupportedException();
        public bool TryCarry(IInventoryContainer inventory, Transform mount) => throw new NotSupportedException();
        public bool TryDock(ICableSocket socket) => throw new NotSupportedException();
        public bool TryGrab() => throw new NotSupportedException();
        public void ReturnToSource() => throw new NotSupportedException();
    }
}
