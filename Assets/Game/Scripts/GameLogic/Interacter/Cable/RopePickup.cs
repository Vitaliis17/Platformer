using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public sealed class RopePickup : MonoBehaviour, ICableSource
{
    [SerializeField] private Rope _rope;
    [SerializeField] private InteractiveButton _button;

    public Vector2 Position => transform.position;

    public CableState CableState => _rope.State;

    public bool TryTake(out ITransferable end)
    {
        end = null;

        if (_rope.TryBegin(_button) == false)
            return false;

        end = _rope.End;

        return true;
    }

    public bool TryRecall()
    {
        if (CableState != CableState.Carried && CableState != CableState.Connected)
            return false;

        _rope.ReturnToSource();

        return true;
    }
}
