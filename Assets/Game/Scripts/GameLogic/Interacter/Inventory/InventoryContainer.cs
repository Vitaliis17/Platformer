using UnityEngine;

public class InventoryContainer : MonoBehaviour, IInventoryContainer
{
    private readonly MountArea _area = new();

    private ITransferable _current;
    private Transform _lastParent;

    public Transform ConnectionPoint => transform;

    public ITransferable Peek()
        => _current;

    public bool Contains(Vector2 point)
        => _area.Contains(this, point);

    public bool TrySet(ITransferable interactable)
    {
        if (IsEmpty() == false)
            return false;

        _current = interactable;

        _lastParent = _current.Rigidbody.transform.parent;

        _current.Rigidbody.bodyType = RigidbodyType2D.Kinematic;
        _current.Rigidbody.transform.SetParent(transform);
        _current.Rigidbody.transform.position = transform.position;

        return true;
    }

    public bool TryExtract(ITransferable expected)
    {
        if (IsEqual(expected) == false)
            return false;

        Rigidbody2D body = _current.Rigidbody;
        Transform parent = _lastParent;

        _current = null;
        _lastParent = null;

        body.transform.SetParent(parent);
        body.bodyType = RigidbodyType2D.Dynamic;

        return true;
    }

    public bool IsEmpty()
        => _current == null;

    public bool IsEqual(ITransferable transferable)
        => _current != null && transferable == _current;
}