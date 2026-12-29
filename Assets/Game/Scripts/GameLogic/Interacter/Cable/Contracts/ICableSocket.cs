public interface ICableSocket : ICableMount
{
    ICable Occupant { get; }
    bool TryConnect(ICable cable);
    void Disconnect(ICable cable);
}
