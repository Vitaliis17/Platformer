using UnityEngine;

public interface ICableSocket
{
    Transform ConnectionPoint { get; }
    ICable Occupant { get; }
    bool TryConnect(ICable cable);
    void Disconnect(ICable cable);
}
