using UnityEngine;

public interface ICablePath
{
    // Ordered from the fixed anchor to the last safe tip, including both.
    System.Collections.Generic.IReadOnlyList<Vector2> Points { get; }
    Vector2 Tip { get; }
    Vector2 LastPivot { get; }
    float Length { get; }
    float RemainingLength { get; }
    float FreeRadius { get; }
    void Reset(Vector2 origin);
    // Preview must never mutate the live path or its contact history.
    CableMove Evaluate(Vector2 target, bool commit);
    void Retract(float distance);
}
