using System;
using R3;
using System.Collections;
using System.Collections.Generic;
using Zenject;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class CableInteractionTests : CableInputFixture
{
    [Test]
    public void SourceGivesPressedCableAndStartsDragOnTheSameGesture()
    {
        InteractionTestCable cable = CreateCable();
        GameObject sourceObject = cable.gameObject;
        sourceObject.AddComponent<BoxCollider2D>();
        InteractionTestButton button = sourceObject.AddComponent<InteractionTestButton>();
        Sources.Hit = new InteractionTestSource(cable, button);

        Assert.That(cable.EndBody.gameObject.activeSelf, Is.False);
        Press(true);
        Press(true);
        SampleDrag(new Vector2(20f, 0f));

        Assert.That(cable.BeginCalls, Is.EqualTo(1));
        Assert.That(cable.Button, Is.SameAs(button));
        Assert.That(button.IsPressed, Is.True);
        Assert.That(Hands.Get(), Is.SameAs(cable.End));
        Assert.That(Drag.Item, Is.SameAs(cable.End));
        Assert.That(Drag.Target, Is.EqualTo(new Vector2(5f, 0f)));
    }

    [Test]
    public void RejectedPressDoesNotBecomeASecondPressWhenThePlayerEntersRange()
    {
        InteractionTestCable cable = CreateCable();
        InteractionTestSource source = new InteractionTestSource(cable) { Position = Vector2.right * 6f };
        Sources.Hit = source;

        Press(true);
        source.Position = Vector2.zero;
        Press(true);
        Assert.That(cable.BeginCalls, Is.Zero);

        Press(false);
        Press(true);
        Assert.That(cable.BeginCalls, Is.EqualTo(1));
    }

    [Test]
    public void DistantSocketBlocksDirectHitOnItsNearbyEnd()
    {
        InteractionTestCable cable = BeginDrag();
        InteractionTestSocket socket = new(CreateObject("Socket").transform);
        Sockets.Hit = socket;
        Press(false);

        socket.ConnectionPoint.position = Vector2.right * 6f;
        Items.Hit = cable.End;
        Press(true);

        Assert.That(socket.Occupant, Is.SameAs(cable));
        Assert.That(cable.GrabCalls, Is.Zero);
        Assert.That(Hands.IsEmpty(), Is.True);
    }

    [Test]
    public void OnlyAReachedSocketTakesPriorityOverInventory()
    {
        InteractionTestCable cable = BeginDrag();
        InteractionTestSocket socket = new InteractionTestSocket(CreateObject("Socket").transform);
        MoveEnd(cable, new Vector2(2f, 0f));
        socket.ConnectionPoint.position = cable.End.Position;
        Sockets.Hit = socket;
        Inventories.Hit = Slot;

        Press(false);

        Assert.That(socket.Occupant, Is.SameAs(cable));
        Assert.That(cable.CarryCalls, Is.Zero);
        Assert.That(Slot.IsEmpty(), Is.True);

        Press(true);
        Assert.That(socket.Occupant, Is.Null);
        Assert.That(Hands.Get(), Is.SameAs(cable.End));
        Assert.That(cable.GrabCalls, Is.EqualTo(1));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void UnreachedOrOccupiedSocketReturnsCableWithoutFallback(bool occupied)
    {
        InteractionTestCable cable = BeginDrag();
        InteractionTestSocket socket = new InteractionTestSocket(CreateObject("Socket").transform);
        socket.ConnectionPoint.position = Vector2.right * 2;
        InteractionTestCable existing = occupied ? CreateCable() : null;

        if (occupied)
        {
            socket.TryConnect(existing);
            MoveEnd(cable, socket.ConnectionPoint.position);
        }

        Sockets.Hit = socket;
        Inventories.Hit = Slot;
        Press(false);

        Assert.That(cable.DockCalls, Is.Zero);
        Assert.That(cable.CarryCalls, Is.Zero);
        Assert.That(cable.ReturnCalls, Is.EqualTo(1));
        Assert.That(socket.Occupant, Is.SameAs(existing));
        Assert.That(Hands.IsEmpty(), Is.True);
    }

    [Test]
    public void BlockedDropReturnsOnceAndReturningEndCannotBeGrabbedOrMoved()
    {
        InteractionTestCable cable = BeginDrag();
        cable.Tracking = RopeTrackingState.Blocked;
        InteractionTestSocket socket = new InteractionTestSocket(CreateObject("Socket").transform);
        Sockets.Hit = socket;

        Press(false);
        Press(false);
        Items.Hit = cable.EndBody;
        Press(true);
        SampleDrag(Vector2.right);

        Assert.That(cable.ReturnCalls, Is.EqualTo(1));
        Assert.That(cable.DockCalls, Is.Zero);
        Assert.That(cable.GrabCalls, Is.Zero);
        Assert.That(cable.EndBody.EnablePhysicsCalls, Is.Zero);
        Assert.That(Hands.IsEmpty(), Is.True);
        Assert.That(Drag.Item, Is.Null);
    }

    [Test]
    public void SourceRecallsConnectedCableWithoutGivingAnEnd()
    {
        InteractionTestCable cable = BeginDrag();
        InteractionTestSocket socket = new InteractionTestSocket(CreateObject("Socket").transform);
        Sockets.Hit = socket;
        Press(false);
        Assert.That(socket.Occupant, Is.SameAs(cable));

        Sources.Hit = new InteractionTestSource(cable);
        Press(true);
        Press(true);

        Assert.That(socket.Occupant, Is.Null);
        Assert.That(cable.ReturnCalls, Is.EqualTo(1));
        Assert.That(Hands.IsEmpty(), Is.True);
    }

    [Test]
    public void ReleaseClearsHandsIfCableStateHasAlreadyChanged()
    {
        InteractionTestCable cable = BeginDrag();
        cable.ReturnToSource();

        SampleDrag(Vector2.right);
        Press(false);

        Assert.That(Drag.Item, Is.Null);
        Assert.That(cable.ReturnCalls, Is.EqualTo(1));
        Assert.That(Hands.IsEmpty(), Is.True);
    }

    [Test]
    public void FallingBeyondReachReturnsCableOnce()
    {
        InteractionTestCable cable = BeginDrag();
        MoveEnd(cable, Vector2.right * 6f);
        Origin.IsFalling = true;

        SampleDrag(Vector2.zero);
        Press(false);

        Assert.That(Hands.IsEmpty(), Is.True);
        Assert.That(cable.ReturnCalls, Is.EqualTo(1));
        Assert.That(Drag.Item, Is.Null);
    }

    [Test]
    public void DisposingPresenterDetachesInputAndLeavesSharedHandsUsable()
    {
        InteractionTestCable cable = CreateCable();
        Sources.Hit = new InteractionTestSource(cable);
        int changes = 0;
        using IDisposable subscription = Hands.Setted.Subscribe(_ => changes++);

        Presenter.Dispose();
        Press(true);
        Hands.Set(cable.End);

        Assert.That(cable.BeginCalls, Is.Zero);
        Assert.That(changes, Is.EqualTo(1));
    }

    [Test]
    public void PointerActionCanRunWithoutTakingAnItem()
    {
        PointerAction action = new();
        Items.Hit = action;

        Press(true);
        Press(true);
        Press(false);

        Assert.That(action.Calls, Is.EqualTo(1));
        Assert.That(Hands.IsEmpty(), Is.True);
    }

    private sealed class PointerAction : IPointerInteractable
    {
        public Vector2 Position => Vector2.zero;
        public int Calls { get; private set; }

        public ITransferable OnPointerPress()
        {
            Calls++;

            return null;
        }
    }

    [UnityTest]
    public IEnumerator TransferatorAppliesConstraintBeforePhysicsAndIgnoresReturningCable()
    {
        InteractionTestCable cable = BeginDrag();
        cable.EndBody.AllowedPosition = new Vector2(0.25f, 0f);
        Transferator<ITransferable> transferator = new Transferator<ITransferable>();

        transferator.Transfer(Vector2.right, cable.End);
        yield return new WaitForFixedUpdate();
        yield return null;

        Assert.That(cable.EndBody.ConstraintCalls, Is.EqualTo(1));
        Assert.That(cable.EndBody.Rigidbody.position.x, Is.EqualTo(0.25f).Within(0.001f));

        cable.ReturnToSource();
        transferator.Transfer(Vector2.left, cable.End);
        yield return new WaitForFixedUpdate();
        yield return null;

        Assert.That(cable.EndBody.ConstraintCalls, Is.EqualTo(1));
        Assert.That(cable.EndBody.Rigidbody.position.x, Is.EqualTo(0.25f).Within(0.001f));
    }
}

public abstract class CableInputFixture : ITouchReader, IHoldReader
{
    private Subject<bool> _press;
    private ReactiveProperty<Vector2> _pointer;
    protected InteractionTestOrigin Origin;

    private readonly List<GameObject> _objects = new();

    protected Container Hands;
    protected InteractionTestInventory Slot;
    protected InteractionTestRay<IPointerInteractable> Items;
    protected InteractionTestRay<ICableSource> Sources;
    protected InteractionTestRay<ICableSocket> Sockets;
    protected InteractionTestRay<IInventoryContainer> Inventories;
    protected InteractionTestDrag Drag;
    protected RaycastPresenter Presenter;

    [SetUp]
    public void SetUp()
    {
        Hands = new Container();
        Slot = CreateObject("Inventory").AddComponent<InteractionTestInventory>();
        Drag = new InteractionTestDrag();
        Items = new InteractionTestRay<IPointerInteractable>();
        Sources = new InteractionTestRay<ICableSource>();
        Sockets = new InteractionTestRay<ICableSocket>();
        Inventories = new InteractionTestRay<IInventoryContainer>();

        _press = new Subject<bool>();
        _pointer = new ReactiveProperty<Vector2>(Vector2.zero);
        Origin = new InteractionTestOrigin();
        Transform border = CreateObject("Zone").transform;
        border.localScale = Vector3.one * 5f;

        DiContainer container = new();
        RaycasterInstaller installer = CreateObject("Raycaster").AddComponent<RaycasterInstaller>();
        container.Inject(installer);
        installer.InstallBindings();

        container.Bind<ITouchReader>().FromInstance(this);
        container.Bind<IHoldReader>().FromInstance(this);
        container.Bind<IContainer>().FromInstance(Hands);
        container.Bind<IInventoryContainer>().FromInstance(Slot);
        container.Rebind<IRaycaster<IPointerInteractable>>().FromInstance(Items);
        container.Rebind<IRaycaster<ICableSource>>().FromInstance(Sources);
        container.Rebind<IRaycaster<ICableSocket>>().FromInstance(Sockets);
        container.Rebind<IRaycaster<IInventoryContainer>>().FromInstance(Inventories);
        container.Bind<ITransferator<ITransferable>>().FromInstance(Drag);
        container.Bind<IHavePosition>().FromInstance(Origin);
        container.Bind<IFallState>().FromInstance(Origin);
        container.Bind<IZoneChecker>().FromInstance(new ZoneChecker(border));

        Presenter = container.Instantiate<RaycastPresenter>();
        Presenter.Initialize();
    }

    public Observable<bool> PressChanged => _press;
    public ReadOnlyReactiveProperty<Vector2> HoldChanged => _pointer;

    [TearDown]
    public void TearDown()
    {
        Presenter.Dispose();
        _pointer.Dispose();
        _press.Dispose();
        Hands.Dispose();

        for (int index = _objects.Count - 1; index >= 0; index--)
        {
            if (_objects[index] != null)
                UnityEngine.Object.DestroyImmediate(_objects[index]);
        }

        _objects.Clear();
    }

    protected GameObject CreateObject(string name)
    {
        GameObject result = new GameObject(name);
        _objects.Add(result);
        return result;
    }

    protected InteractionTestCable CreateCable()
    {
        InteractionTestCable cable = CreateObject("Cable").AddComponent<InteractionTestCable>();
        GameObject end = CreateObject("End");
        end.AddComponent<Rigidbody2D>().bodyType = RigidbodyType2D.Kinematic;
        cable.EndBody = end.AddComponent<InteractionTestEnd>();
        cable.EndBody.Cable = cable;
        end.SetActive(false);
        return cable;
    }

    protected InteractionTestCable BeginDrag()
    {
        InteractionTestCable cable = CreateCable();
        Sources.Hit = new InteractionTestSource(cable);
        Press(true);
        Sources.Hit = null;
        return cable;
    }

    protected static void MoveEnd(InteractionTestCable cable, Vector2 position)
        => cable.EndBody.Rigidbody.position = position;

    protected void Press(bool value)
        => _press.OnNext(value);

    protected void SampleDrag(Vector2 pixel)
    {
        _pointer.Value = pixel;
        Presenter.FixedTick();
    }
}

public sealed class InteractionTestRay<T> : IRaycaster<T> where T : class
{
    public T Hit;
    public T Raycast() => Hit;
}

public sealed class InteractionTestOrigin : IHavePosition, IFallState
{
    public bool IsFalling { get; set; }
    public Vector2 Position => Vector2.zero;
}

public sealed class InteractionTestDrag : ITransferator<ITransferable>
{
    public ITransferable Item { get; private set; }
    public Vector2 Target { get; private set; }

    public Vector2 TranslatePixelPosition(Vector2 position) => position;

    public void Transfer(Vector2 position, ITransferable item)
    {
        Item = item;
        Target = position;
    }
}

public sealed class InteractionTestButton : MonoBehaviour, ICableButton
{
    public bool IsPressed => true;
    public Observable<bool> PressedChanged => Observable.Empty<bool>();
}

public sealed class InteractionTestSource : ICableSource
{
    private readonly ICable _cable;
    private readonly ICableButton _button;

    public InteractionTestSource(ICable cable, ICableButton button = null)
    {
        _cable = cable;
        _button = button;
    }

    public Vector2 Position { get; set; }
    public ITransferable OnPointerPress()
    {
        if (_cable.State == CableState.Inactive)
            return _cable.TryBegin(_button) ? _cable.End : null;

        _cable.ReturnToSource();

        return null;
    }
}

public sealed class InteractionTestSocket : ICableSocket
{
    public InteractionTestSocket(Transform connectionPoint) => ConnectionPoint = connectionPoint;

    public bool Contains(Vector2 point) => false;
    public Transform ConnectionPoint { get; }
    public ICable Occupant { get; private set; }

    public bool TryConnect(ICable cable)
    {
        if (Occupant != null)
            return false;

        Occupant = cable;
        return true;
    }

    public void Disconnect(ICable cable)
    {
        if (Occupant == cable)
            Occupant = null;
    }
}

public sealed class InteractionTestEnd : MonoBehaviour, ITransferable, ICableHandle
{
    public ITransferable OnPointerPress()
    {
        if (Cable.State != CableState.Carried && Cable.State != CableState.Connected)
            return null;

        return Cable.TryGrab() ? this : null;
    }

    public ICable Cable { get; set; }
    public Vector2 Position => Rigidbody.position;
    public Rigidbody2D Rigidbody => GetComponent<Rigidbody2D>();
    public Vector2 AllowedPosition { get; set; }
    public int ConstraintCalls { get; private set; }
    public int EnablePhysicsCalls { get; private set; }

    public Vector2 GetAllowedPosition(Vector2 targetPosition)
    {
        ConstraintCalls++;
        return AllowedPosition;
    }

    public void EnablePhysics() => EnablePhysicsCalls++;
    public void DisablePhysics() => Assert.Fail("The presenter must leave cable physics to the lifecycle.");
    public void TurnOnTrigger() => Assert.Fail("The presenter must leave cable colliders to the lifecycle.");
    public void TurnOffTrigger() => Assert.Fail("The presenter must leave cable colliders to the lifecycle.");
}

public sealed class InteractionTestCable : MonoBehaviour, ICable
{
    private IInventoryContainer _slot;
    private ICableSocket _socket;

    public InteractionTestEnd EndBody;
    public bool AllowCarry = true;
    public bool AllowGrab = true;
    public int BeginCalls { get; private set; }
    public int CarryCalls { get; private set; }
    public int DockCalls { get; private set; }
    public int GrabCalls { get; private set; }
    public int ReturnCalls { get; private set; }

    public CableState State { get; private set; }
    public RopeTrackingState Tracking { get; set; }
    public ICableButton Button { get; private set; }
    public ITransferable End => EndBody;
    public ICablePath Path => null;
    public float MaxLength => 30f;
    public float ReconnectDistance => 0.3f;
    public float Radius => 0.05f;
    public float PlaneZ => 0f;
    public bool IsTaut => false;

    public bool TryBegin(ICableButton button)
    {
        BeginCalls++;
        Button = button;
        EndBody.gameObject.SetActive(true);
        State = CableState.Held;
        return true;
    }

    public bool TryCarry(IInventoryContainer inventory, Transform mount)
    {
        CarryCalls++;

        if (!AllowCarry)
            return false;

        _slot = inventory;
        _slot.TrySet(End);
        State = CableState.Carried;
        return true;
    }

    public bool TryDock(ICableSocket socket)
    {
        DockCalls++;

        if (!socket.TryConnect(this))
            return false;

        _socket = socket;
        State = CableState.Connected;
        return true;
    }

    public bool TryGrab()
    {
        GrabCalls++;

        if (!AllowGrab)
            return false;

        ReleaseAttachment();
        State = CableState.Held;
        return true;
    }

    public void ReturnToSource()
    {
        ReturnCalls++;
        ReleaseAttachment();
        State = CableState.Returning;
    }

    private void ReleaseAttachment()
    {
        _slot?.TryExtract(End);
        _slot = null;
        _socket?.Disconnect(this);
        _socket = null;
    }
}
