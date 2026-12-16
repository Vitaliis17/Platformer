using UnityEngine;
using Zenject;
using R3;

[DisallowMultipleComponent]
public class InverseLaserMachine : MonoBehaviour
{
    [Inject(Id = IdNames.Laser)] private IHaveActivity _laser;
    [InjectOptional(Id = IdNames.Button)] private IHaveActivityWithEvent _button;

    [SerializeField] private Collider2D _collider;

    private CableSocket _socket;

    private void Start()
    {
        if (TryGetComponent(out _socket))
        {
            _socket.PressedChanged += ApplyCableState;
            ApplyCableState(_socket.IsPressed);
            return;
        }

        _collider.enabled = true;

        if (_button == null)
        {
            Debug.LogError("InverseLaserMachine requires a button binding or a CableSocket.", this);
            return;
        }

        _button.Activated.Subscribe(_ => _laser.Activate()).AddTo(this);
        _button.Deactivated.Subscribe(_ => _laser.Deactivate()).AddTo(this);
    }

    private void OnDestroy()
    {
        if (_socket == null)
            return;

        _socket.PressedChanged -= ApplyCableState;
        _socket.Disconnect(_socket.Occupant);
    }

    private void ApplyCableState(bool isPressed)
    {
        _collider.enabled = isPressed;
        if (isPressed)
            _laser.Activate();
        else
            _laser.Deactivate();
    }
}
