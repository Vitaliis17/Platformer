public interface IInventoryContainer : IContainerReceiver, IContainerSetter, IEmptyChecker, IComparer<ITransferable>, ICableMount
{
    ITransferable Peek();
    bool TrySet(ITransferable item);
}