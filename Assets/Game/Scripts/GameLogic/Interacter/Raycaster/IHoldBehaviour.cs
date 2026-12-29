public interface IHoldBehaviour
{
    bool TryBegin(ITransferable item, IInventoryContainer storage);
    bool TryContinue(ITransferable item);
    void Release(ITransferable item);
}
