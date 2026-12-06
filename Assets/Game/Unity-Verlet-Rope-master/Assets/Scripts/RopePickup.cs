using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public sealed class RopePickup : MonoBehaviour, IInteractable
{
    [SerializeField] private Rope _rope;
    [SerializeField] private Transform _playerAttachment;
    [SerializeField] private bool _attachOnContact = true;

    private Rigidbody2D _nearbyPlayer;

    private void OnTriggerStay2D(Collider2D other)
    {
        Rigidbody2D body = other.attachedRigidbody;
        if (!body || other.isTrigger || !body.TryGetComponent(out IInteracter interacter)) return;
        _nearbyPlayer = body;
        if (_attachOnContact && _rope && !_rope.IsAttached) interacter.Interact(this);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!other.isTrigger && other.attachedRigidbody == _nearbyPlayer) _nearbyPlayer = null;
    }

    public void Interact()
    {
        if (!_rope || !_nearbyPlayer) return;
        Transform hand = _playerAttachment && _playerAttachment.GetComponentInParent<Rigidbody2D>() == _nearbyPlayer
            ? _playerAttachment : _nearbyPlayer.transform;
        _rope.TryAttach(hand, _nearbyPlayer);
    }

    public void Release()
    {
        if (_rope) _rope.Release();
    }
}
