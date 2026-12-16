using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public sealed class RopePickup : MonoBehaviour, ICableSource
{
    [SerializeField] private Rope _rope;
    [SerializeField] private MonoBehaviour _button;

    public Vector2 Position => transform.position;

    public ICable Cable
    {
        get
        {
            Component host = _rope != null ? _rope : this;
            return host.TryGetComponent(out ICable cable) ? cable : null;
        }
    }

    public bool TryTake(out ITransferable end)
    {
        end = null;
        ICable cable = Cable;
        if (cable == null || cable.State != CableState.Inactive)
            return false;

        ICableButton button = _button != null ? _button as ICableButton : GetComponentInParent<ICableButton>();
        if (button == null || !cable.TryBegin(button))
            return false;

        end = cable.End;
        return true;
    }

    // The prototype scene still references this method from a serialized UI event.
    public void Release()
    {
        if (_rope != null && Cable == null)
            _rope.Release();
    }

    public bool TryRecall()
    {
        ICable cable = Cable;
        if (cable == null || (cable.State != CableState.Carried && cable.State != CableState.Connected))
            return false;

        cable.ReturnToSource();
        return true;
    }
}
