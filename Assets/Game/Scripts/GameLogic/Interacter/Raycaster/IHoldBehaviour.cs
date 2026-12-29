public interface IHoldBehaviour
{
    bool TryContinue(ITransferable item);
    void Release(ITransferable item);
}
