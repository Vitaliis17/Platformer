using R3;
using UnityEngine;
using Zenject;

[RequireComponent(typeof(Rigidbody2D))]
[DefaultExecutionOrder(200)]
public class Player : MonoBehaviour, IPlayerMovementInput, IFallState, IHavePosition, IMovable, IMovableEvents, IVelocitySetter
{
    [Inject(Id = IdNames.Horizontal)] private ITransportable _horizontalMover;
    [Inject(Id = IdNames.Vertical)] private ITransportable _verticalMover;

    [Inject] private IJumpable _jumper;

    [Inject(Id = IdNames.Movement)] private IHaveMultiplier _velocityData;
    [Inject(Id = IdNames.Jumping)] private IHaveMultiplier _jumpVelocityData;
    [Inject(Id = TriggerNames.GroundChecker)] private IHaveTriggerEvent _groundChecker;
    [Inject(Id = TriggerNames.Ladder)] private IHaveTriggerEvent _ladderMap;
    [Inject] private IInventoryContainer _inventory;
    [InjectOptional] private IContainer _hand;
    [InjectOptional] private IZoneChecker _interactionZone;
    [Inject] private ICableMovement _cableMovement;

    private readonly Subject<Unit> _isHorizontalMoved = new();
    private readonly Subject<Unit> _isVerticalMoved = new();

    private readonly Subject<Unit> _isJumped = new();

    private Rigidbody2D _rigidbody;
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
        if (_rigidbody == null || _cableMovement.RequiresFixedStep(FindCarriedCable()))
            return;

        Vector2 velocity = ConsumeMovement(isLadder);
        _rigidbody.linearVelocity = LimitHeldMovement(velocity, _groundChecker.HaveTriggered(), Time.fixedDeltaTime);
    }

    public void ReadHorizontalInput(float horizontal)
        => _horizontalInput = horizontal;

    public void RequestJump(bool allowGroundJump)
    {
        ICable cable = FindCarriedCable();

        if (cable == null)
        {
            if (allowGroundJump)
            {
                Jump();
            }

            return;
        }

        if (allowGroundJump || (_groundChecker.HaveTriggered() == false && cable.IsTaut))
            _cableMovement.QueueJump(cable, allowGroundJump);
    }

    private void FixedUpdate()
    {
        ICable cable = FindCarriedCable();

        if (_cableMovement.RequiresFixedStep(cable) == false)
            return;

        bool ladder = _ladderMap.HaveTriggered();
        float step = Time.fixedDeltaTime;

        CableMovementFrame frame = new()
        {
            Cable = cable,
            Mount = _rigidbody.position + (Vector2)(_inventory.ConnectionPoint.position - transform.position),
            DriveVelocity = ConsumeMovement(ladder),
            BodyVelocity = _rigidbody.linearVelocity,
            GravityDelta = Physics2D.gravity * (_rigidbody.gravityScale * step),
            HorizontalInput = _horizontalInput,
            JumpSpeed = _jumpVelocityData.Multiplier,
            DeltaTime = step,
            Grounded = _groundChecker.HaveTriggered(),
            OnLadder = ladder
        };

        Vector2 velocity = _cableMovement.Step(frame, out bool jumped);
        _rigidbody.linearVelocity = LimitHeldMovement(velocity, frame.Grounded, step);

        if (jumped)
            _isJumped.OnNext(Unit.Default);
    }

    private Vector2 LimitHeldMovement(Vector2 velocity, bool grounded, float step)
    {
        if (!grounded || _interactionZone == null || _hand == null || _hand.IsEmpty() ||
            _hand.Get() is not ICableHandle handle || handle.Cable is not ICable cable ||
            cable.State != CableState.Held || !cable.IsTaut)
            return velocity;

        Vector2 origin = Position;
        Vector2 end = cable.End.Rigidbody.position;
        float currentDistance = (origin - end).sqrMagnitude;
        velocity.x = CableMovementController.LimitHorizontal(velocity.x, step, displacement =>
        {
            Vector2 next = origin + Vector2.right * displacement;
            return _interactionZone.IsInside(next, end) || (next - end).sqrMagnitude < currentDistance;
        });
        return velocity;
    }

    public bool IsFalling => _groundChecker.HaveTriggered() == false &&
        _ladderMap.HaveTriggered() == false && _rigidbody.linearVelocityY < 0f;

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
        if (_inventory.Peek() is not ICableHandle handle || handle is not Component component ||
            component == null || component.gameObject.activeInHierarchy == false ||
            component.transform.IsChildOf(_inventory.ConnectionPoint) == false)
            return null;

        ICable cable = handle.Cable;

        return cable is { State: CableState.Carried, Tracking: RopeTrackingState.Following, Path: not null }
            && _inventory.IsEqual(cable.End) ? cable : null;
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
