using UnityEngine;

public sealed class CableMovementController
{
    private readonly float _maxSwingSpeed;
    private readonly float _swingAcceleration;
    private readonly float _airControlAcceleration;

    public CableMovementController(ICableMovementData data = null)
    {
        _maxSwingSpeed = NonNegative(data?.MaxSwingSpeed, CableMovementData.DefaultMaxSwingSpeed);
        _swingAcceleration = NonNegative(data?.SwingAcceleration, CableMovementData.DefaultSwingAcceleration);
        _airControlAcceleration = NonNegative(data?.AirControlAcceleration, CableMovementData.DefaultAirControlAcceleration);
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
            loaded = passiveMove.LengthLimited && !passiveMove.HitObstacle;
            if (loaded)
            {
                if (releaseRequested)
                    return bodyVelocity;

                Vector2 radial = (mount - path.LastPivot).normalized;
                Vector2 input = Vector2.right * (Mathf.Clamp(horizontal, -1f, 1f) * _swingAcceleration);
                Vector2 tangentInput = input - radial * Vector2.Dot(input, radial);
                Vector2 swingVelocity = passiveVelocity + tangentInput * step;
                swingVelocity -= radial * Mathf.Max(0f, Vector2.Dot(swingVelocity, radial));
                swingVelocity = Vector2.ClampMagnitude(swingVelocity, _maxSwingSpeed);
                return ApplyPreview(Preview(path, mount, swingVelocity, step), mount, swingVelocity,
                    gravityDelta, step);
            }
        }

        Vector2 predictedVelocity = driveVelocity + gravityDelta;
        CableMove move = Preview(path, mount, predictedVelocity, step);
        return ApplyPreview(move, mount, predictedVelocity, gravityDelta, step);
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
        if (!move.HitObstacle && !move.LengthLimited)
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
