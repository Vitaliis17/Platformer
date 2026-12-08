using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public sealed class RopePickup : MonoBehaviour, IInteractable
{
    [SerializeField] private Rope _rope;
    [SerializeField] private Transform _playerAttachment;

    private Rigidbody2D _nearbyPlayer;

    private void OnTriggerEnter2D(Collider2D otherCollider)
    {
        Rigidbody2D playerBody = otherCollider.attachedRigidbody;

        if (playerBody.TryGetComponent(out IInteracter interacter) == false)
            return;

        _nearbyPlayer = playerBody;

        if (_rope.IsAttached == false)
            interacter.Interact(this);
    }

    private void OnTriggerExit2D(Collider2D otherCollider)
    {
        if (otherCollider.attachedRigidbody == _nearbyPlayer)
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
