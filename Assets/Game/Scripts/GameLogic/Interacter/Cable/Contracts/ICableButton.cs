public interface ICableButton
{
    bool IsPressed { get; }
    event System.Action<bool> PressedChanged;
}
