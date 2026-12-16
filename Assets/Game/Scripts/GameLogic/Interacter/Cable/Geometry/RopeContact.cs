using UnityEngine;

internal readonly struct RopeContact
{
    public readonly Vector2 Point;
    public readonly int Side;
    public readonly double PrefixLength;

    public RopeContact(Vector2 point, int side, double prefixLength)
    {
        Point = point;
        Side = side;
        PrefixLength = prefixLength;
    }
}
