using UnityEngine;
using Zenject;

internal sealed class CableAttachmentPresenter : ICableAttachmentPresenter
{
    private readonly IZoneChecker _zoneChecker;
    private readonly IHavePosition _player;

    private IInventoryContainer _inventory;
    private ICableSocket _socket;

    public Transform Mount { get; private set; }

    [Inject]
    public CableAttachmentPresenter(IZoneChecker zoneChecker, IHavePosition player)
    {
        _zoneChecker = zoneChecker;
        _player = player;
    }

    public bool TryCarry(ITransferable end, IInventoryContainer inventory, Transform mount)
    {
        if (inventory == null || inventory.TrySet(end) == false)
            return false;

        _inventory = inventory;
        Mount = mount;

        return true;
    }

    public bool TryDock(ICable cable, ICableSocket socket, Transform mount)
    {
        if (socket.Occupant != null || socket.TryConnect(cable) == false)
            return false;

        _socket = socket;
        Mount = mount;

        return true;
    }

    public bool HasDestination(ICable cable)
        => Mount != null && (cable.State == CableState.Carried
            ? _inventory != null && _inventory.IsEqual(cable.End)
            : _socket != null && ReferenceEquals(_socket.Occupant, cable));

    public bool IsWithinReach(Vector2 tip)
        => _zoneChecker.IsInside(_player.Position, tip);

    public bool TryDetachForGrab(ICable cable)
    {
        if (_inventory == null)
        {
            Release(cable);

            return true;
        }

        if (_inventory.TryExtract(cable.End) == false)
            return false;

        _inventory = null;
        Mount = null;

        return true;
    }

    public void Release(ICable cable)
    {
        IInventoryContainer inventory = _inventory;
        ICableSocket socket = _socket;

        _inventory = null;
        _socket = null;
        Mount = null;

        inventory?.TryExtract(cable.End);

        if (socket != null && ReferenceEquals(socket.Occupant, cable))
            socket.Disconnect(cable);
    }
}
