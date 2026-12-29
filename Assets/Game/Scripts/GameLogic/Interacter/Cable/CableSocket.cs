using System;
using R3;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class CableSocket : MonoBehaviour, ICableSocket
{
    [SerializeField] private Transform _connectionPoint;

    private readonly MountArea _area = new();

    private ICableButton _button;
    private IDisposable _buttonSubscription;
    private readonly Subject<bool> _pressedChanged = new();

    public Transform ConnectionPoint => _connectionPoint;
    public ICable Occupant { get; private set; }

    internal bool IsPressed { get; private set; }
    internal Observable<bool> PressedChanged => _pressedChanged;

    public bool Contains(Vector2 point)
        => _area.Contains(this, point);

    public bool TryConnect(ICable cable)
    {
        if (!isActiveAndEnabled || ConnectionPoint == null || Occupant != null || IsMissing(cable))
            return false;

        ICableButton button = cable.Button;

        if (IsMissing(button) || !HasSingleMachine())
            return false;

        Occupant = cable;
        _button = button;
        _buttonSubscription = _button.PressedChanged.Subscribe(OnButtonChanged);
        SetPressed(_button.IsPressed);
        return true;
    }

    public void Disconnect(ICable cable)
    {
        if (Occupant == null || !ReferenceEquals(Occupant, cable))
            return;

        _buttonSubscription?.Dispose();
        _buttonSubscription = null;
        _button = null;
        Occupant = null;
        SetPressed(false);
    }

    private void Update()
    {
        if (Occupant != null && (IsMissing(Occupant) || IsMissing(_button)))
            Disconnect(Occupant);
    }

    private void OnDisable() => Disconnect(Occupant);

    private void OnDestroy() => _pressedChanged.Dispose();

    private bool HasSingleMachine() =>
        TryGetComponent<LaserMachine>(out _) != TryGetComponent<InverseLaserMachine>(out _);

    private static bool IsMissing(object endpoint) =>
        endpoint == null || (endpoint is UnityEngine.Object unityObject && unityObject == null);

    private void OnButtonChanged(bool _) => SetPressed(!IsMissing(_button) && _button.IsPressed);

    private void SetPressed(bool isPressed)
    {
        if (IsPressed == isPressed)
            return;

        IsPressed = isPressed;
        _pressedChanged.OnNext(isPressed);
    }
}
