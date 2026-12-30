using UnityEngine;

public interface ICableMovement
{
    bool RequiresFixedStep(ICable cable);
    void QueueJump(ICable cable, bool groundJump);
    Vector2 Step(in CableMovementFrame frame, out bool jumped);
}
