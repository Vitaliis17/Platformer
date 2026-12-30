using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Zenject;

public sealed class CableSwingTests
{
    private Scene _scene;
    private PhysicsScene2D _physics;
    private Player _player;
    private Rigidbody2D _body;
    private InventoryContainer _inventory;
    private Trigger _ground;
    private Trigger _ladder;
    private CableSwingTestHandle _carried;

    [SetUp]
    public void SetUp()
    {
        _scene = SceneManager.CreateScene(nameof(CableSwingTests), new CreateSceneParameters(LocalPhysicsMode.Physics2D));
        _physics = _scene.GetPhysicsScene2D();
        GameObject playerObject = Create("Player");
        _body = playerObject.AddComponent<Rigidbody2D>();
        _body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        playerObject.AddComponent<BoxCollider2D>();
        _player = playerObject.AddComponent<Player>();

        Transform mount = Create("Inventory").transform;
        mount.SetParent(playerObject.transform, false);
        mount.localPosition = new Vector3(0.35f, 0.65f, 0f);
        _inventory = mount.gameObject.AddComponent<InventoryContainer>();
        _ground = AddTrigger("Ground checker");
        _ladder = AddTrigger("Ladder checker");

        DiContainer container = new DiContainer();
        container.Bind<ITransportable>().WithId(IdNames.Horizontal).FromInstance(new TestMover(Vector2.right));
        container.Bind<ITransportable>().WithId(IdNames.Vertical).FromInstance(new TestMover(Vector2.up));
        container.Bind<IHaveMultiplier>().WithId(IdNames.Movement).FromInstance(new TestMultiplier(1f));
        container.Bind<IHaveMultiplier>().WithId(IdNames.Jumping).FromInstance(new TestMultiplier(6f));
        container.Bind<IHaveTriggerEvent>().WithId(TriggerNames.GroundChecker).FromInstance(_ground);
        container.Bind<IHaveTriggerEvent>().WithId(TriggerNames.Ladder).FromInstance(_ladder);
        container.Bind<IInventoryContainer>().FromInstance(_inventory);
        container.Bind<ICableMovement>().FromInstance(new CableMovementController());
        container.Bind<IJumpable>().FromInstance(new UnexpectedLegacyJump());
        container.Inject(_player);
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (_scene.IsValid())
            yield return SceneManager.UnloadSceneAsync(_scene);
    }

    [Test]
    public void FallingHangsFromOffsetMountThenSwingsAndReleasesWithMomentum()
    {
        Vector2 mount = _inventory.transform.position;
        Carry(mount + Vector2.up * 2f, 3f);

        for (int i = 0; i < 45; i++)
            Step();

        Assert.That((_carried.Tip - _carried.LastPivot).magnitude, Is.EqualTo(3f).Within(0.002f));
        Assert.That(_body.position.y, Is.EqualTo(-1f).Within(0.002f));
        Assert.That(_body.linearVelocity.magnitude, Is.LessThan(0.01f));

        for (int i = 0; i < 20; i++)
        {
            Step(input: 1f);
            Assert.That(_body.linearVelocity.magnitude, Is.LessThanOrEqualTo(12.01f));
            Assert.That(_carried.Length, Is.LessThanOrEqualTo(3.002f));
        }

        Vector2 momentum = _body.linearVelocity;
        Assert.That(momentum.x, Is.InRange(0.45f, 0.8f));
        Assert.That(momentum.y, Is.GreaterThan(0.01f));
        _player.RequestJump(allowGroundJump: false);
        Tick(input: -1f);

        Assert.That(_carried.State, Is.EqualTo(CableState.Returning));
        Assert.That(_inventory.IsEmpty(), Is.True);
        AssertVector(_body.linearVelocity, momentum);

        Simulate();
        Vector2 afterGravity = _body.linearVelocity;
        AssertVector(afterGravity, momentum + Physics2D.gravity * Time.fixedDeltaTime);
        Tick(input: -1f);
        AssertVector(_body.linearVelocity, afterGravity + Vector2.left * (8f * Time.fixedDeltaTime));
    }

    [Test]
    public void AirborneJumpWithSlackKeepsCableAndAHandheldSecondCableIsIgnored()
    {
        Carry((Vector2)_inventory.transform.position + Vector2.up * 2f, 6f);
        CableSwingTestHandle handheld = Create("Second cable in hand").AddComponent<CableSwingTestHandle>();
        handheld.Configure(Vector2.zero, 0f);

        _player.RequestJump(allowGroundJump: false);
        _player.MoveHorizontal(3f);
        Step();

        Assert.That(_carried.State, Is.EqualTo(CableState.Carried));
        Assert.That(handheld.State, Is.EqualTo(CableState.Held));
        Assert.That(_body.linearVelocity.x, Is.EqualTo(3f).Within(0.001f));
    }

    [Test]
    public void ManualExtractionKeepsVelocityAndLandingRestoresNormalMovement()
    {
        Carry((Vector2)_inventory.transform.position, 20f);
        Step();
        Vector2 momentum = new Vector2(5f, -2f);
        _body.linearVelocity = momentum;

        Assert.That(_carried.TryGrab(), Is.True);
        _player.SetVelocity(false);
        Tick(input: -1f);
        AssertVector(_body.linearVelocity, momentum);

        Tick(input: -1f);
        AssertVector(_body.linearVelocity, momentum + Vector2.left * (8f * Time.fixedDeltaTime));

        BoxCollider2D groundContact = Create("Ground contact").AddComponent<BoxCollider2D>();
        _ground.SendMessage("OnTriggerEnter2D", groundContact);
        _player.MoveHorizontal(2f);
        Tick(input: -1f);
        Assert.That(_body.linearVelocity.x, Is.EqualTo(2f));

        _player.MoveHorizontal(-3f);
        _player.SetVelocity(false);
        Assert.That(_body.linearVelocity.x, Is.EqualTo(-3f));
    }

    [Test]
    public void ReplacingCableBeforePhysicsStepCancelsQueuedJump()
    {
        Vector2 mount = _inventory.transform.position;
        Carry(mount, 2f);
        BoxCollider2D ground = Create("Ground contact").AddComponent<BoxCollider2D>();
        _ground.SendMessage("OnTriggerEnter2D", ground);
        _player.RequestJump(true);

        Assert.That(_carried.TryGrab(), Is.True);
        Carry(mount, 2f);
        Tick();

        Assert.That(_body.linearVelocity.y, Is.Zero.Within(0.001f));
    }

    [Test]
    public void GroundJumpAddsNormalImpulseAndLadderStopsAtLength()
    {
        Vector2 mount = _inventory.transform.position;
        Carry(mount, 1f);
        BoxCollider2D contact = Create("Trigger contact").AddComponent<BoxCollider2D>();
        _ground.SendMessage("OnTriggerEnter2D", contact);
        _player.RequestJump(allowGroundJump: true);
        Tick();
        Assert.That(_body.linearVelocity.y, Is.EqualTo(6f).Within(0.001f));
        Assert.That(_carried.State, Is.EqualTo(CableState.Carried));

        _ground.SendMessage("OnTriggerExit2D", contact);
        _ladder.SendMessage("OnTriggerEnter2D", contact);
        _body.gravityScale = 0f;
        _body.transform.position = Vector2.up;
        Physics2D.SyncTransforms();
        _carried.CommitActualMount();
        _player.MoveVertical(4f);
        _player.RequestJump(allowGroundJump: false);
        Tick();
        Assert.That(_body.linearVelocity.y, Is.Zero.Within(0.001f));
        Assert.That(_carried.State, Is.EqualTo(CableState.Carried));

        _player.MoveVertical(-4f);
        Tick();
        Assert.That(_body.linearVelocity.y, Is.EqualTo(-4f).Within(0.001f));
    }

    [Test]
    public void DynamicBodyStillStopsAtTheWallWithASlackCable()
    {
        Carry((Vector2)_inventory.transform.position, 10f);
        _body.gravityScale = 0f;
        GameObject wall = Create("Wall");
        wall.transform.position = new Vector2(1f, 0f);
        wall.AddComponent<BoxCollider2D>().size = new Vector2(0.2f, 5f);
        Physics2D.SyncTransforms();

        for (int i = 0; i < 12; i++)
        {
            _player.MoveHorizontal(12f);
            Step();
        }

        Assert.That(_body.position.x, Is.InRange(0.2f, 0.42f));
        Assert.That(_carried.Length, Is.LessThan(1f));
    }

    [Test]
    public void WithoutCableTheLegacySetterConsumesMoverDeltaAndPreservesVerticalSpeed()
    {
        _body.linearVelocity = new Vector2(9f, -4f);
        _player.MoveHorizontal(3f);
        Tick(input: -1f);
        AssertVector(_body.linearVelocity, new Vector2(9f, -4f));

        _player.SetVelocity(false);
        AssertVector(_body.linearVelocity, new Vector2(3f, -4f));
        _player.SetVelocity(false);
        AssertVector(_body.linearVelocity, new Vector2(0f, -4f));

        _player.MoveVertical(2f);
        _player.SetVelocity(true);
        AssertVector(_body.linearVelocity, new Vector2(0f, 2f));
    }

    [Test]
    public void BlockedCableKeepsSlotAndReleasesMomentum()
    {
        Carry((Vector2)_inventory.transform.position + Vector2.up, 1f);
        Tick();
        Vector2 flight = new Vector2(4f, -3f);
        _body.linearVelocity = flight;
        _carried.Tracking = RopeTrackingState.Blocked;
        Tick();
        AssertVector(_body.linearVelocity, flight);
        Assert.That(_inventory.IsEqual(_carried.End), Is.True);
    }

    private void Carry(Vector2 pivot, float radius)
    {
        _carried = Create("Carried cable").AddComponent<CableSwingTestHandle>();
        _carried.Configure(pivot, radius);
        Assert.That(_carried.TryCarry(_inventory, _inventory.transform), Is.True);
    }

    private void Step(float input = 0f)
    {
        Tick(input);
        Simulate();

        if (_carried.State == CableState.Carried)
            _carried.CommitActualMount();
    }

    private void Tick(float input = 0f)
    {
        _player.ReadHorizontalInput(input);
        _player.SendMessage("FixedUpdate");
    }

    private void Simulate()
        => Assert.That(_physics.Simulate(Time.fixedDeltaTime), Is.True);

    private GameObject Create(string name)
    {
        GameObject instance = new GameObject(name);
        SceneManager.MoveGameObjectToScene(instance, _scene);
        return instance;
    }

    private Trigger AddTrigger(string name)
    {
        GameObject instance = Create(name);
        instance.transform.position = Vector2.one * 100f;
        instance.AddComponent<BoxCollider2D>().isTrigger = true;
        return instance.AddComponent<Trigger>();
    }

    private static void AssertVector(Vector2 actual, Vector2 expected)
        => Assert.That((actual - expected).magnitude, Is.LessThan(0.001f));

    private sealed class TestMover : ITransportable
    {
        private readonly Vector2 _axis;
        private Vector2 _delta;

        public TestMover(Vector2 axis) => _axis = axis;
        public void SetDelta(float direction) => _delta = _axis * direction;

        public Vector2 TransferDelta()
        {
            Vector2 value = _delta;
            _delta = Vector2.zero;
            return value;
        }
    }

    private sealed class TestMultiplier : IHaveMultiplier
    {
        public TestMultiplier(float value) => Multiplier = value;
        public float Multiplier { get; }
    }

    private sealed class UnexpectedLegacyJump : IJumpable
    {
        public void Jump() => Assert.Fail("Cable-controlled jumps must be resolved within the fixed step.");
    }
}

public sealed class CableSwingTestHandle : MonoBehaviour, ICableHandle, ITransferable, ICable, ICablePath
{
    private IInventoryContainer _inventory;
    private Transform _mount;

    public ICable Cable => this;
    public ICablePath Path => this;
    public ITransferable End => this;

    public ITransferable OnPointerPress()
        => TryGrab() ? this : null;
    public Rigidbody2D Rigidbody { get; private set; }
    public Vector2 Position => transform.position;
    public Vector2 Tip { get; private set; }
    public Vector2 LastPivot { get; private set; }
    public float FreeRadius { get; private set; }
    public float Length => Vector2.Distance(Tip, LastPivot);
    public float RemainingLength => Mathf.Max(0f, FreeRadius - Length);
    public bool IsTaut => RemainingLength <= 0.001f;
    public float MaxLength => FreeRadius;
    public CableState State { get; private set; } = CableState.Held;
    public RopeTrackingState Tracking { get; set; } = RopeTrackingState.Following;
    public IReadOnlyList<Vector2> Points => throw new NotSupportedException();
    public ICableButton Button => null;
    public float ReconnectDistance => 0f;
    public float Radius => 0f;
    public float PlaneZ => 0f;

    public void Configure(Vector2 pivot, float radius)
    {
        Rigidbody = gameObject.AddComponent<Rigidbody2D>();
        Rigidbody.gravityScale = 0f;
        LastPivot = pivot;
        FreeRadius = radius;
    }

    public bool TryCarry(IInventoryContainer inventory, Transform mount)
    {
        if (!inventory.IsEmpty())
            return false;

        _inventory = inventory;
        _mount = mount;
        _inventory.TrySet(this);
        State = CableState.Carried;
        CommitActualMount();
        return true;
    }

    public void CommitActualMount() => Tip = _mount.position;

    public bool TryGrab()
    {
        if (State != CableState.Carried)
            return false;

        _inventory.TryExtract(this);
        State = CableState.Held;
        return true;
    }

    public void ReturnToSource()
    {
        Assert.That(TryGrab(), Is.True);
        State = CableState.Returning;
    }

    public CableMove Evaluate(Vector2 target, bool commit)
    {
        Assert.That(commit, Is.False);
        Vector2 radial = target - LastPivot;
        bool limited = radial.sqrMagnitude > FreeRadius * FreeRadius;
        return new CableMove(LastPivot + Vector2.ClampMagnitude(radial, FreeRadius), false, limited);
    }

    public Vector2 GetAllowedPosition(Vector2 targetPosition) => Evaluate(targetPosition, false).Position;
    public void Reset(Vector2 origin) => throw new NotSupportedException();
    public void Retract(float distance) => throw new NotSupportedException();
    public bool TryBegin(ICableButton button) => throw new NotSupportedException();
    public bool TryDock(ICableSocket socket) => throw new NotSupportedException();
    public void TurnOnTrigger() => throw new NotSupportedException();
    public void TurnOffTrigger() => throw new NotSupportedException();
    public void DisablePhysics() => throw new NotSupportedException();
    public void EnablePhysics() => throw new NotSupportedException();
}
