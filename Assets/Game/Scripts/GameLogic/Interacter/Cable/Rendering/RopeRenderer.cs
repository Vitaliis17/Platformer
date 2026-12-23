using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
[DisallowMultipleComponent]
public sealed class RopeRenderer : MonoBehaviour, ICableView
{
    [SerializeField] private bool _drawGizmos;

    private LineRenderer _line;
    private ICable _debugCable;

    private void Awake()
    {
        _line = GetComponent<LineRenderer>();
        _line.useWorldSpace = true;
        _line.loop = false;
        _line.alignment = LineAlignment.TransformZ;
        _line.numCornerVertices = 3;
        _line.numCapVertices = 3;
        _line.widthCurve = AnimationCurve.Constant(0f, 1f, 1f);
        Hide();
    }

    public void Refresh(ICable cable)
    {
        if (!isActiveAndEnabled || cable == null || cable.State == CableState.Inactive ||
            cable.Path == null)
        {
            Hide();
            return;
        }

        _debugCable = cable;
        IReadOnlyList<Vector2> points = cable.Path.Points;

        if (points == null || points.Count < 2 || cable.Path.Length <= 0f)
        {
            ClearLine();
            return;
        }

        _line.widthMultiplier = 2f * cable.Radius;
        _line.positionCount = points.Count;

        for (int i = 0; i < points.Count; i++)
            _line.SetPosition(i, OnPlane(points[i], cable.PlaneZ));

        _line.enabled = true;
    }

    public void Hide()
    {
        _debugCable = null;
        ClearLine();
    }

    private void ClearLine()
    {
        if (_line == null)
            return;

        _line.enabled = false;
        _line.positionCount = 0;
    }

    private void OnDisable() => Hide();

    private void OnDrawGizmos()
    {
        if (!_drawGizmos || _debugCable?.Path == null)
            return;

        ICablePath path = _debugCable.Path;
        IReadOnlyList<Vector2> points = path.Points;
        float z = _debugCable.PlaneZ;
        Color previousColor = Gizmos.color;
        Gizmos.color = Color.cyan;

        for (int i = 1; points != null && i < points.Count - 1; i++)
            Gizmos.DrawWireSphere(OnPlane(points[i], z), _debugCable.Radius);

        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(OnPlane(path.LastPivot, z), path.FreeRadius);
        Gizmos.color = previousColor;
    }

    private static Vector3 OnPlane(Vector2 point, float z) => new(point.x, point.y, z);
}
