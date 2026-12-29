using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
[DisallowMultipleComponent]
public sealed class RopeRenderer : MonoBehaviour, ICableView
{
    [SerializeField] private LineRenderer _line;

    private void Awake()
    {
        const int RoundedVertexCount = 3;

        _line.useWorldSpace = true;
        _line.loop = false;
        _line.alignment = LineAlignment.TransformZ;
        _line.numCornerVertices = RoundedVertexCount;
        _line.numCapVertices = RoundedVertexCount;
        _line.widthCurve = AnimationCurve.Constant(0f, 1f, 1f);

        Hide();
    }

    private void OnDisable()
        => Hide();

    public void Refresh(in CableViewData cable)
    {
        const int MinPointCount = 2;
        const float RadiusToDiameterMultiplier = 2f;

        if (isActiveAndEnabled == false || cable.State == CableState.Inactive)
        {
            Hide();

            return;
        }

        IReadOnlyList<Vector2> points = cable.Points;

        if (points == null || points.Count < MinPointCount || cable.Length <= 0f)
        {
            Hide();

            return;
        }

        _line.widthMultiplier = RadiusToDiameterMultiplier * cable.Radius;
        _line.positionCount = points.Count;

        for (int i = 0; i < points.Count; i++)
            _line.SetPosition(i, OnPlane(points[i], cable.PlaneZ));

        _line.enabled = true;
    }

    public void Hide()
    {
        _line.enabled = false;
        _line.positionCount = 0;
    }

    private Vector3 OnPlane(Vector2 point, float z)
        => new(point.x, point.y, z);
}
