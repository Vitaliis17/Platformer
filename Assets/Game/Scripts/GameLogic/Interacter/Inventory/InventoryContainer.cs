using UnityEngine;

public class InventoryContainer : MonoBehaviour, IInventoryContainer, IEmptyCheckerExceptItems
{
    private readonly MountArea _area = new();

    private ITransferable _current;
    private Transform _lastParent;

    public Transform ConnectionPoint => transform;

    public ITransferable Peek()
        => _current;

    public bool Contains(Vector2 point)
        => _area.Contains(this, point);

    public void Set(ITransferable interactable)
        => TrySet(interactable);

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

    public ITransferable Get()
    {
        ITransferable interactable = _current;

        if (interactable is MonoBehaviour monoBehaviourObject)
        {
            monoBehaviourObject.transform.SetParent(_lastParent);
            _current.Rigidbody.bodyType = RigidbodyType2D.Dynamic;
        }

        _current = null;
        _lastParent = null;

        return interactable;
    }

    public bool IsEmpty()
        => _current == null;

    public bool HaveNoOrExceptItems()
    {
        if (IsEmpty())
            return true;

        return _current is Key;
    }

    public bool IsEqual(ITransferable transferable)
        => _current != null && transferable == _current;
}