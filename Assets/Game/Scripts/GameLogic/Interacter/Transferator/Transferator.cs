using UnityEngine;

public class Transferator<T> : ITransferator<T>
{
    public void Transfer(Vector2 targetPosition, T interactable)
    {
        if (interactable is not ITransferable transferable)
            return;

        if (interactable is ICableHandle handle && handle.Cable?.State != CableState.Held)
            return;

        if (interactable is IMovementConstraint constraint)
            targetPosition = constraint.GetAllowedPosition(targetPosition);

        transferable.Rigidbody.MovePosition(targetPosition);
    }

    public Vector2 TranslatePixelPosition(Vector2 pixelPosition)
        => Camera.main.ScreenToWorldPoint(pixelPosition);
}
