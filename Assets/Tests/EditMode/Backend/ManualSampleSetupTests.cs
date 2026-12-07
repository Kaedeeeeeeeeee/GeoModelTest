using NUnit.Framework;
using UnityEngine;

// 2026-12-07: the drill site's guidance target "Chapter4SampleTarget" was turned into a
// pickup by the name search, so 「試料を拾う」 showed before the rig was set up.
public class ManualSampleSetupTests
{
    private GameObject _setupObject;
    private GameObject _marker;

    [TearDown]
    public void TearDown()
    {
        if (_setupObject != null) Object.DestroyImmediate(_setupObject);
        if (_marker != null) Object.DestroyImmediate(_marker);
    }

    private Component CreateSetup()
    {
        _setupObject = new GameObject("ManualSampleSetupUnderTest");
        return _setupObject.AddComponent(BackendTestReflection.GetType("ManualSampleSetup"));
    }

    [Test]
    public void NameSearch_ShouldBeOffByDefault()
    {
        Assert.IsFalse((bool)BackendTestReflection.GetField(CreateSetup(), "includeExistingSamples"));
    }

    [Test]
    public void IsSampleObject_ShouldRejectAMarkerWithNothingToSee()
    {
        _marker = new GameObject("Chapter4SampleTarget");
        Assert.IsFalse((bool)BackendTestReflection.InvokeInstance(CreateSetup(), "IsSampleObject", _marker));
    }

    [Test]
    public void IsSampleObject_ShouldStillAcceptAVisibleSample()
    {
        _marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        _marker.name = "DrillSample_0";
        Assert.IsTrue((bool)BackendTestReflection.InvokeInstance(CreateSetup(), "IsSampleObject", _marker));
    }
}
