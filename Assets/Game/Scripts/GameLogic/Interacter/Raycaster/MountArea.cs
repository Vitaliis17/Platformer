using UnityEngine;

public sealed class MountArea
{
    private Collider2D[] _colliders;

    public bool Contains(Component owner, Vector2 point)
    {
        _colliders ??= owner.GetComponents<Collider2D>();

        foreach (Collider2D collider in _colliders)
        {
            if (collider.enabled && collider.OverlapPoint(point))
            {
                return true;
            }
        }

        return false;
    }
}
