using R3;

public interface ICableButton
{
    bool IsPressed { get; }
    Observable<bool> PressedChanged { get; }
}
