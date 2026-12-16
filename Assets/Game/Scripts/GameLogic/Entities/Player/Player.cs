using System.Collections.Generic;
using R3;
using UnityEngine;
using Zenject;

[RequireComponent(typeof(Rigidbody2D))]
[DefaultExecutionOrder(200)]
public class Player : MonoBehaviour, IHavePosition, IMovable, IMovableEvents, IVelocitySetter
{
    [Inject(Id = IdNames.Horizontal)] private ITransportable _horizontalMover;
    [Inject(Id = IdNames.Vertical)] private ITransportable _verticalMover;

    [Inject] private IJumpable _jumper;

    [Inject(Id = IdNames.Movement)] private IHaveMultiplier _velocityData;
    [Inject(Id = IdNames.Jumping)] private IHaveMultiplier _jumpVelocityData;
    [Inject(Id = TriggerNames.GroundChecker)] private IHaveTriggerEvent _groundChecker;
    [Inject(Id = TriggerNames.Ladder)] private IHaveTriggerEvent _ladderMap;
    [Inject] private IInventoryContainer _inventory;
    [Inject] private CableMovementController _cableMovement;

    private readonly Subject<Unit> _isHorizontalMoved = new();
    private readonly Subject<Unit> _isVerticalMoved = new();

    private readonly Subject<Unit> _isJumped = new();

    private Rigidbody2D _rigidbody;
    private readonly List<ICableHandle> _inventoryHandles = new();
    private ICableHandle _cachedHandle;
    private ICable _jumpCable;
    private bool _allowGroundJump;
    private bool _wasCarrying;
    private bool _preserveAirMomentum;
    private float _horizontalInput;

    public Vector2 Position => transform.position;

    public Observable<Unit> IsHorizontalMoved => _isHorizontalMoved;
    public Observable<Unit> IsVerticalMoved => _isVerticalMoved;

    public Observable<Unit> IsJumped => _isJumped;

    private void Awake()
    {
        _rigidbody = GetComponent<Rigidbody2D>();

        _rigidbody.freezeRotation = true;
    }

    public void SetVelocity(bool isLadder)
    {
        if (_rigidbody == null || _wasCarrying || _preserveAirMomentum || FindCarriedCable() != null)
            return;

        _rigidbody.linearVelocity = ConsumeMovement(isLadder);
    }

    internal void ReadHorizontalInput(float horizontal)
        => _horizontalInput = horizontal;

    internal bool TryQueueCableJump(bool allowGroundJump)
    {
        ICable cable = FindCarriedCable();
        if (cable == null)
            return false;

        if (allowGroundJump || (!_groundChecker.HaveTriggered() && cable.IsTaut))
        {
            _jumpCable = cable;
            _allowGroundJump = allowGroundJump;
        }
        return true;
    }

    private void FixedUpdate()
    {
        ICable cable = FindCarriedCable();
        if (cable == null && !_wasCarrying && !_preserveAirMomentum)
            return;

        bool grounded = _groundChecker.HaveTriggered();
        bool ladder = _ladderMap.HaveTriggered();
        if (grounded)
            _preserveAirMomentum = false;

        bool justReleased = cable == null && _wasCarrying && !grounded;
        _wasCarrying = cable != null;
        _preserveAirMomentum |= justReleased;

        bool jumpRequested = cable != null && ReferenceEquals(cable, _jumpCable);
        bool groundJump = jumpRequested && grounded && _allowGroundJump;
        bool releaseRequested = jumpRequested && !_allowGroundJump;
        _jumpCable = null;

        float step = Time.fixedDeltaTime;
        Vector2 bodyVelocity = _rigidbody.linearVelocity;
        Vector2 velocity = ConsumeMovement(ladder);
        if (justReleased)
            velocity = bodyVelocity;
        else if (_preserveAirMomentum && !ladder)
            velocity = _cableMovement.ApplyAirControl(bodyVelocity, _horizontalInput, step);

        if (groundJump)
            velocity.y += _jumpVelocityData.Multiplier;

        if (cable != null)
        {
            Transform inventoryMount = ((InventoryContainer)_inventory).transform;
            Vector2 mount = _rigidbody.position + (Vector2)(inventoryMount.position - transform.position);
            Vector2 gravityDelta = Physics2D.gravity * (_rigidbody.gravityScale * step);
            velocity = _cableMovement.ConstrainVelocity(cable, mount, velocity, bodyVelocity,
                gravityDelta, _horizontalInput, !grounded && !ladder, releaseRequested, step, out bool loaded);

            _preserveAirMomentum |= loaded;
            if (loaded && releaseRequested)
            {
                cable.ReturnToSource();
                _wasCarrying = false;
            }
        }

        _rigidbody.linearVelocity = velocity;
        if (groundJump)
            _isJumped.OnNext(Unit.Default);
    }

    private Vector2 ConsumeMovement(bool isLadder)
    {
        float velocityX = _horizontalMover.TransferDelta().x;
        float velocityY = _verticalMover.TransferDelta().y;
        float multiplier = _velocityData.Multiplier;

        return new Vector2(velocityX * multiplier,
            isLadder ? velocityY * multiplier : _rigidbody.linearVelocityY);
    }

    private ICable FindCarriedCable()
    {
        if (_inventory is not InventoryContainer inventory || inventory == null || inventory.IsEmpty())
        {
            _cachedHandle = null;
            return null;
        }

        ICable cable = GetCarriedCable(_cachedHandle, inventory);
        if (cable != null)
            return cable;

        _cachedHandle = null;
        inventory.GetComponentsInChildren(false, _inventoryHandles);
        foreach (ICableHandle handle in _inventoryHandles)
        {
            cable = GetCarriedCable(handle, inventory);
            if (cable == null)
                continue;

            _cachedHandle = handle;
            break;
        }
        _inventoryHandles.Clear();
        return cable;
    }

    private static ICable GetCarriedCable(ICableHandle handle, InventoryContainer inventory)
    {
        if (handle is not Component component || component == null ||
            !component.gameObject.activeInHierarchy || !component.transform.IsChildOf(inventory.transform))
            return null;

        ICable cable = handle.Cable;
        return cable is { State: CableState.Carried, Tracking: RopeTrackingState.Following, Path: not null }
            && inventory.IsEqual(cable.End) ? cable : null;
    }

    public void MoveHorizontal(float direction)
    {
        _horizontalMover.SetDelta(direction);

        _isHorizontalMoved.OnNext(Unit.Default);
    }

    public void MoveVertical(float direction)
    {
        _verticalMover.SetDelta(direction);

        _isVerticalMoved.OnNext(Unit.Default);
    }

    public void Jump()
    {
        _jumper.Jump();

        _isJumped.OnNext(Unit.Default);
    }

    private void OnDestroy()
    {
        _isVerticalMoved?.Dispose();
        _isHorizontalMoved?.Dispose();
        _isJumped?.Dispose();
    }
}
