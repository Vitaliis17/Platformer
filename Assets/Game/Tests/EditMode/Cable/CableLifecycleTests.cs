using System;
using R3;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Zenject;
using Object = UnityEngine.Object;

public sealed class CableLifecycleTests
{
    private readonly List<GameObject> _objects = new();
    private PathFactory _factory;
    private Origin _player;
    private Rope _rope;
    private CableEnd _end;
    private ICableHandle _handle;
    private RecordingView _view;
    private Button _button;

    [SetUp]
    public void SetUp()
    {
        _factory = new PathFactory();
        _button = new Button();
        _player = new Origin();
        (_rope, _end, _view) = CreateRope(Vector3.zero, player: _player);
        _handle = _end;
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = _objects.Count - 1; i >= 0; i--)
            if (_objects[i] != null)
                Object.DestroyImmediate(_objects[i]);

        _objects.Clear();
    }

    [Test]
    public void PointerPressGivesGrabsAndRecallsTheSameEnd()
    {
        GameObject source = CreateObject("pickup", Vector3.zero);
        source.AddComponent<BoxCollider2D>();
        InteractiveButton button = source.AddComponent<InteractiveButton>();
        RopePickup pickup = source.AddComponent<RopePickup>();
        SetField(pickup, "_rope", _rope);
        SetField(pickup, "_button", button);

        Inventory inventory = new();
        Transform mount = CreateObject("slot", Vector3.right).transform;

        Assert.That(pickup.OnPointerPress(), Is.SameAs(_end));
        Assert.That(_rope.Button, Is.SameAs(button));
        Assert.That(_rope.TryCarry(inventory, mount), Is.True);
        Assert.That(_end.OnPointerPress(), Is.SameAs(_end));
        Assert.That(inventory.ExtractionCount, Is.EqualTo(1));
        Assert.That(_rope.TryCarry(inventory, mount), Is.True);

        Assert.That(pickup.OnPointerPress(), Is.Null);
        Assert.That(inventory.IsEmpty(), Is.True);
        Assert.That(_rope.State, Is.EqualTo(CableState.Returning));
    }

    [Test]
    public void InactiveEndIsBoundAndPreparedBeforeFirstActivation()
    {
        Assert.That(_factory.Paths.Count, Is.EqualTo(1));
        Assert.That(_end.gameObject.activeSelf, Is.False);
        Assert.That(_handle.Cable, Is.SameAs(_rope));
        Assert.That(_end.Rigidbody, Is.Not.Null);
        Assert.That(_end.Rigidbody.simulated, Is.False);
        Assert.That(_rope.Path, Is.Null);
        Assert.That(_view.Hidden, Is.True);

        Assert.That(_rope.TryBegin(_button), Is.True);
        Assert.That(_rope.TryBegin(new Button()), Is.False);
        Assert.That(_rope.State, Is.EqualTo(CableState.Held));
        Assert.That(_rope.Button, Is.SameAs(_button));
        Assert.That(_rope.Path.Points, Is.EqualTo(new[] { Vector2.zero }));
        Assert.That(_rope.Path.Length, Is.Zero);
        Assert.That(_end.Position, Is.EqualTo(Vector2.zero));
        Assert.That(_end.gameObject.activeSelf, Is.True);
        Assert.That(_end.Rigidbody.bodyType, Is.EqualTo(RigidbodyType2D.Kinematic));
        Assert.That(_end.Rigidbody.simulated, Is.True);
        Assert.That(_view.Hidden, Is.False);
    }

    [Test]
    public void BeginUsesExplicitAnchorAndItsPlane()
    {
        Transform anchor = CreateObject("anchor", new Vector3(3f, 4f, 5f)).transform;
        (Rope rope, CableEnd end, _) = CreateRope(Vector3.zero, anchor: anchor);

        Assert.That(rope.PlaneZ, Is.EqualTo(5f));
        Assert.That(rope.TryBegin(_button), Is.True);
        Assert.That(end.transform.position, Is.EqualTo(anchor.position));
        Assert.That(rope.Path.Tip, Is.EqualTo((Vector2)anchor.position));
    }

    [Test]
    public void PreviewLimitsLengthAndActualPositionOwnsFollowingRoute()
    {
        Begin();
        TestPath path = _factory.Paths[0];
        path.Preview = target => target.x > _rope.MaxLength
            ? new CableMove(new Vector2(_rope.MaxLength, 0f), false, true)
            : new CableMove(target, false, false);

        Vector2 requested = new(_rope.MaxLength + 1f, 0f);
        Assert.That(_handle.GetAllowedPosition(requested), Is.EqualTo(new Vector2(_rope.MaxLength, 0f)));
        Assert.That(path.Commits, Is.Zero);
        Assert.That(_end.Position, Is.EqualTo(Vector2.zero));

        MoveEnd(new Vector2(_rope.MaxLength, 0f));
        Assert.That(_rope.IsTaut, Is.True);
        int commits = path.Commits;
        Invoke(_rope, "FixedUpdate");
        Invoke(_rope, "LateUpdate");
        Assert.That(path.Commits, Is.EqualTo(commits));

        MoveEnd(new Vector2(_rope.MaxLength - 1f, 0f));
        Assert.That(_rope.IsTaut, Is.False);
        Assert.That(path.RemainingLength, Is.EqualTo(1f));
    }

    [Test]
    public void BlockedFreezesTipAndReconnectsOnlyWithProximityClearanceAndLength()
    {
        Begin();
        TestPath path = _factory.Paths[0];
        Vector2 tip = new(1f, 0f);
        MoveEnd(tip);
        Vector2 far = new(3f, 0f);
        path.Preview = _ => new CableMove(tip, true, false);

        Assert.That(_handle.GetAllowedPosition(far), Is.EqualTo(far));
        Assert.That(_rope.Tracking, Is.EqualTo(RopeTrackingState.Blocked));
        Invoke(_rope, "LateUpdate");
        Assert.That(_rope.Tracking, Is.EqualTo(RopeTrackingState.Blocked));

        int commits = path.Commits;
        path.Preview = target => new CableMove(target, false, false);
        MoveEnd(far);
        Assert.That(_rope.Tracking, Is.EqualTo(RopeTrackingState.Blocked));
        Assert.That(_handle.GetAllowedPosition(new Vector2(5f, 4f)), Is.EqualTo(new Vector2(5f, 4f)));
        Assert.That(path.Tip, Is.EqualTo(tip));
        Assert.That(path.Commits, Is.EqualTo(commits));

        Vector2 near = new(1.2f, 0f);
        path.Preview = _ => new CableMove(tip, true, false);
        MoveEnd(near);
        Assert.That(_rope.Tracking, Is.EqualTo(RopeTrackingState.Blocked));

        path.Preview = target => new CableMove(target, false, true);
        MoveEnd(near);
        Assert.That(_rope.Tracking, Is.EqualTo(RopeTrackingState.Blocked));
        Assert.That(path.Commits, Is.EqualTo(commits));

        path.Preview = target => new CableMove(target, false, false);
        MoveEnd(near);
        Assert.That(_rope.Tracking, Is.EqualTo(RopeTrackingState.Following));
        Assert.That(path.Tip, Is.EqualTo(near));
    }

    [Test]
    public void BlockedRejectsBothAttachmentsAndReturnsFromSavedTip()
    {
        Begin();
        Vector2 safeTip = new(4f, 0f);
        MoveEnd(safeTip);
        _factory.Paths[0].Preview = _ => new CableMove(safeTip, true, false);
        _handle.GetAllowedPosition(new Vector2(6f, 0f));
        MoveEnd(new Vector2(6f, 0f));
        Transform mount = CreateObject("mount", new Vector3(6f, 0f)).transform;
        Inventory inventory = new Inventory();
        Socket socket = new Socket(mount);

        Assert.That(_rope.TryCarry(inventory, mount), Is.False);
        Assert.That(_rope.TryDock(socket), Is.False);
        Assert.That(inventory.SetCalls, Is.Zero);
        Assert.That(socket.ConnectCalls, Is.Zero);
        _rope.ReturnToSource();

        Assert.That(_end.Position, Is.EqualTo(safeTip));
        Assert.That(_rope.Tracking, Is.EqualTo(RopeTrackingState.Following));
        Assert.That(_rope.State, Is.EqualTo(CableState.Returning));
        Assert.That(_end.Rigidbody.simulated, Is.False);
        Assert.That(_rope.TryGrab(), Is.False);
        Assert.That(_rope.TryBegin(_button), Is.False);
    }

    [Test]
    public void OccupiedOrUnreachableDestinationsLeaveRouteAndOccupancyIntact()
    {
        Begin();
        TestPath path = _factory.Paths[0];
        MoveEnd(new Vector2(1f, 0f));
        Vector2 tip = path.Tip;
        int commits = path.Commits;
        Transform mount = CreateObject("mount", new Vector3(2f, 0f)).transform;
        Inventory inventory = new Inventory();
        Socket socket = new Socket(mount, accept: false);

        (_, CableEnd other, _) = CreateRope(new Vector3(3f, 0f));
        inventory.Set(other);
        Assert.That(_rope.TryCarry(inventory, mount), Is.False);
        Assert.That(inventory.IsEqual(other), Is.True);
        Assert.That(inventory.SetCalls, Is.EqualTo(1));
        inventory.TryExtract(other);

        path.Preview = target => new CableMove(target, false, true);
        Assert.That(_rope.TryCarry(inventory, mount), Is.False);
        Assert.That(_rope.TryDock(socket), Is.False);

        path.Preview = target => new CableMove(target - Vector2.right, false, false);
        Assert.That(_rope.TryCarry(inventory, mount), Is.False);
        Assert.That(_rope.TryDock(socket), Is.False);
        Assert.That(socket.ConnectCalls, Is.Zero);

        path.Preview = target => new CableMove(target, false, false);
        Assert.That(_rope.TryDock(socket), Is.False);
        Assert.That(socket.ConnectCalls, Is.EqualTo(1));
        Assert.That(path.Commits, Is.EqualTo(commits));
        Assert.That(path.Tip, Is.EqualTo(tip));
        Assert.That(_rope.State, Is.EqualTo(CableState.Held));
        Assert.That(_end.Position, Is.EqualTo(tip));
        Assert.That(inventory.IsEmpty(), Is.True);
    }

    [Test]
    public void RefusedExtractionPreservesAttachmentUntilNextGrab()
    {
        Begin();
        Inventory inventory = new() { AllowExtraction = false };
        Transform mount = CreateObject("mount", Vector3.right).transform;
        Assert.That(_rope.TryCarry(inventory, mount), Is.True);

        Assert.That(_end.OnPointerPress(), Is.Null);
        Invoke(_rope, "LateUpdate");

        Assert.That(_rope.State, Is.EqualTo(CableState.Carried));
        Assert.That(_end.transform.parent, Is.EqualTo(mount));
        Assert.That(inventory.Peek(), Is.SameAs(_end));
        Assert.That(inventory.ExtractionCount, Is.Zero);

        inventory.AllowExtraction = true;
        Assert.That(_end.OnPointerPress(), Is.SameAs(_end));
        Assert.That(inventory.ExtractionCount, Is.EqualTo(1));
        Assert.That(_rope.State, Is.EqualTo(CableState.Held));
    }

    [Test]
    public void CarriedCrossingFreezesTipAndGrabKeepsContainerPosition()
    {
        Begin();
        Transform home = _end.transform.parent;
        Transform mount = CreateObject("mount", new Vector3(2f, 0f)).transform;
        Inventory inventory = new Inventory();

        Assert.That(_rope.TryCarry(inventory, mount), Is.True);
        Assert.That(_rope.State, Is.EqualTo(CableState.Carried));
        Assert.That(inventory.SetCalls, Is.EqualTo(1));
        Assert.That(_end.transform.parent, Is.SameAs(mount));
        Assert.That(_end.Position, Is.EqualTo((Vector2)mount.position));
        Assert.That(_end.GetComponent<Collider2D>().isTrigger, Is.True);

        mount.position = new Vector3(3f, 0f);
        _factory.Paths[0].Preview = _ => new CableMove(new Vector2(2.5f, 0f), true, false);
        Invoke(_rope, "LateUpdate");
        Assert.That(_rope.Tracking, Is.EqualTo(RopeTrackingState.Blocked));
        _factory.Paths[0].Preview = target => new CableMove(target, false, false);
        Invoke(_rope, "LateUpdate");
        Assert.That(_rope.Path.Tip, Is.EqualTo(new Vector2(2.5f, 0f)));
        Assert.That(_end.Position, Is.EqualTo((Vector2)mount.position));

        Assert.That(_rope.TryGrab(), Is.True);
        Assert.That(_rope.Tracking, Is.EqualTo(RopeTrackingState.Blocked));
        Assert.That(_end.Position, Is.EqualTo((Vector2)mount.position));
        Assert.That(_rope.TryGrab(), Is.False);
        Assert.That(inventory.ExtractionCount, Is.EqualTo(1));
        Assert.That(inventory.IsEmpty(), Is.True);
        Assert.That(_rope.State, Is.EqualTo(CableState.Held));
        Assert.That(_end.transform.parent, Is.SameAs(home));
        Assert.That(_end.Rigidbody.bodyType, Is.EqualTo(RigidbodyType2D.Kinematic));
        Assert.That(_end.GetComponent<Collider2D>().isTrigger, Is.False);
    }

    [Test]
    public void DockClaimsOnlyFreeSocketAndDisconnectsExactlyOncePerAttachment()
    {
        Begin();
        Transform point = CreateObject("connection", new Vector3(3f, 0f)).transform;
        Socket socket = new Socket(point);
        (Rope other, _, _) = CreateRope(new Vector3(1f, 0f));
        Assert.That(other.TryBegin(new Button()), Is.True);

        Assert.That(_rope.TryDock(socket), Is.True);
        Assert.That(socket.ButtonAtConnection, Is.SameAs(_button));
        Assert.That(_rope.State, Is.EqualTo(CableState.Connected));
        Assert.That(_end.transform.parent, Is.SameAs(point));
        Assert.That(other.TryDock(socket), Is.False);
        Assert.That(socket.Occupant, Is.SameAs(_rope));
        Assert.That(socket.ConnectCalls, Is.EqualTo(1));

        Assert.That(_rope.TryGrab(), Is.True);
        Assert.That(socket.Occupant, Is.Null);
        Assert.That(socket.DisconnectCalls, Is.EqualTo(1));
        Assert.That(_rope.TryDock(socket), Is.True);
        _rope.ReturnToSource();
        _rope.ReturnToSource();
        Assert.That(socket.DisconnectCalls, Is.EqualTo(2));
        Assert.That(socket.Occupant, Is.Null);
        Assert.That(_rope.Button, Is.SameAs(_button));
    }

    [Test]
    public void RecallLeavesOtherCableAndPlayerVelocityAlone()
    {
        Begin();
        GameObject player = CreateObject("player", new Vector3(3f, 0f));
        Rigidbody2D playerBody = player.AddComponent<Rigidbody2D>();
        playerBody.linearVelocity = new Vector2(2f, 7f);
        Transform mount = CreateObject("inventory mount", player.transform.position).transform;
        mount.SetParent(player.transform);
        Inventory inventory = new Inventory();
        Assert.That(_rope.TryCarry(inventory, mount), Is.True);

        (Rope other, CableEnd otherEnd, RecordingView otherView) = CreateRope(new Vector3(10f, 0f));
        Button otherButton = new Button();
        Assert.That(other.TryBegin(otherButton), Is.True);
        Assert.That(other.Path, Is.Not.SameAs(_rope.Path));

        _rope.ReturnToSource();
        _rope.ReturnToSource();
        Assert.That(inventory.ExtractionCount, Is.EqualTo(1));
        Assert.That(inventory.IsEmpty(), Is.True);
        Assert.That(playerBody.linearVelocity, Is.EqualTo(new Vector2(2f, 7f)));
        Assert.That(other.State, Is.EqualTo(CableState.Held));
        Assert.That(other.Button, Is.SameAs(otherButton));
        Assert.That(otherEnd.Position, Is.EqualTo(new Vector2(10f, 0f)));
        Assert.That(otherView.Hidden, Is.False);
    }

    [Test]
    public void ReleaseTracksRecentHeldMotionAndReelsInAtConstantSpeed()
    {
        Begin();
        _end.Rigidbody.position = new Vector2(6f, 0f);
        _rope.ReturnToSource();

        Assert.That(_rope.State, Is.EqualTo(CableState.Returning));
        Assert.That(_end.Position, Is.EqualTo(new Vector2(6f, 0f)));
        Invoke(_rope, "AdvanceReturn", 0.125f);
        Assert.That(_end.Position, Is.EqualTo(new Vector2(4f, 0f)));
        Invoke(_rope, "AdvanceReturn", 0.125f);
        Assert.That(_end.Position, Is.EqualTo(new Vector2(2f, 0f)));
        Invoke(_rope, "AdvanceReturn", 0.125f);
        Assert.That(_rope.State, Is.EqualTo(CableState.Inactive));
        Assert.That(_end.Position, Is.EqualTo(Vector2.zero));
    }

    [Test]
    public void ReturnFollowsRecordedSegmentsEvenWhenTipStartsAtSource()
    {
        Begin();
        TestPath path = _factory.Paths[0];
        path.SetRoute(Vector2.zero, new Vector2(2f, 0f), new Vector2(2f, 2f), Vector2.zero,
            new Vector2(2f, 0f), new Vector2(2f, 2f), Vector2.zero);
        int commits = path.Commits;

        _rope.ReturnToSource();
        Assert.That(_rope.State, Is.EqualTo(CableState.Returning));
        Assert.That(_end.Position, Is.EqualTo(Vector2.zero));
        Vector2 lastCorner = new(2f, 2f);
        float diagonal = lastCorner.magnitude;
        Invoke(_rope, "AdvanceReturn", diagonal / 16f);
        Assert.That(Vector2.Distance(_end.Position, lastCorner), Is.LessThan(0.001f));
        Invoke(_rope, "AdvanceReturn", 1f / 16f);
        Assert.That(_end.Position, Is.EqualTo(new Vector2(2f, 1f)));
        Assert.That(path.Commits, Is.EqualTo(commits));
        Invoke(_rope, "AdvanceReturn", 1f);
        Assert.That(_rope.State, Is.EqualTo(CableState.Inactive));
        Assert.That(_rope.Button, Is.Null);
        Assert.That(_rope.Path, Is.Null);
        Assert.That(_end.gameObject.activeSelf, Is.False);
        Assert.That(_view.Hidden, Is.True);

        Assert.That(_rope.TryBegin(new Button()), Is.True);
        Assert.That(_rope.Path.Points, Is.EqualTo(new[] { Vector2.zero }));
        Assert.That(_factory.Paths.Count, Is.EqualTo(1));
    }

    [Test]
    public void DisablingSourceResetsDestinationAndVisuals()
    {
        Begin();
        Transform mount = CreateObject("mount", new Vector3(2f, 0f)).transform;
        Inventory inventory = new Inventory();
        Assert.That(_rope.TryCarry(inventory, mount), Is.True);

        Invoke(_rope, "OnDisable");
        Assert.That(inventory.IsEmpty(), Is.True);
        Assert.That(_rope.State, Is.EqualTo(CableState.Inactive));
        Assert.That(_rope.Button, Is.Null);
        Assert.That(_rope.Path, Is.Null);
        Assert.That(_view.Hidden, Is.True);
        Assert.That(_end.gameObject.activeSelf, Is.False);
        Object.DestroyImmediate(mount.gameObject);
        Assert.That(_rope.TryBegin(_button), Is.True);
    }

    [Test]
    public void DisabledSourceRetainsEndAfterSocketDestruction()
    {
        Begin();
        Transform mount = CreateObject("socket", Vector3.right).transform;
        Socket socket = new Socket(mount);
        Assert.That(_rope.TryDock(socket), Is.True);

        Invoke(_rope, "OnDisable");
        Assert.That(socket.Occupant, Is.Null);
        Object.DestroyImmediate(mount.gameObject);
        Assert.That(_rope.TryBegin(_button), Is.True);
    }

    [Test]
    public void RoundEndCanBeGrabbedBesideObstacleCorner()
    {
        (Rope rope, CableEnd end, RecordingView _) = CreateRope(Vector3.zero, true);
        end.transform.localScale = Vector3.one * 2f;
        Transform mount = CreateObject("mount", Vector3.right).transform;
        GameObject obstacle = CreateObject("corner", mount.position + new Vector3(0.85f, 0.85f));
        obstacle.layer = 9;
        obstacle.AddComponent<BoxCollider2D>().size = Vector2.one * 0.1f;
        Assert.That(rope.TryBegin(_button), Is.True);
        Physics2D.SyncTransforms();
        Assert.That(rope.TryCarry(new Inventory(), mount), Is.True);
        Assert.That(rope.TryGrab(), Is.True);
        Assert.That(end.transform.position, Is.EqualTo(mount.position));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void BlockedCarryReturnsOutsideRadiusOrReconnectsNearTip(bool leave)
    {
        Begin();
        Inventory inventory = new Inventory();
        Transform mount = CreateObject("mount", Vector3.right).transform;
        _player.Position = Vector2.left;

        Assert.That(_rope.TryCarry(inventory, mount), Is.True);
        TestPath path = _factory.Paths[0];
        path.Preview = _ => new CableMove(Vector2.right * 2f, true, false);
        mount.position = Vector3.right * 3f;
        Invoke(_rope, "LateUpdate");
        Assert.That(_rope.Tracking, Is.EqualTo(RopeTrackingState.Blocked));
        Assert.That(inventory.ExtractionCount, Is.Zero);
        mount.position = Vector3.right * 2.05f;
        Invoke(_rope, "LateUpdate");
        Assert.That(_rope.Tracking, Is.EqualTo(RopeTrackingState.Blocked));

        if (leave)
        {
            _player.Position = Vector2.left * 2f;
            Invoke(_rope, "LateUpdate");
            Assert.That(_rope.State, Is.EqualTo(CableState.Returning));
            Assert.That(inventory.ExtractionCount, Is.EqualTo(1));
            Assert.That(_rope.Path.Tip, Is.EqualTo(Vector2.right * 2f));
        }
        else
        {
            path.Preview = target => new CableMove(target, false, false);
            Invoke(_rope, "LateUpdate");
            Assert.That(_rope.Tracking, Is.EqualTo(RopeTrackingState.Following));
            Assert.That(_rope.Path.Tip, Is.EqualTo((Vector2)mount.position));
        }
    }

    private sealed class Origin : IHavePosition
    {
        public Vector2 Position { get; set; }
    }

    private void Begin() => Assert.That(_rope.TryBegin(_button), Is.True);

    private void MoveEnd(Vector2 position)
    {
        _end.transform.position = position;
        _end.Rigidbody.position = position;
        Invoke(_rope, "LateUpdate");
    }

    private (Rope, CableEnd, RecordingView) CreateRope(Vector3 origin, bool roundEnd = false,
        Transform anchor = null, Origin player = null)
    {
        GameObject source = CreateObject("source", origin);
        GameObject endObject = CreateObject("end", origin + Vector3.right);
        endObject.transform.SetParent(source.transform);
        endObject.SetActive(false);

        if (roundEnd)
            endObject.AddComponent<CircleCollider2D>().radius = 0.5f;
        else
            endObject.AddComponent<BoxCollider2D>();

        CableEnd end = endObject.AddComponent<CableEnd>();
        RecordingView view = source.AddComponent<RecordingView>();
        Rope rope = source.AddComponent<Rope>();
        Transform border = CreateObject("interaction border", origin).transform;
        border.localScale = Vector3.one * 3f;

        SetField(rope, "_startAnchor", anchor ?? source.transform);
        SetField(rope, "_cableEnd", end);
        InjectRope(rope, border, player ?? new Origin { Position = origin });
        Invoke(rope, "Awake");
        return (rope, end, view);
    }

    private void InjectRope(Rope rope, Transform border, IHavePosition player)
    {
        DiContainer container = new();
        InteractableObjectsInstaller installer = border.gameObject.AddComponent<InteractableObjectsInstaller>();

        container.Inject(installer);
        installer.InstallBindings();
        container.Rebind<ICablePathFactory>().FromInstance(_factory);
        container.Bind<IZoneChecker>().FromInstance(new ZoneChecker(border));
        container.Bind<IHavePosition>().FromInstance(player);
        container.Inject(rope);
    }

    private GameObject CreateObject(string name, Vector3 position)
    {
        GameObject gameObject = new GameObject(name);
        gameObject.transform.position = position;
        _objects.Add(gameObject);
        return gameObject;
    }

    private static void SetField(Component target, string name, object value)
        => target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

    private static void Invoke(Rope rope, string name, params object[] args) =>
        typeof(Rope).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(rope, args);

    public sealed class RecordingView : MonoBehaviour, ICableView
    {
        public bool Hidden { get; private set; }

        public void Refresh(in CableViewData cable) => Hidden = false;
        public void Hide() => Hidden = true;
    }

    private sealed class Button : ICableButton
    {
        public bool IsPressed => true;
        public Observable<bool> PressedChanged => Observable.Empty<bool>();
    }

    private sealed class Inventory : IInventoryContainer
    {
        private ITransferable _item;
        public int SetCalls { get; private set; }
        public bool AllowExtraction { get; set; } = true;
        public int ExtractionCount { get; private set; }

        public Transform ConnectionPoint => null;
        public bool Contains(Vector2 point) => false;
        public ITransferable Peek() => _item;

        public bool TrySet(ITransferable item)
        {
            if (IsEmpty() == false)
                return false;

            Set(item);

            return true;
        }

        public bool IsEmpty() => _item == null;
        public bool IsEqual(ITransferable item) => ReferenceEquals(_item, item);

        public void Set(ITransferable item)
        {
            SetCalls++;
            _item = item;
        }

        public bool TryExtract(ITransferable expected)
        {
            if (AllowExtraction == false || _item == null || IsEqual(expected) == false)
                return false;

            ExtractionCount++;
            _item = null;
            expected.Rigidbody.bodyType = RigidbodyType2D.Dynamic;

            return true;
        }
    }

    private sealed class Socket : ICableSocket
    {
        private readonly bool _accept;

        public Socket(Transform connectionPoint, bool accept = true)
        {
            ConnectionPoint = connectionPoint;
            _accept = accept;
        }

        public bool Contains(Vector2 point) => false;
        public Transform ConnectionPoint { get; }
        public ICable Occupant { get; private set; }
        public ICableButton ButtonAtConnection { get; private set; }
        public int ConnectCalls { get; private set; }
        public int DisconnectCalls { get; private set; }

        public bool TryConnect(ICable cable)
        {
            ConnectCalls++;

            if (!_accept || Occupant != null)
                return false;

            Occupant = cable;
            ButtonAtConnection = cable.Button;
            return true;
        }

        public void Disconnect(ICable cable)
        {
            DisconnectCalls++;

            if (ReferenceEquals(Occupant, cable))
                Occupant = null;
        }
    }

    private sealed class PathFactory : ICablePathFactory
    {
        public readonly List<TestPath> Paths = new();

        public ICablePath Create(float maxLength, float radius, float surfaceOffset, LayerMask obstacles)
        {
            TestPath path = new TestPath(maxLength);
            Paths.Add(path);
            return path;
        }
    }

    private sealed class TestPath : ICablePath
    {
        private readonly float _maxLength;
        private readonly List<Vector2> _points = new();

        public TestPath(float maxLength) => _maxLength = maxLength;

        public Func<Vector2, CableMove> Preview = target => new CableMove(target, false, false);
        public int Commits { get; private set; }
        public IReadOnlyList<Vector2> Points => _points;
        public Vector2 Tip => _points[_points.Count - 1];
        public Vector2 LastPivot => _points.Count > 1 ? _points[_points.Count - 2] : Tip;
        public float RemainingLength => Mathf.Max(0f, _maxLength - Length);
        public float FreeRadius => RemainingLength + Vector2.Distance(LastPivot, Tip);

        public float Length
        {
            get
            {
                float length = 0f;

                for (int i = 1; i < _points.Count; i++)
                    length += Vector2.Distance(_points[i - 1], _points[i]);

                return length;
            }
        }

        public void Reset(Vector2 origin) => SetRoute(origin);

        public void SetRoute(params Vector2[] points)
        {
            _points.Clear();
            _points.AddRange(points);
        }

        public CableMove Evaluate(Vector2 target, bool commit)
        {
            CableMove move = Preview(target);

            if (commit)
            {
                Commits++;

                if (_points.Count == 1)
                    _points.Add(move.Position);
                else
                    _points[_points.Count - 1] = move.Position;
            }

            return move;
        }

        public void Retract(float distance)
        {
            while (_points.Count > 1)
            {
                float segment = Vector2.Distance(Tip, LastPivot);

                if (segment > distance)
                {
                    _points[_points.Count - 1] = Vector2.MoveTowards(Tip, LastPivot, distance);
                    return;
                }

                distance -= segment;
                _points.RemoveAt(_points.Count - 1);
            }
        }
    }
}
