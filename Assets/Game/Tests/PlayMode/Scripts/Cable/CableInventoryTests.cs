using NUnit.Framework;
using UnityEngine;
using Zenject;

public sealed class CableInventoryTests : CableInputFixture
{
    [Test]
    public void StoredCableIsGrabbedThroughTheSlotWithoutItemRayOrDoubleGet()
    {
        InteractionTestCable cable = BeginDrag();
        Inventories.Hit = Slot;

        Press(false);
        Assert.That(cable.State, Is.EqualTo(CableState.Carried));
        Assert.That(Slot.IsEqual(cable.End), Is.True);
        Assert.That(Slot.ExtractionCount, Is.Zero);

        Press(true);
        Assert.That(Slot.ExtractionCount, Is.EqualTo(1));
        Assert.That(Slot.IsEmpty(), Is.True);
        Assert.That(Hands.Get(), Is.SameAs(cable.End));
    }

    [Test]
    public void DirectHitOnCarriedEndUsesThePlayerSlotEvenOutsideItsCollider()
    {
        InteractionTestCable cable = BeginDrag();
        Inventories.Hit = Slot;
        Press(false);

        Inventories.Hit = null;
        Items.Hit = cable.EndBody;
        Press(true);

        Assert.That(Slot.ExtractionCount, Is.EqualTo(1));
        Assert.That(Hands.Get(), Is.SameAs(cable.End));
    }

    [Test]
    public void RefusedGrabLeavesCableAndInventoryIntact()
    {
        InteractionTestCable cable = BeginDrag();
        Inventories.Hit = Slot;
        Press(false);

        cable.AllowGrab = false;
        Press(true);

        Assert.That(cable.GrabCalls, Is.EqualTo(1));
        Assert.That(Slot.ExtractionCount, Is.Zero);
        Assert.That(Slot.IsEqual(cable.End), Is.True);
        Assert.That(Hands.IsEmpty(), Is.True);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void OccupiedSlotOrLifecycleRefusalReturnsCable(bool occupied)
    {
        Item existing = occupied ? CreateItem<Box>() : null;

        if (occupied)
            Slot.TrySet(existing);

        InteractionTestCable cable = BeginDrag();
        cable.AllowCarry = false;
        Inventories.Hit = Slot;
        Press(false);

        Assert.That(cable.CarryCalls, Is.EqualTo(occupied ? 0 : 1));
        Assert.That(cable.ReturnCalls, Is.EqualTo(1));
        Assert.That(Slot.IsEmpty(), Is.EqualTo(!occupied));

        if (occupied)
            Assert.That(Slot.IsEqual(existing), Is.True);

        Assert.That(Hands.IsEmpty(), Is.True);
    }

    [Test]
    public void DropUsesThePhysicalPositionInsideTheInventoryCollider()
    {
        InteractionTestCable cable = BeginDrag();
        Slot.gameObject.AddComponent<BoxCollider2D>().size = Vector2.one;
        Physics2D.SyncTransforms();
        MoveEnd(cable, Vector2.right * 0.25f);
        Inventories.Hit = Slot;

        Press(false);

        Assert.That(cable.CarryCalls, Is.EqualTo(1));
        Assert.That(Slot.IsEqual(cable.End), Is.True);
    }

    [Test]
    public void SeparateSourcesAllowOneCableInInventoryAndAnotherInHands()
    {
        InteractionTestCable first = BeginDrag();
        Inventories.Hit = Slot;
        Press(false);

        InteractionTestCable second = BeginDrag();
        Assert.That(Slot.IsEqual(first.End), Is.True);
        Assert.That(Hands.Get(), Is.SameAs(second.End));

        Inventories.Hit = null;
        Press(false);
        Sources.Hit = new InteractionTestSource(first);
        Press(true);
        Press(true);

        Assert.That(Slot.IsEmpty(), Is.True);
        Assert.That(Slot.ExtractionCount, Is.EqualTo(1));
        Assert.That(first.ReturnCalls, Is.EqualTo(1));
        Assert.That(second.ReturnCalls, Is.EqualTo(1));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void BoxAndKeyKeepTheirRegularPickupStorageExtractionAndDrop(bool key)
    {
        Item item = key ? CreateItem<Key>() : CreateItem<Box>();
        Items.Hit = item;
        Press(true);
        Assert.That(Hands.Get(), Is.SameAs(item));
        Assert.That(item.Rigidbody.gravityScale, Is.EqualTo(0.25f));

        Inventories.Hit = Slot;
        Press(false);
        Assert.That(Slot.IsEqual(item), Is.True);
        Assert.That(item.Rigidbody.bodyType, Is.EqualTo(RigidbodyType2D.Kinematic));
        Assert.That(item.GetComponent<Collider2D>().isTrigger, Is.True);

        Items.Hit = null;
        Press(true);
        Assert.That(Hands.Get(), Is.SameAs(item));
        Assert.That(Slot.ExtractionCount, Is.EqualTo(1));
        Assert.That(item.GetComponent<Collider2D>().isTrigger, Is.False);

        Inventories.Hit = null;
        Press(false);
        Assert.That(Hands.IsEmpty(), Is.True);
        Assert.That(item.Rigidbody.bodyType, Is.EqualTo(RigidbodyType2D.Dynamic));
        Assert.That(item.Rigidbody.gravityScale, Is.EqualTo(1f));
    }

    [Test]
    public void BoxCanBeHeldWhileCableStaysInInventory()
    {
        InteractionTestCable cable = BeginDrag();
        Inventories.Hit = Slot;
        Press(false);

        Inventories.Hit = null;
        Items.Hit = CreateItem<Box>();
        Press(true);

        Assert.That(Hands.Get(), Is.SameAs(Items.Hit));
        Assert.That(Slot.IsEqual(cable.End), Is.True);
        Assert.That(Slot.ExtractionCount, Is.Zero);
    }

    [Test]
    public void UnreachableSlotKeepsItsItemAndBlocksTheRayBehindIt()
    {
        Item stored = CreateItem<Key>();
        Slot.transform.position = Vector2.right * 6f;
        Slot.TrySet(stored);
        Inventories.Hit = Slot;
        Items.Hit = CreateItem<Box>();

        Press(true);

        Assert.That(Hands.IsEmpty(), Is.True);
        Assert.That(Slot.ExtractionCount, Is.Zero);
        Assert.That(Slot.IsEqual(stored), Is.True);
    }

    [Test]
    public void OccupiedSlotRejectsAnotherItemWithoutChangingItsPhysics()
    {
        Item first = CreateItem<Box>();
        Item second = CreateItem<Key>();

        Assert.That(Slot.TrySet(first), Is.True);
        Assert.That(Slot.TrySet(second), Is.False);
        Assert.That(Slot.Peek(), Is.SameAs(first));
        Assert.That(second.Rigidbody.bodyType, Is.EqualTo(RigidbodyType2D.Dynamic));
        Assert.That(second.transform.parent, Is.Null);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void ForeignCableCannotBeTakenThroughSlotOrDirectly(bool throughSlot)
    {
        InteractionTestInventory other = CreateObject("Other slot").AddComponent<InteractionTestInventory>();
        InteractionTestCable cable = CreateCable();
        cable.TryBegin(null);
        Assert.That(cable.TryCarry(other, other.transform), Is.True);
        Items.Hit = cable.End;

        if (throughSlot)
            Inventories.Hit = other;

        Press(true);

        Assert.That(cable.GrabCalls, Is.Zero);
        Assert.That(other.Peek(), Is.SameAs(cable.End));
        Assert.That(Hands.IsEmpty(), Is.True);
    }

    [Test]
    public void DirectItemHitExtractsFromOwnSlotOnce()
    {
        Item item = CreateItem<Box>();
        Slot.TrySet(item);
        item.TurnOnTrigger();
        Items.Hit = item;

        Press(true);

        Assert.That(Slot.ExtractionCount, Is.EqualTo(1));
        Assert.That(Slot.IsEmpty(), Is.True);
        Assert.That(Hands.Get(), Is.SameAs(item));
        Assert.That(item.GetComponent<Collider2D>().isTrigger, Is.False);
    }

    [Test]
    public void ReadingOrExtractingAnotherItemKeepsTheSlotIntact()
    {
        Item box = CreateItem<Box>();
        Item key = CreateItem<Key>();
        Transform parent = CreateObject("Parent").transform;
        box.transform.SetParent(parent);

        Assert.That(Slot.TrySet(box), Is.True);
        Assert.That(Slot.Peek(), Is.SameAs(box));
        Assert.That(Slot.TryExtract(key), Is.False);
        Assert.That(Slot.Peek(), Is.SameAs(box));
        Assert.That(box.transform.parent, Is.EqualTo(Slot.transform));
        Assert.That(box.Rigidbody.bodyType, Is.EqualTo(RigidbodyType2D.Kinematic));

        Assert.That(Slot.TryExtract(box), Is.True);
        Assert.That(Slot.TryExtract(box), Is.False);
        Assert.That(box.transform.parent, Is.EqualTo(parent));
        Assert.That(box.Rigidbody.bodyType, Is.EqualTo(RigidbodyType2D.Dynamic));
    }

    [Test]
    public void FallAnimationTreatsOnlyTheKeyLikeAnEmptySlot()
    {
        DiContainer container = new();
        container.Bind<IInventoryContainer>().FromInstance(Slot);
        IEmptyCheckerExceptItems rule = container.Instantiate<FallAnimationInventory>();
        Item key = CreateItem<Key>();

        Assert.That(rule.HaveNoOrExceptItems(), Is.True);
        Assert.That(Slot.TrySet(key), Is.True);
        Assert.That(rule.HaveNoOrExceptItems(), Is.True);
        Assert.That(Slot.TryExtract(key), Is.True);
        Assert.That(Slot.TrySet(CreateItem<Box>()), Is.True);
        Assert.That(rule.HaveNoOrExceptItems(), Is.False);
    }

    [TestCase(true)]
    [TestCase(false)]
    public void RefusedExtractionLeavesPhysicsAndOwnershipUnchanged(bool throughSlot)
    {
        Item box = CreateItem<Box>();
        Assert.That(Slot.TrySet(box), Is.True);
        box.TurnOnTrigger();
        Slot.AllowExtraction = false;

        if (throughSlot)
            Inventories.Hit = Slot;
        else
            Items.Hit = box;

        Press(true);
        SampleDrag(Vector2.right);
        Press(false);

        Assert.That(Hands.IsEmpty(), Is.True);
        Assert.That(Drag.Item, Is.Null);
        Assert.That(Slot.Peek(), Is.SameAs(box));
        Assert.That(box.transform.parent, Is.EqualTo(Slot.transform));
        Assert.That(box.Rigidbody.bodyType, Is.EqualTo(RigidbodyType2D.Kinematic));
        Assert.That(box.Rigidbody.gravityScale, Is.EqualTo(1f));
        Assert.That(box.Rigidbody.mass, Is.EqualTo(1f));
        Assert.That(box.GetComponent<Collider2D>().isTrigger, Is.True);

        Slot.AllowExtraction = true;
        Press(true);

        Assert.That(Hands.Get(), Is.SameAs(box));
        Assert.That(Slot.ExtractionCount, Is.EqualTo(1));
    }

    private T CreateItem<T>() where T : Item
    {
        GameObject itemObject = CreateObject(typeof(T).Name);
        itemObject.AddComponent<Rigidbody2D>();
        itemObject.AddComponent<BoxCollider2D>();
        T item = itemObject.AddComponent<T>();
        DiContainer container = new DiContainer();
        container.Bind<IRigidbodyData>().FromInstance(new TestBodyData());
        container.Inject(item);
        return item;
    }

    private sealed class TestBodyData : IRigidbodyData
    {
        public float BaseGravity => 1f;
        public float MinGravity => 0.25f;
        public float MinMass => 0.5f;
        public float BaseMass => 1f;
    }
}

public sealed class InteractionTestInventory : InventoryContainer, IInventoryContainer
{
    public bool AllowExtraction { get; set; } = true;
    public int ExtractionCount { get; private set; }

    bool IInventoryContainer.TryExtract(ITransferable expected)
    {
        if (AllowExtraction == false || base.TryExtract(expected) == false)
            return false;

        ExtractionCount++;

        return true;
    }
}
