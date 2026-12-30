public interface IPlayerMovementInput : IHorizontalMover, IVerticalMover
{
    void ReadHorizontalInput(float horizontal);
    void RequestJump(bool allowGroundJump);
}
