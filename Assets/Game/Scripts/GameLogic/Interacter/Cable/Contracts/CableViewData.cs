using System.Collections.Generic;
using UnityEngine;

public readonly struct CableViewData
{
    public CableState State { get; }
    public IReadOnlyList<Vector2> Points { get; }
    public Vector2 EndPosition { get; }
    public Vector2 Tip { get; }
    public float Length { get; }
    public float Radius { get; }
    public float PlaneZ { get; }
    public float RemainingFraction { get; }
    public float ReconnectDistance { get; }

    public CableViewData(ICable cable)
    {
        ICablePath path = cable.Path;

        State = cable.State;
        Points = path.Points;
        EndPosition = cable.End.Position;
        Tip = path.Tip;
        Length = path.Length;
        Radius = cable.Radius;
        PlaneZ = cable.PlaneZ;

        RemainingFraction = cable.MaxLength > 0f
            ? Mathf.Clamp01(path.RemainingLength / cable.MaxLength)
            : 0f;

        ReconnectDistance = cable.Tracking == RopeTrackingState.Blocked ? cable.ReconnectDistance : 0f;
    }
}
