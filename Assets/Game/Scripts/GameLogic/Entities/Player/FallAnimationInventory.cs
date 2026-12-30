using Zenject;

public sealed class FallAnimationInventory : IEmptyCheckerExceptItems
{
    [Inject] private IInventoryContainer _inventory;

    public bool HaveNoOrExceptItems()
        => _inventory.Peek() is null or Key;
}
