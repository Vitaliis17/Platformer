using UnityEngine;

public readonly struct CableMove
{
    public readonly Vector2 Position;
    public readonly bool HitObstacle;
    public readonly bool LengthLimited;

    public CableMove(Vector2 position, bool hitObstacle, bool lengthLimited)
    {
        Position = position;
        HitObstacle = hitObstacle;
        LengthLimited = lengthLimited;
    }
}
