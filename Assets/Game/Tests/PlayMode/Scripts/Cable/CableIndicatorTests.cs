#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class CableIndicatorTests
{
    private const string PrefabPath = "Assets/Game/Prefabs/Cable/CableIndicator.prefab";
    private readonly List<GameObject> _objects = new();

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        foreach (GameObject instance in _objects)
            Object.Destroy(instance);
        _objects.Clear();
        yield return null;
    }

    [TestCase(15f, 30f, 0.5f, 0.86f)]
    [TestCase(6f, 30f, 0.2f, 0.54f)]
    [TestCase(31f, 30f, 1f, 0.93f)]
    [TestCase(0f, 30f, 0f, 0.24f)]
    [TestCase(8f, 0f, 0f, 0.24f)]
    public void FillUsesClampedLengthAndLeavesVisibleEmptyRing(float length, float max,
        float expectedFraction, float expectedGreen)
    {
        CableIndicator indicator = CreateIndicator();
        CableData cable = new CableData { RemainingLength = length, MaxLength = max };
        indicator.Refresh(new CableViewData(cable));

        Transform canvas = indicator.transform.GetChild(0);
        Assert.That(canvas.gameObject.activeSelf, Is.True);
        Assert.That(canvas.GetComponent<Canvas>().renderMode, Is.EqualTo(RenderMode.WorldSpace));
        Assert.That(canvas.position, Is.EqualTo(new Vector3(4f, 5.5f, cable.PlaneZ)));
        Assert.That(ImageProperty(canvas, "Fill", "m_FillAmount").floatValue,
            Is.EqualTo(expectedFraction).Within(0.0001f));
        Assert.That(ImageProperty(canvas, expectedFraction == 0f ? "Track" : "Fill", "m_Color")
            .colorValue.g, Is.EqualTo(expectedGreen).Within(0.0001f));
        foreach (string name in new[] { "Track", "Fill", "Reconnect" })
            Assert.That(ImageProperty(canvas, name, "m_RaycastTarget").boolValue, Is.False);
    }

    [UnityTest]
    public IEnumerator BlockedRingPulsesAtTipAndEachCableReusesItsOwnCanvas()
    {
        CableIndicator first = CreateIndicator();
        CableIndicator second = CreateIndicator();
        CableData cable = new CableData { Tracking = RopeTrackingState.Blocked };
        first.Refresh(new CableViewData(cable));
        second.Refresh(new CableViewData(new CableData { State = CableState.Carried, RemainingLength = 6f }));

        Transform canvas = first.transform.GetChild(0);
        Transform otherCanvas = second.transform.GetChild(0);
        RectTransform reconnect = (RectTransform)canvas.Find("Reconnect");
        Assert.That(reconnect.position, Is.EqualTo(new Vector3(1f, 2f, cable.PlaneZ)));
        Assert.That(reconnect.rect.width * reconnect.lossyScale.x,
            Is.EqualTo(2f * cable.ReconnectDistance).Within(0.0001f));
        Assert.That(((Behaviour)otherCanvas.Find("Reconnect").GetComponent("Image")).enabled,
            Is.False);

        float initialAlpha = ImageProperty(canvas, "Reconnect", "m_Color").colorValue.a;
        bool opacityChanged = false;
        for (int i = 0; i < 30 && !opacityChanged; i++)
        {
            yield return null;
            opacityChanged = Mathf.Abs(ImageProperty(canvas, "Reconnect", "m_Color").colorValue.a -
                initialAlpha) > 0.001f;
        }
        Assert.That(opacityChanged, Is.True);

        cable.State = CableState.Connected;
        first.Refresh(new CableViewData(cable));
        Assert.That(canvas.gameObject.activeSelf, Is.False);
        Assert.That(otherCanvas.gameObject.activeSelf, Is.True);
        Assert.That(ImageProperty(otherCanvas, "Fill", "m_FillAmount").floatValue,
            Is.EqualTo(0.2f).Within(0.0001f));

        cable.State = CableState.Held;
        first.Refresh(new CableViewData(cable));
        Assert.That(first.transform.childCount, Is.EqualTo(1));
        Assert.That(first.transform.GetChild(0), Is.SameAs(canvas));
        first.enabled = false;
        first.Refresh(new CableViewData(cable));
        Assert.That(canvas.gameObject.activeSelf, Is.False);
        second.Hide();
        Assert.That(otherCanvas.gameObject.activeSelf, Is.False);
    }

    [Test]
    public void LineCopiesCommittedPointsAndHidesZeroLength()
    {
        GameObject instance = new GameObject("Rope visual test");
        _objects.Add(instance);
        instance.SetActive(false);

        RopeRenderer view = instance.AddComponent<RopeRenderer>();
        LineRenderer line = instance.GetComponent<LineRenderer>();

        using SerializedObject settings = new SerializedObject(view);
        settings.FindProperty("_line").objectReferenceValue = line;
        settings.ApplyModifiedPropertiesWithoutUndo();
        instance.SetActive(true);

        CableData cable = new CableData
        {
            Tracking = RopeTrackingState.Blocked,
            Points = new[] { Vector2.zero, Vector2.right, new Vector2(1f, 2f) },
            Length = 3f
        };

        for (int pass = 0; pass < 2; pass++)
        {
            cable.Anchor.Position += Vector2.one;
            view.Refresh(new CableViewData(cable));
            Assert.That(line.enabled, Is.True);
            Assert.That(line.widthMultiplier, Is.EqualTo(2f * cable.Radius));
            Assert.That(line.positionCount, Is.EqualTo(cable.Points.Count));
            for (int i = 0; i < cable.Points.Count; i++)
            {
                Vector2 point = cable.Points[i];
                Assert.That(line.GetPosition(i), Is.EqualTo(new Vector3(point.x, point.y, cable.PlaneZ)));
            }

            Assert.That(cable.Anchor.Position, Is.EqualTo(new Vector2(5f + pass, 6f + pass)));
        }

        cable.Length = 0f;
        cable.Points = new[] { Vector2.zero };
        view.Refresh(new CableViewData(cable));
        Assert.That(line.enabled, Is.False);
        Assert.That(line.positionCount, Is.Zero);
    }

    private CableIndicator CreateIndicator()
    {
        GameObject instance = new GameObject("Indicator test");
        _objects.Add(instance);
        instance.SetActive(false);
        CableIndicator indicator = instance.AddComponent<CableIndicator>();
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        Assert.That(prefab, Is.Not.Null);
        using SerializedObject settings = new SerializedObject(indicator);
        GameObject visual = Object.Instantiate(prefab, instance.transform);
        settings.FindProperty("_visual").objectReferenceValue = visual.GetComponent<Canvas>();
        settings.FindProperty("_track").objectReferenceValue = visual.transform.Find("Track").GetComponent("Image");
        settings.FindProperty("_fill").objectReferenceValue = visual.transform.Find("Fill").GetComponent("Image");
        settings.FindProperty("_reconnect").objectReferenceValue = visual.transform.Find("Reconnect").GetComponent("Image");
        settings.ApplyModifiedPropertiesWithoutUndo();
        instance.SetActive(true);
        Assert.That(instance.transform.childCount, Is.EqualTo(1));
        Assert.That(instance.transform.GetChild(0).gameObject.activeSelf, Is.False);

        return indicator;
    }

    private static SerializedProperty ImageProperty(Transform canvas, string child, string property)
        => new SerializedObject(canvas.Find(child).GetComponent("Image")).FindProperty(property);

    private sealed class CableData : ICable, ICablePath
    {
        public CableState State { get; set; } = CableState.Held;
        public RopeTrackingState Tracking { get; set; }
        public ICableButton Button => null;
        public AnchorData Anchor { get; } = new();
        public ITransferable End => Anchor;
        public ICablePath Path => this;
        public float MaxLength { get; set; } = 30f;
        public float ReconnectDistance => 0.3f;
        public float Radius => 0.05f;
        public float PlaneZ => -2f;
        public bool IsTaut => RemainingLength == 0f;
        public IReadOnlyList<Vector2> Points { get; set; }
        public Vector2 Tip => new(1f, 2f);
        public Vector2 LastPivot => Vector2.right;
        public float Length { get; set; }
        public float RemainingLength { get; set; } = 15f;
        public float FreeRadius => MaxLength - 1f;

        public bool TryBegin(ICableButton button) => throw new System.NotSupportedException();
        public bool TryCarry(IInventoryContainer inventory, Transform mount) => throw new System.NotSupportedException();
        public bool TryDock(ICableSocket socket) => throw new System.NotSupportedException();
        public bool TryGrab() => throw new System.NotSupportedException();
        public void ReturnToSource() => throw new System.NotSupportedException();
        public void Reset(Vector2 origin) => throw new System.NotSupportedException();
        public CableMove Evaluate(Vector2 target, bool commit) => throw new System.NotSupportedException();
        public void Retract(float distance) => throw new System.NotSupportedException();
    }

    private sealed class AnchorData : ITransferable
    {
        public Vector2 Position { get; set; } = new(4f, 5f);
        public Rigidbody2D Rigidbody => null;
        public ITransferable OnPointerPress() => throw new System.NotSupportedException();
        public void DisablePhysics() => throw new System.NotSupportedException();
        public void EnablePhysics() => throw new System.NotSupportedException();
        public void TurnOnTrigger() => throw new System.NotSupportedException();
        public void TurnOffTrigger() => throw new System.NotSupportedException();
    }
}
#endif
