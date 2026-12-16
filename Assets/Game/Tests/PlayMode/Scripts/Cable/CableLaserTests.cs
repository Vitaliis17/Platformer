using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Zenject;
using Object = UnityEngine.Object;

public class CableLaserTests
{
    private const float AnimationTime = 0.03f;
    private readonly List<Object> _objects = new();

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        for (int i = _objects.Count - 1; i >= 0; i--)
            Object.Destroy(_objects[i]);

        _objects.Clear();
        yield return null;
    }

    [UnityTest]
    public IEnumerator AppliesCurrentStateAndResetsImmediatelyOnDisconnect()
    {
        DiContainer container = CreateContainer();
        var normal = CreateLaser(container, inverse: false);
        var inverse = CreateLaser(container, inverse: true);
        var button = new CableButtonStub();
        var cable = new CableStub(button);
        yield return null;

        Assert.That(normal.Beam.enabled, Is.True);
        Assert.That(inverse.Beam.enabled, Is.False);
        Assert.That(normal.Socket.TryConnect(cable), Is.True);
        Assert.That(normal.Beam.enabled, Is.True);
        normal.Socket.Disconnect(cable);

        button.SetPressed(true);
        Assert.That(normal.Socket.TryConnect(cable), Is.True);
        Assert.That(normal.Beam.enabled, Is.False);
        normal.Socket.Disconnect(cable);
        Assert.That(normal.Beam.enabled, Is.True);
        Assert.That(button.SubscriberCount, Is.Zero);

        Assert.That(cable.TryDock(inverse.Socket), Is.True);
        Assert.That(inverse.Beam.enabled, Is.True);
        button.SetPressed(false);
        Assert.That(normal.Beam.enabled, Is.True);
        Assert.That(inverse.Beam.enabled, Is.False);
        button.SetPressed(true);
        Assert.That(normal.Beam.enabled, Is.True);
        cable.ReturnToSource();
        Assert.That(inverse.Beam.enabled, Is.False);
        Assert.That(inverse.Socket.Occupant, Is.Null);
        Assert.That(button.SubscriberCount, Is.Zero);
    }

    [UnityTest]
    public IEnumerator RejectsSecondCableAndKeepsIndependentPairs()
    {
        DiContainer container = CreateContainer();
        var first = CreateLaser(container, inverse: false);
        var second = CreateLaser(container, inverse: false);
        var firstButton = new CableButtonStub();
        var secondButton = new CableButtonStub();
        var firstCable = new CableStub(firstButton);
        var secondCable = new CableStub(secondButton);

        // A dock can run before the machine's Start.
        firstButton.SetPressed(true);
        Assert.That(first.Socket.TryConnect(firstCable), Is.True);
        Assert.That(first.Socket.TryConnect(firstCable), Is.False);
        Assert.That(first.Socket.TryConnect(secondCable), Is.False);
        Assert.That(second.Socket.TryConnect(secondCable), Is.True);
        yield return null;

        first.Socket.Disconnect(secondCable);
        Assert.That(first.Socket.Occupant, Is.SameAs(firstCable));
        Assert.That(firstButton.SubscriberCount, Is.EqualTo(1));
        Assert.That(secondButton.SubscriberCount, Is.EqualTo(1));
        Assert.That(first.Beam.enabled, Is.False);
        Assert.That(second.Beam.enabled, Is.True);

        secondButton.SetPressed(true);
        firstButton.SetPressed(false);
        Assert.That(first.Beam.enabled, Is.True);
        Assert.That(second.Beam.enabled, Is.False);
    }

    [UnityTest]
    public IEnumerator ReleasesSubscriptionsOnDisableAndSocketDestruction()
    {
        var laser = CreateLaser(CreateContainer(), inverse: true);
        var button = new CableButtonStub();
        var cable = new CableStub(button);
        button.SetPressed(true);
        yield return null;

        Assert.That(laser.Socket.TryConnect(cable), Is.True);
        laser.Socket.enabled = false;
        Assert.That(button.SubscriberCount, Is.Zero);
        Assert.That(laser.Socket.Occupant, Is.Null);
        Assert.That(laser.Beam.enabled, Is.False);
        Assert.That(laser.Socket.TryConnect(cable), Is.False);

        laser.Socket.enabled = true;
        Assert.That(laser.Socket.TryConnect(cable), Is.True);
        Assert.That(laser.Beam.enabled, Is.True);
        Object.Destroy(laser.Socket);
        yield return null;

        Assert.That(button.SubscriberCount, Is.Zero);
        Assert.That(laser.Beam.enabled, Is.False);
        button.SetPressed(false);
        button.SetPressed(true);
        Assert.That(laser.Beam.enabled, Is.False);
    }

    [UnityTest]
    public IEnumerator PhysicalButtonStaysPressedUntilItsLastContactIsGone()
    {
        DiContainer container = CreateContainer();
        InteractiveButton button = CreateButton(container);
        var laser = CreateLaser(container, inverse: false);
        var cable = new CableStub(button);
        var changes = new List<bool>();
        button.PressedChanged += changes.Add;
        yield return null;

        Vector2 position = button.transform.position;
        Rigidbody2D first = CreatePressingBody(position + Vector2.left * 0.3f);
        Rigidbody2D second = CreatePressingBody(position + Vector2.right * 0.3f);
        yield return AfterPhysicsStep();

        Assert.That(button.IsPressed, Is.True);
        Assert.That(laser.Beam.enabled, Is.True);
        Assert.That(laser.Socket.TryConnect(cable), Is.True);
        Assert.That(laser.Beam.enabled, Is.False);

        first.position += Vector2.left * 2;
        yield return AfterPhysicsStep();
        Assert.That(button.IsPressed, Is.True);
        Assert.That(laser.Beam.enabled, Is.False);

        second.simulated = false;
        yield return AfterPhysicsStep();
        Assert.That(button.IsPressed, Is.False);
        Assert.That(laser.Beam.enabled, Is.True);
        Assert.That(changes, Is.EqualTo(new[] { true, false }));
    }

    [UnityTest]
    public IEnumerator PreservesLegacyAnimationSignalsAndIgnoresThemInSocketMode()
    {
        DiContainer container = CreateContainer();
        InteractiveButton button = CreateButton(container);
        var legacyNormal = CreateLaser(container, inverse: false, hasSocket: false);
        var legacyInverse = CreateLaser(container, inverse: true, hasSocket: false);
        var cableNormal = CreateLaser(container, inverse: false);
        var cableInverse = CreateLaser(container, inverse: true);
        yield return WaitForAnimation();

        AssertScale(legacyNormal.Beam, 4);
        AssertScale(legacyInverse.Beam, 0);
        AssertScale(cableNormal.Beam, 4);
        AssertScale(cableInverse.Beam, 0);

        Rigidbody2D press = CreatePressingBody(button.transform.position);
        yield return AfterPhysicsStep();
        yield return WaitForAnimation();
        Assert.That(button.IsPressed, Is.True);
        AssertScale(legacyNormal.Beam, 0);
        AssertScale(legacyInverse.Beam, 4);
        AssertScale(cableNormal.Beam, 4);
        AssertScale(cableInverse.Beam, 0);
        Assert.That(legacyNormal.Beam.enabled, Is.True);
        Assert.That(legacyInverse.Beam.enabled, Is.True);

        press.position += Vector2.right * 2;
        yield return AfterPhysicsStep();
        yield return WaitForAnimation();
        AssertScale(legacyNormal.Beam, 4);
        AssertScale(legacyInverse.Beam, 0);
    }

    private static DiContainer CreateContainer()
    {
        var container = new DiContainer();
        container.Bind<IRaycastPointer>().FromInstance(new FixedLengthRaycast());
        return container;
    }

    private (CableSocket Socket, Collider2D Beam) CreateLaser(DiContainer parent, bool inverse, bool hasSocket = true)
    {
        GameObject machine = CreateObject("Laser");
        Collider2D beam = CreateObject("Beam", machine.transform).AddComponent<BoxCollider2D>();
        beam.enabled = false;
        CableSocket socket = null;
        if (hasSocket)
        {
            machine.AddComponent<BoxCollider2D>().isTrigger = true;
            socket = machine.AddComponent<CableSocket>();
            SetField(socket, "_connectionPoint", CreateObject("ConnectionPoint", machine.transform).transform);
        }

        MonoBehaviour controller = inverse ? machine.AddComponent<InverseLaserMachine>() : machine.AddComponent<LaserMachine>();
        SetField(controller, "_collider", beam);
        ScaleSwitcherData data = CreateData<ScaleSwitcherData>();
        LaserInstaller installer = machine.AddComponent<LaserInstaller>();
        SetField(installer, "_data", data);
        SetField(installer, "_laser", beam.transform);

        DiContainer container = parent.CreateSubContainer();
        container.Inject(installer);
        installer.InstallBindings();
        container.Inject(controller);
        return (socket, beam);
    }

    private InteractiveButton CreateButton(DiContainer container)
    {
        GameObject target = CreateObject("Button");
        target.transform.position = Vector2.one * 500;
        target.AddComponent<BoxCollider2D>().isTrigger = true;
        InteractiveButton button = target.AddComponent<InteractiveButton>();
        ButtonData data = CreateData<ButtonData>();
        SetField(data, "_pressedPosition", Vector2.down);
        InteractiveButtonInstaller installer = target.AddComponent<InteractiveButtonInstaller>();
        SetField(installer, "_data", data);
        SetField(installer, "_button", CreateObject("Button cap", target.transform).transform);

        container.Inject(installer);
        installer.InstallBindings();
        container.Inject(button);
        return button;
    }

    private Rigidbody2D CreatePressingBody(Vector2 position)
    {
        GameObject body = CreateObject("Pressing body");
        body.transform.position = position;
        body.AddComponent<CircleCollider2D>().radius = 0.15f;
        Rigidbody2D rigidbody = body.AddComponent<Rigidbody2D>();
        rigidbody.gravityScale = 0;
        return rigidbody;
    }

    private T CreateData<T>() where T : ScriptableObject
    {
        T data = ScriptableObject.CreateInstance<T>();
        _objects.Add(data);
        SetField(data, "_animationTime", AnimationTime);
        return data;
    }

    private GameObject CreateObject(string name, Transform parent = null)
    {
        var target = new GameObject(name);
        if (parent == null)
            _objects.Add(target);

        target.transform.SetParent(parent, false);
        return target;
    }

    private static IEnumerator AfterPhysicsStep()
    {
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();
    }

    private static WaitForSeconds WaitForAnimation() => new(AnimationTime * 8);

    private static void AssertScale(Collider2D beam, float scale) =>
        Assert.That(beam.transform.localScale.y, Is.EqualTo(scale).Within(0.001f));

    private static void SetField(object target, string name, object value) =>
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);

    private sealed class FixedLengthRaycast : IRaycastPointer
    {
        public Vector2 Raycast(Vector2 current, Vector2 direction) => current + direction * 4;
    }

    private sealed class CableButtonStub : ICableButton
    {
        public bool IsPressed { get; private set; }
        public event Action<bool> PressedChanged;
        public int SubscriberCount => PressedChanged?.GetInvocationList().Length ?? 0;

        public void SetPressed(bool value)
        {
            IsPressed = value;
            PressedChanged?.Invoke(value);
        }
    }

    private sealed class CableStub : ICable
    {
        private ICableSocket _socket;

        public CableStub(ICableButton button) => Button = button;

        public ICableButton Button { get; }
        public CableState State => _socket == null ? CableState.Held : CableState.Connected;
        public RopeTrackingState Tracking => RopeTrackingState.Following;
        public ITransferable End => throw new NotSupportedException();
        public ICablePath Path => throw new NotSupportedException();
        public float MaxLength => throw new NotSupportedException();
        public float ReconnectDistance => throw new NotSupportedException();
        public float Radius => throw new NotSupportedException();
        public float PlaneZ => throw new NotSupportedException();
        public bool IsTaut => throw new NotSupportedException();

        public bool TryBegin(ICableButton button) => throw new NotSupportedException();
        public bool TryCarry(IInventoryContainer inventory, Transform mount) => throw new NotSupportedException();
        public bool TryGrab() => throw new NotSupportedException();

        public bool TryDock(ICableSocket socket)
        {
            if (!socket.TryConnect(this))
                return false;

            _socket = socket;
            return true;
        }

        public void ReturnToSource()
        {
            _socket?.Disconnect(this);
            _socket = null;
        }
    }
}
