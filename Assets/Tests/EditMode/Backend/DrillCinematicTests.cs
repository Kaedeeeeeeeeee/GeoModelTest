using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>Pure logic of the drilling sequence: shot list, timing, input lock and what stays on screen.</summary>
public class DrillCinematicTests
{
    private static readonly string[] CaptionKeys =
    {
        "drill_tower.cinematic.drilling", "drill_tower.cinematic.hoist", "drill_tower.cinematic.box"
    };

    private static Type T(string name) => BackendTestReflection.GetType(name);
    private static Type Plan => T("DrillCinematicPlan");
    private static object Static(string method, params object[] args) => BackendTestReflection.InvokeStatic(Plan, method, args);
    private static float F(string method, params object[] args) => (float)Static(method, args);
    private static float Const(string name) => (float)BackendTestReflection.GetField(Plan, name);
    private static float Rig(string name) => (float)BackendTestReflection.GetField(T("BoringRigLayout"), name);
    private static int ShotCount => (int)BackendTestReflection.GetField(Plan, "ShotCount");
    private static object Shot(int index, float side) => Static("GetShot", index, side);
    private static Vector3 V(object shot, string field) => (Vector3)BackendTestReflection.GetField(shot, field);

    [Test]
    public void Shots_ShouldCoverTheWholeDrillingClockInOrder()
    {
        Assert.AreEqual(4, ShotCount);
        Assert.AreEqual(0f, F("ShotStart", 0), 0.0001f);
        for (int shot = 0; shot < ShotCount; shot++)
        {
            float start = F("ShotStart", shot), end = F("ShotEnd", shot);
            Assert.Greater(end, start + 0.5f, "Shot " + shot + " is long enough to read.");
            if (shot + 1 < ShotCount) Assert.AreEqual(end, F("ShotStart", shot + 1), 0.0001f);
            Assert.AreEqual(shot, (int)Static("ShotAt", (start + end) * 0.5f));
            Assert.AreEqual(shot, (int)Static("ShotAt", start));
        }
        Assert.AreEqual(Const("TotalSeconds"), F("ShotEnd", ShotCount - 1), 0.0001f);
        Assert.AreEqual(0, (int)Static("ShotAt", -1f));
        Assert.AreEqual(ShotCount - 1, (int)Static("ShotAt", 99f));
    }

    [Test]
    public void Shots_ShouldCutWithTheStepsOfTheDrillingCycle()
    {
        // The close-up of the hole lasts until drilling stops; the hoist shot covers the pull;
        // the last shot starts as the core swings over to the core box.
        Assert.AreEqual(Rig("DrillSeconds"), F("ShotStart", 2), 0.0001f);
        Assert.AreEqual(Rig("DrillSeconds") + Rig("PullSeconds"), F("ShotStart", 3), 0.0001f);
        Assert.Less(F("ShotStart", 1), Rig("DrillSeconds") * 0.5f, "Most of the drilling is seen close to the hole.");
    }

    [Test]
    public void Sequence_ShouldAddNoMoreThanASecondToTheDrillingCycle()
    {
        float added = Const("TotalSeconds") - Rig("CycleSeconds");
        Assert.AreEqual(Const("HoldSeconds") + Const("ReturnSeconds"), added, 0.0001f);
        Assert.LessOrEqual(added, 1.0001f);
        Assert.LessOrEqual(Const("TotalSeconds"), 8f);
    }

    [Test]
    public void Camera_ShouldLeaveFromAndReturnToThePlayersEyes()
    {
        float total = Const("TotalSeconds");
        Assert.AreEqual(1f, F("EyeWeight", 0f), 0.0001f);
        Assert.AreEqual(1f, F("EyeWeight", total), 0.0001f);
        Assert.AreEqual(0f, F("EyeWeight", Const("BlendInSeconds")), 0.0001f);
        Assert.AreEqual(0f, F("EyeWeight", total * 0.5f), 0.0001f);
        Assert.AreEqual(0f, F("EyeWeight", total - Const("ReturnSeconds")), 0.0001f);
        float previous = 1f;
        for (float t = 0.05f; t < Const("BlendInSeconds"); t += 0.05f)
        {
            float weight = F("EyeWeight", t);
            Assert.LessOrEqual(weight, previous);
            previous = weight;
        }
        // The cuts between shots happen while the camera is fully away from the player.
        for (int shot = 1; shot < ShotCount; shot++) Assert.AreEqual(0f, F("EyeWeight", F("ShotStart", shot)), 0.0001f);
        Assert.Less(F("ShotStart", ShotCount - 1) + Rig("BoxSeconds"), total - Const("ReturnSeconds") + 0.0001f,
            "The core has landed before the camera starts back.");
    }

    [TestCase(-1f)]
    [TestCase(1f)]
    public void Shots_ShouldBeTakenFromThePlayersSideAtASensibleHeight(float side)
    {
        for (int index = 0; index < ShotCount; index++)
        {
            object shot = Shot(index, side);
            foreach (string end in new[] { "From", "To" })
            {
                Vector3 position = V(shot, end + "Position");
                Vector3 focus = V(shot, end + "Focus");
                Assert.Greater(position.z * side, 0.9f, "Shot " + index + " stands on the player's side.");
                Assert.GreaterOrEqual(position.y, 0.55f, "Shot " + index + " is above the ground.");
                Assert.LessOrEqual(position.y, 2.2f);
                Assert.Greater(Vector3.Distance(position, focus), 1.4f, "Shot " + index + " is not inside what it shows.");
                Assert.AreEqual(0f, focus.z, 0.0001f);
            }
        }
    }

    [Test]
    public void Shots_ShouldMirrorWhenThePlayerStandsOnTheOtherSide()
    {
        for (int index = 0; index < ShotCount; index++)
        {
            Vector3 near = V(Shot(index, -1f), "FromPosition");
            Vector3 far = V(Shot(index, 1f), "FromPosition");
            Assert.AreEqual(near.x, far.x, 0.0001f);
            Assert.AreEqual(near.y, far.y, 0.0001f);
            Assert.AreEqual(-near.z, far.z, 0.0001f);
        }
        Assert.AreEqual(-1f, F("SideOf", -2.3f));
        Assert.AreEqual(-1f, F("SideOf", 0f));
        Assert.AreEqual(1f, F("SideOf", 2.3f));
    }

    [Test]
    public void LastShot_ShouldComeToRestOnTheCoreBox()
    {
        object shot = Shot(ShotCount - 1, -1f);
        Vector3 focus = V(shot, "ToFocus");
        Vector3 box = (Vector3)BackendTestReflection.GetField(T("BoringRigLayout"), "CoreBoxOffset");
        Assert.AreEqual(box.x, focus.x, 0.0001f);
        Assert.AreEqual(box.z, focus.z, 0.0001f);
        Assert.Less(focus.y, 0.3f);

        float landed = F("ShotStart", ShotCount - 1) + Rig("BoxSeconds");
        Pose(shot, landed, out Vector3 atLanding, out Vector3 focusAtLanding);
        Pose(shot, landed + 0.4f, out Vector3 later, out Vector3 focusLater);
        Assert.AreEqual(0f, Vector3.Distance(atLanding, later), 0.0001f, "The camera rests once the core has landed.");
        Assert.AreEqual(0f, Vector3.Distance(focusAtLanding, focus), 0.0001f);
        Assert.AreEqual(0f, Vector3.Distance(focusLater, focus), 0.0001f);

        // The earlier shots drift for their whole length instead.
        object hole = Shot(1, -1f);
        Pose(hole, F("ShotStart", 1), out Vector3 holeStart, out _);
        Pose(hole, F("ShotEnd", 1), out Vector3 holeEnd, out _);
        Assert.AreEqual(0f, Vector3.Distance(holeStart, V(hole, "FromPosition")), 0.0001f);
        Assert.AreEqual(0f, Vector3.Distance(holeEnd, V(hole, "ToPosition")), 0.0001f);
    }

    [Test]
    public void LetterboxBars_ShouldSlideInAndOutAndStayClearOfTheDepthGauge()
    {
        float total = Const("TotalSeconds");
        Assert.AreEqual(0f, F("BarAmount", 0f), 0.0001f);
        Assert.AreEqual(1f, F("BarAmount", Const("BarSeconds")), 0.0001f);
        Assert.AreEqual(1f, F("BarAmount", total * 0.5f), 0.0001f);
        Assert.AreEqual(0f, F("BarAmount", total), 0.0001f);

        foreach (bool touch in new[] { false, true })
        {
            foreach (bool portrait in new[] { false, true })
            {
                float bar = F("BarHeight", portrait ? 390f / 844f : 16f / 9f);
                Assert.LessOrEqual(bar, 0.08f, "The bars are thin.");
                object[] args = { touch, portrait, null, null };
                BackendTestReflection.InvokeStatic(T("UISystem.DrillDepthGauge"), "LayoutAnchors", args);
                Assert.GreaterOrEqual(((Vector2)args[2]).y, bar);
                Assert.LessOrEqual(((Vector2)args[3]).y, 1f - bar);
            }
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void DepthGauge_ShouldMoveToTheEdgeOfThePictureDuringTheSequence(bool portrait)
    {
        float bar = F("BarHeight", portrait ? 390f / 844f : 16f / 9f);
        object[] args = { portrait, null, null };
        BackendTestReflection.InvokeStatic(T("UISystem.DrillDepthGauge"), "CinematicAnchors", args);
        Vector2 min = (Vector2)args[1], max = (Vector2)args[2];
        Assert.GreaterOrEqual(min.y, bar, "Clear of the lower bar and its caption.");
        Assert.LessOrEqual(max.y, 1f - bar);
        Assert.Less(max.x, 0.25f, "Kept to the left edge, away from the rig in the middle.");
        Assert.Greater(max.x - min.x, 0.09f);
        Assert.Greater(max.y - min.y, 0.25f, "Still tall enough to read the layers.");
        if (portrait) Assert.Less(max.y, 0.35f, "On an upright phone it sits over the ground, below the rig.");
    }

    [Test]
    public void Hud_ShouldBeHiddenExceptTheDepthGauge()
    {
        foreach (string kept in new[] { "DrillDepthGaugeCanvas", "DrillCinematicCanvas" })
            Assert.IsTrue((bool)Static("KeepsCanvas", kept), kept + " stays visible.");
        foreach (string hidden in new[]
                 {
                     "GameToastCanvas", "QuestUICanvas", "CurrentToolCanvas", "CollectionGuidanceCanvas", "MobileControlsCanvas",
                     "DrillTowerInteractionCanvas", "QuestNpcMarker", "ControlGuideAccess", "InventoryUICanvas"
                 })
            Assert.IsFalse((bool)Static("KeepsCanvas", hidden), hidden + " is hidden.");
        Assert.AreEqual("DrillCinematicCanvas", (string)BackendTestReflection.GetField(Plan, "BarCanvasName"));
    }

    [Test]
    public void ScreenCanvases_ShouldBeKnownWhileTheyExist()
    {
        Type ui = T("UISystem.GameUI");
        var probe = new GameObject("ScreenCanvasProbe", typeof(Canvas));
        try
        {
            Canvas canvas = probe.GetComponent<Canvas>();
            BackendTestReflection.InvokeStatic(ui, "RegisterScreenCanvas", canvas);
            BackendTestReflection.InvokeStatic(ui, "RegisterScreenCanvas", canvas);
            var known = new List<Canvas>();
            BackendTestReflection.InvokeStatic(ui, "GetScreenCanvases", known);
            Assert.AreEqual(1, known.Count(found => found == canvas), "A canvas is registered once.");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(probe);
        }

        var left = new List<Canvas>();
        BackendTestReflection.InvokeStatic(ui, "GetScreenCanvases", left);
        Assert.IsFalse(left.Any(found => found == null), "A destroyed canvas drops out of the list.");
    }

    [Test]
    public void ScreenCanvases_BuiltByHandShouldRegisterThemselves()
    {
        // The sequence hides the canvases it is told about, so a script that puts a canvas on the
        // screen has to register it (GameUI.Canvas does this for the canvases it makes).
        string[] exempt = { "EncyclopediaDebugHelper.cs", "LocalizationDemo.cs" };
        string scripts = Path.Combine(Application.dataPath, "Scripts");
        foreach (string file in Directory.GetFiles(scripts, "*.cs", SearchOption.AllDirectories))
        {
            string path = file.Replace('\\', '/');
            if (path.Contains("/Editor/") || exempt.Contains(Path.GetFileName(path))) continue;
            string source = File.ReadAllText(file);
            if (!source.Contains("renderMode = RenderMode.ScreenSpaceOverlay")) continue;
            Assert.IsTrue(source.Contains("RegisterScreenCanvas("),
                Path.GetFileName(path) + " puts a canvas on the screen without registering it.");
        }
    }

    [Test]
    public void BlockedShot_ShouldStandInFrontOfWhatBlocksIt()
    {
        Assert.AreEqual(5f, F("ClearedDistance", 5f, 5f), 0.0001f, "A clear line of sight keeps the planned position.");
        Assert.AreEqual(5f, F("ClearedDistance", 5f, 8f), 0.0001f);

        float margin = Const("ObstacleMargin"), closest = Const("MinShotDistance");
        Assert.AreEqual(2f - margin, F("ClearedDistance", 5f, 2f), 0.0001f);
        // Planned 5 m back with a slope 1 m from the subject: the camera may not end up behind the slope.
        Assert.Less(F("ClearedDistance", 5f, 1f), 1f);
        for (float clear = 0.05f; clear < 5f; clear += 0.05f)
        {
            float distance = F("ClearedDistance", 5f, clear);
            if (distance < 0f) continue;
            Assert.LessOrEqual(distance, clear - margin + 0.0001f, "Blocked " + clear + " m out.");
            Assert.GreaterOrEqual(distance, closest - 0.0001f);
        }
        Assert.Less(F("ClearedDistance", 5f, closest), 0f, "With no room left the shot is taken from the player's view.");
    }

    [Test]
    public void NarrowScreen_ShouldPlaceTheCameraFurtherBack()
    {
        for (int shot = 0; shot < ShotCount; shot++)
        {
            Assert.AreEqual(1f, F("DistanceScale", 16f / 9f, shot), 0.0001f);
            Assert.AreEqual(1f, F("DistanceScale", 844f / 390f, shot), 0.0001f);
            float portrait = F("DistanceScale", 390f / 844f, shot);
            Assert.Greater(portrait, 1.2f);
            Assert.LessOrEqual(portrait, 1.9f);
        }
        Assert.Greater(F("DistanceScale", 390f / 844f, 0), F("DistanceScale", 390f / 844f, 1),
            "The opening shot has the widest subject, so it steps back the most.");

        Vector3 scaled = (Vector3)Static("ScaleFromFocus", new Vector3(0f, 1f, -4f), new Vector3(0f, 1f, 0f), 1.25f);
        Assert.AreEqual(-5f, scaled.z, 0.0001f);
        Assert.AreEqual(1f, scaled.y, 0.0001f);
    }

    [Test]
    public void CinematicLock_ShouldBlockGameplayOnlyWhileItsOwnerIsAlive()
    {
        Type state = T("Core.CinematicState");
        bool Playing() => (bool)BackendTestReflection.GetProperty(state, "IsPlaying");
        bool Blocked() => (bool)BackendTestReflection.GetProperty(T("Core.GameInputState"), "GameplayBlocked");
        bool Story() => (bool)BackendTestReflection.GetProperty(T("StorySystem.StoryDirector"), "IsStoryPlaybackActive");

        var owner = new GameObject("CinematicLockOwner");
        var other = new GameObject("CinematicLockOther");
        try
        {
            BackendTestReflection.InvokeStatic(state, "End", owner);
            Assert.IsFalse(Playing());
            bool storyBefore = Story();

            Assert.IsTrue((bool)BackendTestReflection.InvokeStatic(state, "Begin", owner));
            Assert.IsTrue(Playing());
            Assert.IsTrue(Blocked(), "Movement and tools are locked.");
            Assert.IsTrue(Story(), "Wheel, prompts and conversations treat it like story playback.");

            Assert.IsFalse((bool)BackendTestReflection.InvokeStatic(state, "Begin", other), "A second sequence cannot take over.");
            BackendTestReflection.InvokeStatic(state, "End", other);
            Assert.IsTrue(Playing(), "Only the owner releases the lock.");

            BackendTestReflection.InvokeStatic(state, "End", owner);
            Assert.IsFalse(Playing());
            Assert.AreEqual(storyBefore, Story());

            // A rig removed in the middle of its sequence must never leave the game locked.
            Assert.IsTrue((bool)BackendTestReflection.InvokeStatic(state, "Begin", owner));
            UnityEngine.Object.DestroyImmediate(owner);
            Assert.IsFalse(Playing());
            Assert.IsTrue((bool)BackendTestReflection.InvokeStatic(state, "Begin", other));
        }
        finally
        {
            BackendTestReflection.InvokeStatic(state, "End", other);
            if (owner != null) UnityEngine.Object.DestroyImmediate(owner);
            UnityEngine.Object.DestroyImmediate(other);
        }
    }

    [TestCase("zh-CN")]
    [TestCase("en-US")]
    [TestCase("ja-JP")]
    public void Captions_ShouldExistInEveryLanguage(string language)
    {
        string json = File.ReadAllText(Path.Combine(Application.dataPath, "Resources/Localization/Data/" + language + ".json"));
        for (int shot = 0; shot < ShotCount; shot++)
        {
            string key = (string)Static("CaptionKey", shot);
            CollectionAssert.Contains(CaptionKeys, key);
            StringAssert.Contains("\"" + key + "\"", json, language + " is missing " + key);
        }
        Assert.AreEqual(Static("CaptionKey", 0), Static("CaptionKey", 1), "Both drilling shots carry the drilling caption.");
    }

    private static void Pose(object shot, float seconds, out Vector3 position, out Vector3 focus)
    {
        object[] args = { shot, seconds, null, null };
        BackendTestReflection.InvokeStatic(Plan, "Pose", args);
        position = (Vector3)args[2];
        focus = (Vector3)args[3];
    }
}
