using UnityEngine;
using Zenject;

[DefaultExecutionOrder(100)]
[RequireComponent(typeof(LineRenderer))]
public sealed class Rope : MonoBehaviour, ICable
{
    private const float PositionTolerance = 0.001f;

    // Keep the prototype's serialized references until the scene is migrated.
    [SerializeField, HideInInspector] private Transform _ropeNodePrefab;
    [SerializeField] private Transform _startAnchor;
    [SerializeField] private CableEnd _cableEnd;
    [SerializeField, Min(0.01f)] private float _ropeLength = 30f;
    [SerializeField] private LayerMask _obstacleLayers = 1 << 9;
    [SerializeField, Min(0.01f)] private float _radius = 0.05f;
    [SerializeField, Min(0f)] private float _surfaceOffset = 0.01f;
    [SerializeField, Min(0.1f)] private float _reelSpeed = 16f;
    [SerializeField, Min(0f)] private float _reconnectDistance = 0.3f;
    [SerializeField, HideInInspector] private float _tighteningSpeed = 18f;

    private ICablePathFactory _pathFactory;
    [InjectOptional] private IZoneChecker _zone;
    [InjectOptional] private IHavePosition _player;
    private ICablePath _path;
    private ICableView[] _views;
    private IInventoryContainer _inventory;
    private ICableSocket _socket;
    private Transform _mount;
    private Transform _homeParent;
    private Vector3 _origin;
    private Vector2 _positionBeforeBlocking;
    private bool _awaitingHeldStep;
    private Vector2? _safeCarriedPosition;
    private bool _recoveringFromObstacle;
    private bool _ownsEnd;
    private bool _reportedConfigurationError;

    public CableState State { get; private set; }
    public RopeTrackingState Tracking { get; private set; }
    public ICableButton Button { get; private set; }
    public ITransferable End => _cableEnd;
    public ICablePath Path => State == CableState.Inactive ? null : _path;
    public float MaxLength => _ropeLength;
    public float ReconnectDistance => _reconnectDistance;
    public float Radius => _radius;
    public float PlaneZ => State == CableState.Inactive ? Anchor.position.z : _origin.z;
    public bool IsTaut => Path != null && Tracking == RopeTrackingState.Following &&
                          Path.RemainingLength <= PositionTolerance;

    private Transform Anchor => _startAnchor != null ? _startAnchor : transform;

    [Inject]
    private void Construct([InjectOptional] ICablePathFactory pathFactory)
        => _pathFactory = pathFactory;

    private void Awake()
    {
        _views = GetComponents<ICableView>();
        GetComponent<LineRenderer>().positionCount = 0;
        HideViews();

        if (_cableEnd == null || transform.IsChildOf(_cableEnd.transform) || !_cableEnd.TryBind(this))
            return;

        _ownsEnd = true;
        _homeParent = _cableEnd.transform.parent;
        _cableEnd.gameObject.SetActive(false);
    }

    public bool TryBegin(ICableButton button)
    {
        if (!isActiveAndEnabled || State != CableState.Inactive)
            return false;

        if (!_ownsEnd || _cableEnd == null || _pathFactory == null)
            return RejectConfiguration();

        if (!IsAvailable(button))
            return false;

        _path ??= _pathFactory.Create(MaxLength, Radius, _surfaceOffset, _obstacleLayers);

        if (_path == null)
            return RejectConfiguration();

        _origin = Anchor.position;
        _path.Reset(_origin);
        Button = button;
        Tracking = RopeTrackingState.Following;
        State = CableState.Held;
        _cableEnd.SetMode(State);
        _cableEnd.Place(_homeParent, _origin);
        _cableEnd.gameObject.SetActive(true);
        RefreshViews();
        return true;
    }

    public bool TryCarry(IInventoryContainer inventory, Transform mount)
    {
        if (!CanAttach || !IsAvailable(inventory) || !IsValidMount(mount) || !inventory.IsEmpty())
            return false;

        Vector3 destination = mount.position;

        if (!Reaches(_path.Evaluate(destination, false), destination))
            return false;

        inventory.Set(_cableEnd);

        if (!inventory.IsEqual(_cableEnd))
            return false;

        _inventory = inventory;
        Attach(CableState.Carried, mount, destination);
        return true;
    }

    public bool TryDock(ICableSocket socket)
    {
        if (!CanAttach || !IsAvailable(socket) || IsAvailable(socket.Occupant))
            return false;

        Transform mount = socket.ConnectionPoint;

        if (!IsValidMount(mount))
            return false;

        Vector3 destination = mount.position;

        if (!Reaches(_path.Evaluate(destination, false), destination) || !socket.TryConnect(this))
            return false;

        _socket = socket;
        Attach(CableState.Connected, mount, destination);
        return true;
    }

    public bool TryGrab()
    {
        if ((State != CableState.Carried && State != CableState.Connected) ||
            !HasDestination() || _cableEnd == null)
            return false;

        TrackMountPosition();

        if (ReturnIfOutsideReach())
            return false;

        Vector3 position = _cableEnd.transform.position;
        bool needsRecovery = State == CableState.Carried &&
            _cableEnd.OverlapsObstacle(position, _obstacleLayers);

        if (needsRecovery)
        {
            Vector2 safe = _safeCarriedPosition ?? _path.Tip;

            if (_cableEnd.OverlapsObstacle(safe, _obstacleLayers) ||
                !Reaches(_path.Evaluate(safe, false), safe))
                return false;

            position = AtCablePlane(safe);
            _path.Evaluate(safe, true);
            Tracking = RopeTrackingState.Following;
        }

        _recoveringFromObstacle = needsRecovery;
        ReleaseDestination();
        State = CableState.Held;
        _cableEnd.SetMode(State);
        _cableEnd.Place(_homeParent, position);
        RefreshViews();
        return true;
    }

    public void ReturnToSource()
    {
        if (State == CableState.Inactive || State == CableState.Returning)
            return;

        if (State == CableState.Held && Tracking == RopeTrackingState.Following && _cableEnd != null)
            TrackFreeEnd(_cableEnd.Rigidbody.position);
        else if (Tracking == RopeTrackingState.Following &&
                 (State == CableState.Carried || State == CableState.Connected) && HasDestination())
            TrackMountPosition();

        State = CableState.Returning;
        ReleaseDestination();
        Tracking = RopeTrackingState.Following;

        if (_cableEnd != null)
        {
            _cableEnd.SetMode(State);
            _cableEnd.Place(_homeParent, AtCablePlane(_path.Tip));
        }

        if (_cableEnd == null || _path.Length <= 0f)
            ResetCable();
        else
            RefreshViews();
    }

    internal Vector2 GetAllowedPosition(Vector2 target)
    {
        if (State != CableState.Held)
            return _cableEnd.Rigidbody.position;

        if (Tracking == RopeTrackingState.Blocked)
            return target;

        CableMove preview = _path.Evaluate(target, false);

        if (_recoveringFromObstacle)
        {
            if (preview.HitObstacle || _cableEnd.OverlapsObstacle(preview.Position, _obstacleLayers))
                return _cableEnd.Rigidbody.position;

            _recoveringFromObstacle = false;
        }

        if (!preview.HitObstacle)
            return preview.Position;

        _path.Evaluate(target, true);
        Debug.Log(Tracking);

        Tracking = RopeTrackingState.Blocked;
        _positionBeforeBlocking = _cableEnd.Rigidbody.position;
        _awaitingHeldStep = true;
        return target;
    }

    private void FixedUpdate()
    {
        if (State == CableState.Returning)
            AdvanceReturn(Time.fixedDeltaTime);
        else
            TrackEnd();

        _awaitingHeldStep = false;
    }

    private void LateUpdate()
    {
        if (State == CableState.Inactive)
            return;

        // The last physics step this frame may have advanced a MovePosition or a mount.
        TrackEnd();

        if (State != CableState.Inactive)
            RefreshViews();
    }

    private void TrackEnd()
    {
        if (State == CableState.Inactive || State == CableState.Returning)
            return;

        if (_cableEnd == null)
        {
            ResetCable();
            return;
        }

        if (State == CableState.Held)
        {
            TrackFreeEnd(_cableEnd.Rigidbody.position);
            return;
        }

        if (!HasDestination())
        {
            ReturnToSource();
            return;
        }

        TrackMountPosition();
        ReturnIfOutsideReach();
    }

    private bool ReturnIfOutsideReach()
    {
        if (State != CableState.Carried || Tracking != RopeTrackingState.Blocked ||
            _zone == null || _player == null || _zone.IsInside(_player.Position, _path.Tip))
            return false;

        ReturnToSource();
        return true;
    }

    private void TrackMountPosition()
    {
        Vector2 position = _mount.position;

        if (State == CableState.Carried)
            TrackFreeEnd(position);
        else if (!position.Equals(_path.Tip))
            _path.Evaluate(position, true);

        if (State == CableState.Carried && Tracking == RopeTrackingState.Following &&
            !_cableEnd.OverlapsObstacle(position, _obstacleLayers) &&
            (position - _path.Tip).sqrMagnitude <= PositionTolerance * PositionTolerance)
            _safeCarriedPosition = position;
    }

    private void TrackFreeEnd(Vector2 position)
    {
        if (Tracking == RopeTrackingState.Blocked)
        {
            // Input can request a crossing before physics has moved the handle.
            if (_awaitingHeldStep && position.Equals(_positionBeforeBlocking))
                return;

            if ((position - _path.Tip).sqrMagnitude > ReconnectDistance * ReconnectDistance ||
                !Reaches(_path.Evaluate(position, false), position))
                return;

            _path.Evaluate(position, true);
            Tracking = RopeTrackingState.Following;
        }
        else if (!position.Equals(_path.Tip) && _path.Evaluate(position, true).HitObstacle)
        {
            Tracking = RopeTrackingState.Blocked;
        }
    }

    private void AdvanceReturn(float deltaTime)
    {
        if (_cableEnd == null)
        {
            ResetCable();
            return;
        }

        _path.Retract(_reelSpeed * deltaTime);
        _cableEnd.transform.position = AtCablePlane(_path.Tip);

        // Tip can coincide with the origin while there are still loops to reel in.
        if (_path.Length <= 0f)
            ResetCable();
    }

    private bool CanAttach => State == CableState.Held && Tracking == RopeTrackingState.Following &&
                              _cableEnd != null;

    private bool IsValidMount(Transform mount) => mount != null && !mount.IsChildOf(_cableEnd.transform);

    private bool HasDestination() => _mount != null && (State == CableState.Carried
        ? IsAvailable(_inventory) && _inventory.IsEqual(_cableEnd)
        : IsAvailable(_socket) && ReferenceEquals(_socket.Occupant, this));

    private void Attach(CableState state, Transform mount, Vector3 destination)
    {
        _safeCarriedPosition = null;
        _recoveringFromObstacle = false;
        _path.Evaluate(destination, true);
        _mount = mount;
        State = state;
        _cableEnd.SetMode(State);
        _cableEnd.Place(mount, destination);

        if (State == CableState.Carried && !_cableEnd.OverlapsObstacle(destination, _obstacleLayers))
            _safeCarriedPosition = destination;

        RefreshViews();
    }

    private void ReleaseDestination()
    {
        IInventoryContainer inventory = _inventory;
        ICableSocket socket = _socket;
        _inventory = null;
        _socket = null;
        _mount = null;

        if (IsAvailable(inventory) && inventory.IsEqual(_cableEnd))
            inventory.Get();

        if (IsAvailable(socket) && ReferenceEquals(socket.Occupant, this))
            socket.Disconnect(this);
    }

    private void ResetCable()
    {
        _safeCarriedPosition = null;
        _recoveringFromObstacle = false;
        State = CableState.Inactive;
        Tracking = RopeTrackingState.Following;
        _awaitingHeldStep = false;
        ReleaseDestination();
        Button = null;
        _path?.Reset(_origin);

        if (_ownsEnd && _cableEnd != null)
        {
            _cableEnd.SetMode(State);

            _cableEnd.gameObject.SetActive(false);

            RestoreEndParent();
        }

        HideViews();
    }

    private async void RestoreEndParent()
    {
        // Unity locks transforms while their hierarchy is being disabled.
        Transform parent = _cableEnd.transform.parent;

        if (parent == _homeParent)
        {
            _cableEnd.transform.position = _origin;
            return;
        }

        if (_homeParent != null && !_homeParent.gameObject.activeInHierarchy ||
            parent != null && !parent.gameObject.activeInHierarchy)
        {
            if (parent != null && parent.gameObject.activeInHierarchy)
                _cableEnd.transform.SetParent(null, true);

            await Awaitable.NextFrameAsync();

            if (this == null || _cableEnd == null || State != CableState.Inactive)
                return;
        }

        _cableEnd.Place(_homeParent, _origin);
    }

    private void OnDisable()
    {
        if (State != CableState.Inactive)
            ResetCable();
    }

    private Vector3 AtCablePlane(Vector2 position) => new(position.x, position.y, _origin.z);

    private void RefreshViews()
    {
        foreach (ICableView view in _views)
            if (IsAvailable(view))
                view.Refresh(this);
    }

    private void HideViews()
    {
        foreach (ICableView view in _views)
            if (IsAvailable(view))
                view.Hide();
    }

    private bool RejectConfiguration()
    {
        if (!_reportedConfigurationError)
        {
            _reportedConfigurationError = true;
            Debug.LogWarning("Rope requires its own CableEnd and an ICablePathFactory that creates a path.", this);
        }

        return false;
    }

    private static bool Reaches(CableMove move, Vector2 target) =>
        !move.HitObstacle && !move.LengthLimited &&
        (move.Position - target).sqrMagnitude <= PositionTolerance * PositionTolerance;

    private static bool IsAvailable(object dependency) =>
        dependency != null && (dependency is not Object unityObject || unityObject != null);

    // Compatibility for the prototype RopePickup until it calls ICable directly.
    public bool IsAttached => State != CableState.Inactive;

    public bool TryAttach(Transform attachment, Rigidbody2D carrier) =>
        attachment != null && carrier != null && TryBegin(GetComponentInParent<ICableButton>());

    public void Release() => ReturnToSource();
}
