public interface ISpecialHoldBehaviour : IHoldBehaviour
{
    bool CanHandle(ITransferable item);
}
