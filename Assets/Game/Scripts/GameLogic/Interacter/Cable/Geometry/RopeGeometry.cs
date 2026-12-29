using System;
using UnityEngine;

internal static class RopeGeometry
{
    public const double PositionTolerance = 0.000002;

    public static float NonNegative(float value)
        => IsFinite(value) ? Mathf.Max(0f, value) : 0f;

    public static bool IsFinite(Vector2 point)
        => IsFinite(point.x) && IsFinite(point.y);

    public static bool IsFinite(float value)
        => float.IsNaN(value) == false && float.IsInfinity(value) == false;

    public static double Cross(Vector2 first, Vector2 second)
        => (double)first.x * second.y - (double)first.y * second.x;

    public static double Dot(Vector2 first, Vector2 second)
        => (double)first.x * second.x + (double)first.y * second.y;

    public static double Distance(Vector2 start, Vector2 end)
    {
        double deltaX = (double)end.x - start.x;
        double deltaY = (double)end.y - start.y;

        return Math.Sqrt(deltaX * deltaX + deltaY * deltaY);
    }

    public static Vector2 Interpolate(Vector2 start, Vector2 end, double fraction)
    {
        const double EndFraction = 1d;

        if (fraction == EndFraction)
            return end;

        double x = start.x + ((double)end.x - start.x) * fraction;
        double y = start.y + ((double)end.y - start.y) * fraction;

        return new Vector2((float)x, (float)y);
    }
}
