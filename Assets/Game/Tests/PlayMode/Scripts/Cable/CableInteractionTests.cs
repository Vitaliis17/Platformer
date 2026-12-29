using System;
using R3;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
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
        Items.Hit = cable.End;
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

public abstract class CableInputFixture
{
    private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
    private readonly List<GameObject> _objects = new();

    protected Container Hands;
    protected InteractionTestInventory Slot;
    protected InteractionTestRay<ITransferable> Items;
    protected InteractionTestRay<ICableSource> Sources;
    protected InteractionTestRay<ICableSocket> Sockets;
    protected InteractionTestRay<IInventoryContainer> Inventories;
    protected InteractionTestDrag Drag;
    private RaycastPresenter _presenter;

    [SetUp]
    public void SetUp()
    {
        Hands = new Container();
        Slot = CreateObject("Inventory").AddComponent<InteractionTestInventory>();
        Drag = new InteractionTestDrag();
        Items = new InteractionTestRay<ITransferable>();
        Sources = new InteractionTestRay<ICableSource>();
        Sockets = new InteractionTestRay<ICableSocket>();
        Inventories = new InteractionTestRay<IInventoryContainer>();

        _presenter = new RaycastPresenter();
        SetField("_container", Hands);
        SetField("_inventoryContainer", Slot);
        SetField("_transferableRaycaster", Items);
        SetField("_sourceRaycaster", Sources);
        SetField("_socketRaycaster", Sockets);
        SetField("_inventoryContainerRaycaster", Inventories);
        SetField("_transferator", Drag);
        SetField("_origin", new InteractionTestOrigin());
        Transform border = CreateObject("Zone").transform;
        border.localScale = Vector3.one * 5f;
        SetField("_zoneChecker", new ZoneChecker(border));
    }

    [TearDown]
    public void TearDown()
    {
        _presenter.Dispose();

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
        => typeof(RaycastPresenter).GetMethod("OnPressChanged", PrivateInstance).Invoke(_presenter, new object[] { value });

    protected void SampleDrag(Vector2 pixel)
        => typeof(RaycastPresenter).GetMethod("TransferHeld", PrivateInstance).Invoke(_presenter, new object[] { pixel });

    private void SetField(string name, object value)
        => typeof(RaycastPresenter).GetField(name, PrivateInstance).SetValue(_presenter, value);
}

public sealed class InteractionTestRay<T> : IRaycaster<T> where T : class
{
    public T Hit;
    public T Raycast() => Hit;
}

public sealed class InteractionTestOrigin : IHavePosition
{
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
    public CableState CableState => _cable.State;

    public bool TryTake(out ITransferable end)
    {
        bool started = _cable.TryBegin(_button);
        end = started ? _cable.End : null;

        return started;
    }

    public bool TryRecall()
    {
        _cable.ReturnToSource();

        return true;
    }
}

public sealed class InteractionTestSocket : ICableSocket
{
    public InteractionTestSocket(Transform connectionPoint) => ConnectionPoint = connectionPoint;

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
        _slot.Set(End);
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
        _slot?.Get();
        _slot = null;
        _socket?.Disconnect(this);
        _socket = null;
    }
}
