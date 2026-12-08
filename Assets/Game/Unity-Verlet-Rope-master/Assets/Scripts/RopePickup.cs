using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public sealed class RopePickup : MonoBehaviour, IInteractable
{
    [SerializeField] private Rope _rope;
    [SerializeField] private Transform _playerAttachment;

    [SerializeField] private bool _attachOnContact = true;

    private Rigidbody2D _nearbyPlayer;

    private void OnTriggerEnter2D(Collider2D otherCollider)
    {
        Rigidbody2D playerBody = otherCollider.attachedRigidbody;

        if (otherCollider.isTrigger || playerBody.TryGetComponent(out IInteracter interacter) == false)
            return;

        _nearbyPlayer = playerBody;

        if (_attachOnContact && _rope.IsAttached == false)
            interacter.Interact(this);
    }

    private void OnTriggerExit2D(Collider2D otherCollider)
    {
        if (otherCollider.isTrigger == false && otherCollider.attachedRigidbody == _nearbyPlayer)
            _nearbyPlayer = null;
    }

    public void Interact()
    {
        if (_nearbyPlayer == null)
            return;

        Rigidbody2D attachmentBody = _playerAttachment.GetComponentInParent<Rigidbody2D>();
        Transform attachmentPoint = attachmentBody == _nearbyPlayer ? _playerAttachment : _nearbyPlayer.transform;

        _rope.TryAttach(attachmentPoint, _nearbyPlayer);
    }

    public void Release()
        => _rope.Release();
}
