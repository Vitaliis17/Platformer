using System.Collections.Generic;
using UnityEngine;
using Zenject;
using Cysharp.Threading.Tasks;
using R3;

[RequireComponent(typeof(Collider2D))]
public class InteractiveButton : MonoBehaviour, ICableButton
{
    [Inject(Id = IdNames.Button)] private IHaveActivityWithEvent _activiter;

    private readonly HashSet<Collider2D> _contacts = new();
    private readonly Subject<bool> _pressedChanged = new();
    private bool _started;

    public bool IsPressed => _contacts.Count != 0;
    public Observable<bool> PressedChanged => _pressedChanged;

    private void Start()
    {
        _activiter.Activated.Subscribe(_ => SetDeactivation().Forget()).AddTo(this);
        _started = true;

        if (IsPressed)
            _activiter.Activate();
        else
            _activiter.Deactivate();
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (isActiveAndEnabled == false)
            return;

        bool wasPressed = IsPressed;
        _contacts.Add(collision);
        PublishChange(wasPressed);
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        bool wasPressed = IsPressed;
        _contacts.Remove(collision);
        PublishChange(wasPressed);
    }

    private void FixedUpdate()
    {
        if (IsPressed == false)
            return;

        // A collider can disappear without delivering OnTriggerExit2D.
        _contacts.RemoveWhere(contact =>
            contact == null ||
            contact.isActiveAndEnabled == false ||
            (contact.attachedRigidbody != null && contact.attachedRigidbody.simulated == false));
        PublishChange(true);
    }

    private void OnDisable()
    {
        bool wasPressed = IsPressed;
        _contacts.Clear();
        PublishChange(wasPressed);
    }

    private void OnDestroy() => _pressedChanged.Dispose();

    private void PublishChange(bool wasPressed)
    {
        bool isPressed = IsPressed;

        if (wasPressed == isPressed)
            return;

        if (isPressed && _started)
            _activiter.Activate();

        _pressedChanged.OnNext(isPressed);
    }

    private async UniTask SetDeactivation()
    {
        await UniTask.WaitUntil(() => IsPressed == false, cancellationToken: this.GetCancellationTokenOnDestroy());

        _activiter.Deactivate();
    }
}
