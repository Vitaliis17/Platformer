using UnityEngine;

public class CableEnd : Item, ICableHandle
{
    // The prototype RaycastPresenter still writes these serialized fields.
    [SerializeField] private bool IsTransferring = true;
    [SerializeField] private bool IsContained = false;

    private Rope _rope;
    private Collider2D _cableCollider;
    private readonly Collider2D[] _overlaps = new Collider2D[1];

    internal bool OverlapsObstacle(Vector2 position, LayerMask layers)
    {
        ContactFilter2D filter = new ContactFilter2D { useTriggers = false };
        filter.SetLayerMask(layers);
        Bounds bounds = _cableCollider.bounds;
        Vector2 center = position + (Vector2)transform.TransformVector(_cableCollider.offset);

        if (_cableCollider is CircleCollider2D)
            return Physics2D.OverlapCircle(center, bounds.extents.x, filter, _overlaps) != 0;

        return Physics2D.OverlapBox(center, bounds.size, 0f, filter, _overlaps) != 0;
    }

    public ICable Cable => _rope;

    public Vector2 GetAllowedPosition(Vector2 targetPosition) =>
        _rope == null ? Position : _rope.GetAllowedPosition(targetPosition);

    internal bool TryBind(Rope rope)
    {
        if (_rope != null && _rope != rope)
            return false;

        // Item.Awake may not have run on an inactive scene object.
        if (Rigidbody == null)
            base.Awake();

        _cableCollider = GetComponent<Collider2D>();

        // Keep the handle queryable by raycasts while suppressing contacts and triggers.
        foreach (Collider2D shape in Rigidbody.GetComponentsInChildren<Collider2D>(true))
        {
            if (shape.attachedRigidbody == Rigidbody || shape == _cableCollider)
            {
                shape.excludeLayers = Physics2D.AllLayers;
                shape.layerOverridePriority = int.MaxValue;
            }
        }

        _rope = rope;
        SetMode(CableState.Inactive);
        return true;
    }

    internal void SetMode(CableState state)
    {
        Rigidbody.bodyType = RigidbodyType2D.Kinematic;
        Rigidbody.linearVelocity = Vector2.zero;
        Rigidbody.angularVelocity = 0f;
        Rigidbody.simulated = state != CableState.Inactive && state != CableState.Returning;
        _cableCollider.isTrigger = state == CableState.Carried || state == CableState.Connected;
        IsTransferring = state == CableState.Held;
        IsContained = state == CableState.Carried;
    }

    internal void Place(Transform parent, Vector3 position)
    {
        transform.SetParent(parent, true);
        transform.position = position;
        Rigidbody.position = position;
    }
}
