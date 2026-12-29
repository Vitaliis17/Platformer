using UnityEngine;

public interface ICableAttachmentPresenter
{
    Transform Mount { get; }

    bool TryCarry(ITransferable end, IInventoryContainer inventory, Transform mount);
    bool TryDock(ICable cable, ICableSocket socket, Transform mount);
    bool HasDestination(ICable cable);
    bool IsWithinReach(Vector2 tip);
    void Release(ICable cable);
}
