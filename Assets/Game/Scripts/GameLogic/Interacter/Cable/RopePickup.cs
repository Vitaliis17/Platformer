using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public sealed class RopePickup : MonoBehaviour, ICableSource
{
    [SerializeField] private Rope _rope;
    [SerializeField] private InteractiveButton _button;

    public Vector2 Position => transform.position;

    public ITransferable OnPointerPress()
    {
        if (_rope.State == CableState.Carried || _rope.State == CableState.Connected)
        {
            _rope.ReturnToSource();

            return null;
        }

        return _rope.TryBegin(_button) ? _rope.End : null;
    }
}
