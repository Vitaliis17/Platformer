using UnityEngine;

public sealed class RopePathFactory : ICablePathFactory
{
    public ICablePath Create(float maxLength, float radius, float surfaceOffset, LayerMask obstacles)
        => new RopePathSolver(maxLength, new RopeCollisionDetector(radius, surfaceOffset, obstacles));
}
