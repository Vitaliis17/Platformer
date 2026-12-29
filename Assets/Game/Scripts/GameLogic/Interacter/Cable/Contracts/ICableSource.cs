using UnityEngine;

public interface ICableSource
{
    Vector2 Position { get; }
    CableState CableState { get; }

    bool TryTake(out ITransferable end);
    bool TryRecall();
}
