using UnityEngine;
using Zenject;

[DefaultExecutionOrder(100)]
public sealed class Rope : MonoBehaviour, ICable
{
    private const int GroundLayerIndex = 9;

    [SerializeField, Min(0.01f)] private float _ropeLength = 30f;
    [SerializeField, Min(0.01f)] private float _radius = 0.05f;
    [SerializeField, Min(0f)] private float _surfaceOffset = 0.01f;
    [SerializeField, Min(0.1f)] private float _reelSpeed = 16f;
    [SerializeField, Min(0f)] private float _reconnectDistance = 0.3f;

    [SerializeField] private Transform _startAnchor;
    [SerializeField] private CableEnd _cableEnd;
    [SerializeField] private LayerMask _obstacleLayers = 1 << GroundLayerIndex;

    [Inject] private ICableAttachmentPresenter _attachments;

    private CableTracking _tracking;
    private ICablePath _path;
    private ICableView[] _cableViews;
    private Vector3 _anchorPosition;

    public CableState State { get; private set; }
    public ICableButton Button { get; private set; }

    public RopeTrackingState Tracking => State == CableState.Inactive ? RopeTrackingState.Following : _tracking.State;
    public ITransferable End => _cableEnd;
    public ICablePath Path => State == CableState.Inactive ? null : _path;
    public float MaxLength => _ropeLength;
    public float ReconnectDistance => _reconnectDistance;
    public float Radius => _radius;
    public float PlaneZ => _anchorPosition.z;
    public bool IsTaut => State != CableState.Inactive && _tracking.IsTaut();

    [Inject]
    private void Construct(ICablePathFactory pathFactory)
    {
        _path = pathFactory.Create(MaxLength, Radius, _surfaceOffset, _obstacleLayers);
        _tracking = new CableTracking(_path, _cableEnd, _obstacleLayers);
    }

    private void Awake()
    {
        _anchorPosition = _startAnchor.position;

        _cableViews = GetComponents<ICableView>();
        HideViews();

        _cableEnd.Bind(this);
    }

    private void OnDisable()
    {
        if (State != CableState.Inactive)
            ResetCable();
    }

    private void FixedUpdate()
    {
        if (State == CableState.Returning)
            AdvanceReturn(Time.fixedDeltaTime);
        else
            TrackEnd();

        if (State != CableState.Inactive)
            _tracking.FinishPhysicsStep();
    }

    private void LateUpdate()
    {
        // The last physics step this frame may have advanced a MovePosition or a mount.
        TrackEnd();

        if (State != CableState.Inactive)
            RefreshViews();
    }

    public bool TryBegin(ICableButton button)
    {
        if (isActiveAndEnabled == false || State != CableState.Inactive || button == null)
            return false;

        _path.Reset(_anchorPosition);

        Button = button;
        State = CableState.Held;

        _cableEnd.SetMode(State);
        _cableEnd.Place(_anchorPosition);
        _cableEnd.gameObject.SetActive(true);

        RefreshViews();

        return true;
    }

    public bool TryCarry(IInventoryContainer inventory, Transform mount)
    {
        if (CanAttach(mount) == false || _attachments.TryCarry(_cableEnd, inventory, mount) == false)
            return false;

        Attach(CableState.Carried);

        return true;
    }

    public bool TryDock(ICableSocket socket)
    {
        if (socket == null)
            return false;

        Transform mount = socket.ConnectionPoint;

        if (CanAttach(mount) == false || _attachments.TryDock(this, socket, mount) == false)
            return false;

        Attach(CableState.Connected);

        return true;
    }

    public bool TryGrab()
    {
        if ((State != CableState.Carried && State != CableState.Connected) ||
            _attachments.HasDestination(this) == false)
            return false;

        TrackMountPosition();

        if (TryReturnIfOutsideReach())
            return false;

        bool carried = State == CableState.Carried;

        if (_tracking.TryGetGrabPosition(carried, PlaneZ, out Vector3 position, out bool recover) == false)
            return false;

        if (_attachments.TryDetachForGrab(this) == false)
            return false;

        if (recover)
            _tracking.RecoverAt(position);

        State = CableState.Held;
        _cableEnd.SetMode(State);
        _cableEnd.Place(position);

        RefreshViews();

        return true;
    }

    public void ReturnToSource()
    {
        if (State == CableState.Inactive || State == CableState.Returning)
            return;

        if (State == CableState.Held && Tracking == RopeTrackingState.Following)
            _tracking.TrackFreeEnd(_cableEnd.Rigidbody.position, ReconnectDistance);
        else if (Tracking == RopeTrackingState.Following &&
                 (State == CableState.Carried || State == CableState.Connected) && _attachments.HasDestination(this))
            TrackMountPosition();

        State = CableState.Returning;
        _attachments.Release(this);
        _tracking.Reset();

        _cableEnd.SetMode(State);
        _cableEnd.Place(AtCablePlane(_path.Tip));

        if (_path.Length <= 0f)
            ResetCable();
        else
            RefreshViews();
    }

    internal Vector2 GetAllowedPosition(Vector2 target)
    {
        if (State != CableState.Held)
            return _cableEnd.Rigidbody.position;

        return _tracking.GetAllowedPosition(target);
    }

    private void HideViews()
    {
        foreach (ICableView view in _cableViews)
            view.Hide();
    }

    private void ResetCable()
    {
        State = CableState.Inactive;
        _tracking.Reset();

        _attachments.Release(this);
        Button = null;

        if (_cableEnd != null)
            _cableEnd.Deactivate(_anchorPosition);

        HideViews();
    }

    private void AdvanceReturn(float deltaTime)
    {
        _path.Retract(_reelSpeed * deltaTime);
        _cableEnd.transform.position = AtCablePlane(_path.Tip);

        // Tip can coincide with the origin while there are still loops to reel in.
        if (_path.Length <= 0f)
            ResetCable();
    }

    private void TrackEnd()
    {
        if (State == CableState.Inactive || State == CableState.Returning)
            return;

        if (State == CableState.Held)
        {
            _tracking.TrackFreeEnd(_cableEnd.Rigidbody.position, ReconnectDistance);

            return;
        }

        if (_attachments.HasDestination(this) == false)
        {
            ReturnToSource();

            return;
        }

        TrackMountPosition();
        TryReturnIfOutsideReach();
    }

    private void TrackMountPosition()
        => _tracking.TrackMount(_attachments.Mount.position, State == CableState.Carried, ReconnectDistance);

    private bool TryReturnIfOutsideReach()
    {
        if (State != CableState.Carried || Tracking != RopeTrackingState.Blocked ||
            _attachments.IsWithinReach(_path.Tip))
            return false;

        ReturnToSource();

        return true;
    }

    private void Attach(CableState state)
    {
        Transform mount = _attachments.Mount;
        Vector3 destination = mount.position;

        _tracking.Attach(destination, state == CableState.Carried);
        State = state;

        _cableEnd.SetMode(State);
        _cableEnd.Place(mount, destination);

        RefreshViews();
    }

    private void RefreshViews()
    {
        CableViewData data = new(this);

        foreach (ICableView view in _cableViews)
            view.Refresh(data);
    }

    private bool CanAttach(Transform mount)
        => State == CableState.Held && Tracking == RopeTrackingState.Following && _tracking.CanMount(mount);

    private Vector3 AtCablePlane(Vector2 position)
        => new(position.x, position.y, _anchorPosition.z);
}
