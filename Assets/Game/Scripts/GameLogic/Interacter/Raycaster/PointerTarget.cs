public readonly struct PointerTarget
{
    public PointerTarget(IPointerInteractable target, ICableMount mount = null, IInventoryContainer storage = null)
    {
        Target = target;
        Mount = mount;
        Storage = storage;
    }

    public IPointerInteractable Target { get; }
    public ICableMount Mount { get; }
    public IInventoryContainer Storage { get; }
}
