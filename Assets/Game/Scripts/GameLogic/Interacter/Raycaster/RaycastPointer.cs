using UnityEngine;

public class RaycastPointer : IRaycastPointer
{
    private readonly RaycastHit2D[] _hits = new RaycastHit2D[1];

    public Vector2 Raycast(Vector2 current, Vector2 direction)
    {
        const int MaxDistance = 100;

        ContactFilter2D filter = new ContactFilter2D { useTriggers = false };
        filter.SetLayerMask(Physics2D.DefaultRaycastLayers);
        int count = Physics2D.Raycast(current, direction, filter, _hits);

        if (count == 0)
            return current + direction.normalized * MaxDistance;

        return _hits[0].point;
    }
}
