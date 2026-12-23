using System;
using UnityEngine;

internal static class RopeGeometry
{
    public const double PositionTolerance = 0.000002;

    public static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    public static bool IsFinite(Vector2 point) => IsFinite(point.x) && IsFinite(point.y);
    public static float NonNegative(float value) => IsFinite(value) ? Mathf.Max(0f, value) : 0f;
    public static double Cross(Vector2 a, Vector2 b) => (double)a.x * b.y - (double)a.y * b.x;
    public static double Dot(Vector2 a, Vector2 b) => (double)a.x * b.x + (double)a.y * b.y;

    public static double Distance(Vector2 a, Vector2 b)
    {
        double x = (double)b.x - a.x;
        double y = (double)b.y - a.y;
        return Math.Sqrt(x * x + y * y);
    }

    public static Vector2 Interpolate(Vector2 a, Vector2 b, double t)
        => t == 1 ? b : new((float)(a.x + ((double)b.x - a.x) * t), (float)(a.y + ((double)b.y - a.y) * t));
}
