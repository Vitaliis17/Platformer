using UnityEngine;

public class CableEnd : Item, ICableHandle
{
    // The prototype RaycastPresenter still writes these serialized fields.
    public bool IsTransferring = true;
    public bool IsContained = false;

    private Rope _rope;
    private Collider2D _cableCollider;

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
