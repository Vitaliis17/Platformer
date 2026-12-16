using UnityEngine;

public class CableAttachment : MonoBehaviour
{
    [SerializeField] private VerletCable _cable;
    [SerializeField] private Transform _anchor;
    [SerializeField] private Vector2 _endPoint;

    private void Start()
    {
        _cable.Begin(_anchor.position, _endPoint);
    }

    private void Update()
    {
        _cable.SetEndpoints(_anchor.position, _endPoint);
    }

    public void SetEndPoint(Vector2 worldPoint)
    {
        _endPoint = worldPoint;
    }
}