using UnityEngine;
using Zenject;

[RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
public abstract class Item : MonoBehaviour, ITransferable, IPointerInteractable
{
    private IRigidbodyData _data;
    private Collider2D _collider;

    public Vector2 Position => transform.position;

    public Rigidbody2D Rigidbody { get; private set; }

    [Inject]
    private void Construct(IRigidbodyData data)
        => _data = data;

    public void Awake()
    {
        _collider = GetComponent<Collider2D>();
        Rigidbody = GetComponent<Rigidbody2D>();
    }

    public virtual ITransferable OnPointerPress()
    {
        DisablePhysics();

        return this;
    }

    public void DisablePhysics()
    {
        Rigidbody.gravityScale = _data.MinGravity;
        Rigidbody.mass = _data.MinMass;
    }

    public void EnablePhysics()
    {
        Rigidbody.gravityScale = _data.BaseGravity;
        Rigidbody.mass = _data.BaseMass;
        Rigidbody.linearVelocity = Vector2.zero;
    }

    public void TurnOnTrigger()
    {
        Rigidbody.linearVelocity = Vector2.zero;
        _collider.isTrigger = true;
    }

    public void TurnOffTrigger()
        => _collider.isTrigger = false;

    protected Collider2D GetItemCollider()
        => _collider;
}
