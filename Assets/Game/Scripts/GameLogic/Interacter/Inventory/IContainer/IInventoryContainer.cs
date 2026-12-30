public interface IInventoryContainer : IEmptyChecker, IComparer<ITransferable>, ICableMount
{
    ITransferable Peek();
    bool TrySet(ITransferable item);
    bool TryExtract(ITransferable expected);
}
