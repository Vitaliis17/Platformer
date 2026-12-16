using UnityEngine;

public interface ICable
{
    CableState State { get; }
    RopeTrackingState Tracking { get; }
    ICableButton Button { get; }
    ITransferable End { get; }
    ICablePath Path { get; }
    float MaxLength { get; }
    float ReconnectDistance { get; }
    float Radius { get; }
    float PlaneZ { get; }
    bool IsTaut { get; }

    bool TryBegin(ICableButton button);
    bool TryCarry(IInventoryContainer inventory, Transform mount);
    bool TryDock(ICableSocket socket);
    bool TryGrab();
    void ReturnToSource();
}
