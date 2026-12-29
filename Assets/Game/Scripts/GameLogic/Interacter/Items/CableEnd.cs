using UnityEngine;

public class CableEnd : Item, ICableHandle
{
    private readonly Collider2D[] _overlaps = new Collider2D[1];
    private Rope _rope;
    private Transform _initialParent;

    public ICable Cable => _rope;

    public override ITransferable OnPointerPress()
        => _rope.TryGrab() ? this : null;

    public Vector2 GetAllowedPosition(Vector2 targetPosition)
        => _rope == null ? Position : _rope.GetAllowedPosition(targetPosition);

    internal void Bind(Rope rope)
    {
        if (Rigidbody == null)
            base.Awake();

        GetItemCollider().excludeLayers = Physics2D.AllLayers;

        _rope = rope;
        _initialParent = transform.parent;
        SetMode(CableState.Inactive);
        gameObject.SetActive(false);
    }

    internal bool OverlapsObstacle(Vector2 position, LayerMask layers)
    {
        ContactFilter2D filter = new ContactFilter2D { useTriggers = false };
        filter.SetLayerMask(layers);

        Collider2D shape = GetItemCollider();
        Bounds bounds = shape.bounds;
        Vector2 center = position + (Vector2)transform.TransformVector(shape.offset);

        if (shape is CircleCollider2D)
            return Physics2D.OverlapCircle(center, bounds.extents.x, filter, _overlaps) > 0;

        return Physics2D.OverlapBox(center, bounds.size, 0f, filter, _overlaps) > 0;
    }

    internal void SetMode(CableState state)
    {
        Rigidbody.bodyType = RigidbodyType2D.Kinematic;
        Rigidbody.linearVelocity = Vector2.zero;
        Rigidbody.angularVelocity = 0f;
        Rigidbody.simulated = state != CableState.Inactive && state != CableState.Returning;

        GetItemCollider().isTrigger = state == CableState.Carried || state == CableState.Connected;
    }

    internal async void Deactivate(Vector3 anchorPosition)
    {
        SetMode(CableState.Inactive);
        gameObject.SetActive(false);

        // Unity locks transforms while their hierarchy is being disabled.
        Transform parent = transform.parent;

        if (parent == _initialParent)
        {
            transform.position = anchorPosition;

            return;
        }

        if (_initialParent != null && _initialParent.gameObject.activeInHierarchy == false ||
            parent != null && parent.gameObject.activeInHierarchy == false)
        {
            if (parent != null && parent.gameObject.activeInHierarchy)
            {
                transform.SetParent(null, true);
            }

            await Awaitable.NextFrameAsync();

            if (this == null || _rope == null || _rope.State != CableState.Inactive)
            {
                return;
            }
        }

        Place(_initialParent, anchorPosition);
    }

    internal void Place(Vector3 position)
        => Place(_initialParent, position);

    internal void Place(Transform parent, Vector3 position)
    {
        transform.SetParent(parent, true);
        transform.position = position;
        Rigidbody.position = position;
    }
}
