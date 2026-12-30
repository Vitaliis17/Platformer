using UnityEngine;

public sealed class CableMovementController : ICableMovement
{
    private readonly float _maxSwingSpeed;
    private readonly float _swingDamping;
    private readonly float _swingAcceleration;
    private readonly float _airControlAcceleration;

    private ICable _jumpCable;
    private bool _groundJump;
    private bool _wasCarrying;
    private bool _preserveAirMomentum;

    public CableMovementController(ICableMovementData data = null)
    {
        _maxSwingSpeed = NonNegative(data?.MaxSwingSpeed, CableMovementData.DefaultMaxSwingSpeed);
        _swingDamping = NonNegative(data?.SwingDamping, CableMovementData.DefaultSwingDamping);
        _swingAcceleration = NonNegative(data?.SwingAcceleration, CableMovementData.DefaultSwingAcceleration);
        _airControlAcceleration = NonNegative(data?.AirControlAcceleration, CableMovementData.DefaultAirControlAcceleration);
    }

    public bool RequiresFixedStep(ICable cable)
        => cable != null || _wasCarrying || _preserveAirMomentum;

    public void QueueJump(ICable cable, bool groundJump)
    {
        _jumpCable = cable;
        _groundJump = groundJump;
    }

    public Vector2 Step(in CableMovementFrame frame, out bool jumped)
    {
        bool justReleased = frame.Cable == null && _wasCarrying && frame.Grounded == false;
        _wasCarrying = frame.Cable != null;
        _preserveAirMomentum = frame.Grounded == false && (_preserveAirMomentum || justReleased);

        bool requested = frame.Cable != null && ReferenceEquals(frame.Cable, _jumpCable);
        jumped = requested && frame.Grounded && _groundJump;
        bool release = requested && _groundJump == false;
        _jumpCable = null;

        Vector2 velocity = frame.DriveVelocity;

        if (justReleased)
            velocity = frame.BodyVelocity;
        else if (_preserveAirMomentum && frame.OnLadder == false)
            velocity = ApplyAirControl(frame.BodyVelocity, frame.HorizontalInput, frame.DeltaTime);

        if (jumped)
            velocity.y += frame.JumpSpeed;

        if (frame.Cable == null)
            return velocity;

        if (frame.Grounded && frame.OnLadder == false && jumped == false)
            return ConstrainGroundVelocity(frame.Cable.Path, frame.Mount, velocity, frame.DeltaTime);

        bool airborne = frame.Grounded == false && frame.OnLadder == false;
        velocity = ConstrainVelocity(frame.Cable, frame.Mount, velocity, frame.BodyVelocity,
            frame.GravityDelta, frame.HorizontalInput, airborne, release, frame.DeltaTime, out bool loaded);
        _preserveAirMomentum |= loaded;

        if (loaded && release)
        {
            frame.Cable.ReturnToSource();
            _wasCarrying = false;
        }

        return velocity;
    }

    // Velocities used for the preview include the gravity Unity will apply in this step.
    public Vector2 ConstrainVelocity(ICable cable, Vector2 mount, Vector2 driveVelocity,
        Vector2 bodyVelocity, Vector2 gravityDelta, float horizontal, bool airborne,
        bool releaseRequested, float step, out bool loaded)
    {
        ICablePath path = cable.Path;
        loaded = false;

        if (airborne && cable.IsTaut)
        {
            Vector2 passiveVelocity = bodyVelocity + gravityDelta;
            CableMove passiveMove = Preview(path, mount, passiveVelocity, step);
            Vector2 offset = mount - path.LastPivot;
            bool atPeak = Mathf.Abs(offset.y) < 0.001f && Vector2.Dot(offset, passiveVelocity) >= 0f;
            loaded = (passiveMove.LengthLimited || atPeak) && !passiveMove.HitObstacle;

            if (loaded)
            {
                if (releaseRequested)
                    return bodyVelocity;

                Vector2 swingVelocity = SwingStep(offset, passiveVelocity, gravityDelta, horizontal, step);
                CableMove swing = Preview(path, mount, swingVelocity, step);

                if (swing.HitObstacle)
                {
                    loaded = false;
                    return bodyVelocity;
                }

                return ApplyPreview(swing, mount, swingVelocity, gravityDelta, step);
            }
        }

        Vector2 predictedVelocity = driveVelocity + gravityDelta;
        CableMove move = Preview(path, mount, predictedVelocity, step);
        return ApplyPreview(move, mount, predictedVelocity, gravityDelta, step);
    }

    private Vector2 SwingStep(Vector2 offset, Vector2 passive, Vector2 gravityDelta, float input, float step)
    {
        float length = offset.magnitude;

        if (length < 0.0001f || step <= 0f)
            return Vector2.zero;

        Vector2 tangent = Vector2.Perpendicular(offset / length);
        float speed = Vector2.Dot(passive, tangent);
        float gravity = Mathf.Abs(gravityDelta.y) / step;
        float angle = Mathf.Atan2(offset.x, -offset.y);
        float drive = Mathf.Clamp(input, -1f, 1f);
        speed += drive * tangent.x * _swingAcceleration * step;

        // Normalize drag by the speed this swing would have at the bottom.
        float bottomSpeed = Mathf.Sqrt(speed * speed + 2f * gravity * Mathf.Max(0f, length + offset.y));

        if (drive == 0f && bottomSpeed > 0f && _swingDamping > 0f)
        {
            float drag = _swingDamping * Mathf.Abs(speed) / bottomSpeed;
            speed = Mathf.MoveTowards(speed, 0f, drag * step);

            if (bottomSpeed < 0.07f * Mathf.Sqrt(gravity * length))
                speed = -angle * Mathf.Sqrt(gravity * length) * 2f;
        }

        float limit = _maxSwingSpeed * Mathf.Sqrt(Mathf.Max(1f, length / 5f));

        // Limit uphill energy to the remaining height of the pivot.
        if (angle * speed > 0f && gravity > 0f)
            limit = Mathf.Min(limit, Mathf.Sqrt(2f * gravity * Mathf.Max(0f, -offset.y)));

        speed = Mathf.Clamp(speed, -limit, limit);
        // Above the pivot, allow descent without snapping to the horizontal in one step.
        float peak = Mathf.Max(Mathf.PI * 0.5f, Mathf.Abs(angle));
        float next = Mathf.Clamp(angle + speed * step / length, -peak, peak);
        Vector2 destination = new Vector2(Mathf.Sin(next), -Mathf.Cos(next)) * length;
        return (destination - offset) / step;
    }

    public Vector2 ConstrainGroundVelocity(ICablePath path, Vector2 mount, Vector2 velocity, float step)
    {
        velocity.x = LimitHorizontal(velocity.x, step, displacement =>
        {
            CableMove move = path.Evaluate(mount + Vector2.right * displacement, false);
            return !move.LengthLimited;
        });
        return velocity;
    }

    internal static float LimitHorizontal(float speed, float step, System.Func<float, bool> allows)
    {
        float displacement = speed * step;

        if (displacement == 0f || allows(displacement))
            return speed;

        float low = 0f;
        float high = 1f;

        for (int i = 0; i < 16; i++)
        {
            float middle = (low + high) * 0.5f;

            if (allows(displacement * middle))
                low = middle;
            else
                high = middle;
        }

        return speed * low;
    }

    public Vector2 ApplyAirControl(Vector2 velocity, float horizontal, float step)
    {
        float limit = Mathf.Max(_maxSwingSpeed, Mathf.Abs(velocity.x));
        float delta = Mathf.Clamp(horizontal, -1f, 1f) * _airControlAcceleration * step;
        velocity.x = Mathf.Clamp(velocity.x + delta, -limit, limit);
        return velocity;
    }

    private static CableMove Preview(ICablePath path, Vector2 mount, Vector2 velocity, float step)
        => path.Evaluate(mount + velocity * step, false);

    private static Vector2 ApplyPreview(CableMove move, Vector2 mount, Vector2 predictedVelocity,
        Vector2 gravityDelta, float step)
    {
        if (move.HitObstacle || !move.LengthLimited)
            return predictedVelocity - gravityDelta;

        // A stale tip or pivot change must not turn a correction into extra speed.
        Vector2 displacement = Vector2.ClampMagnitude(move.Position - mount, predictedVelocity.magnitude * step);
        return displacement / step - gravityDelta;
    }

    private static float NonNegative(float? value, float fallback)
        => value is float number && !float.IsNaN(number) && !float.IsInfinity(number)
            ? Mathf.Max(0f, number)
            : fallback;
}
