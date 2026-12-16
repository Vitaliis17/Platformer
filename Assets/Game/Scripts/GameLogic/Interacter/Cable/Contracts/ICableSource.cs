using UnityEngine;

public interface ICableSource
{
    Vector2 Position { get; }
    ICable Cable { get; }
    bool TryTake(out ITransferable end);
    bool TryRecall();
}
