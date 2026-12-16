using UnityEngine;

public interface IMovementConstraint
{
    Vector2 GetAllowedPosition(Vector2 targetPosition);
}
