using UnityEngine;

[RequireComponent(typeof(LineRenderer))]
public sealed class VerletCable : MonoBehaviour
{
    private const int Segments = 16;
    private const int SolverPasses = 40;

    [SerializeField, Min(0.1f)] private float length = 4f;

    private readonly Vector3[] points = new Vector3[Segments + 1];
    private readonly Vector3[] previous = new Vector3[Segments + 1];
    private LineRenderer line;
    private Vector3 target;
    private Vector3 anchor;
    private bool isConnected;

    public float MaxLength => length;

    private void Awake()
    {
        line = GetComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.positionCount = points.Length;
        line.enabled = false;
    }

    public void Begin(Vector2 start, Vector2 end)
    {
        SetEndpoints(start, end);
        Vector3 clampedEnd = GetClampedEnd();

        for (int i = 0; i < points.Length; i++)
            points[i] = previous[i] = Vector3.Lerp(anchor, clampedEnd, (float)i / Segments);

        isConnected = true;
        line.SetPositions(points);
        line.enabled = true;
    }

    public void SetEndpoints(Vector2 start, Vector2 end)
    {
        float z = transform.position.z;
        anchor = new Vector3(start.x, start.y, z);
        target = new Vector3(end.x, end.y, z);
    }

    public void Clear()
    {
        isConnected = false;
        line.enabled = false;
    }

    private Vector3 GetClampedEnd()
        => anchor + Vector3.ClampMagnitude(target - anchor, length);

    private void FixedUpdate()
    {
        if (!isConnected)
            return;

        Vector3 start = anchor;
        Vector3 end = GetClampedEnd();
        float step = Time.fixedDeltaTime;
        Vector3 gravity = Vector3.down * (9.81f * step * step);
        float restLength = length / Segments;

        points[0] = start;
        points[Segments] = end;
        for (int i = 1; i < Segments; i++)
        {
            Vector3 current = points[i];
            points[i] += (current - previous[i]) * 0.97f + gravity;
            previous[i] = current;
        }

        for (int pass = 0; pass < SolverPasses; pass++)
        {
            for (int i = 0; i < Segments; i++)
            {
                Vector3 delta = points[i + 1] - points[i];
                float distance = delta.magnitude;
                if (distance < 0.00001f)
                    continue;

                Vector3 correction = delta * (1f - restLength / distance);
                if (i == 0)
                    points[i + 1] -= correction;
                else if (i == Segments - 1)
                    points[i] += correction;
                else
                {
                    points[i] += correction * 0.5f;
                    points[i + 1] -= correction * 0.5f;
                }
            }
        }
    }

    private void LateUpdate()
    {
        if (isConnected)
            line.SetPositions(points);
    }
}
