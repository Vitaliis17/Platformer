using UnityEngine;

public interface ICableMount
{
    Transform ConnectionPoint { get; }
    bool Contains(Vector2 point);
}
