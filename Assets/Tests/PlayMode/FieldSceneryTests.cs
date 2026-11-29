using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>
/// The run-time field dressing (FieldScenery) in the real MainScene: it must build quickly, stay within a
/// small triangle budget, leave the strata materials that sampling copies untouched and add no colliders.
/// Set GEOMODEL_SCENERY_CAPTURE to an output folder to also write before/after screenshots and notes.
/// </summary>
public class FieldSceneryTests
{
    private const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
    private static Type T(string name) => Type.GetType(name + ", Assembly-CSharp", true);
    private static object Get(object target, string name)
    {
        var type = target as Type ?? target.GetType();
        var instance = target is Type ? null : target;
        var p = type.GetProperty(name, Flags);
        if (p != null) return p.GetValue(instance);
        return type.GetField(name, Flags).GetValue(instance);
    }
    private static object Call(object target, string name, params object[] args)
    {
        var type = target as Type ?? target.GetType();
        var method = type.GetMethods(Flags).First(m => m.Name == name && m.GetParameters().Length == args.Length);
        return method.Invoke(target is Type ? null : target, args);
    }

    private readonly RealSceneFixtureCleanup _cleanup = new RealSceneFixtureCleanup();
    private UnityEngine.Object _backend;
    private bool _backendEnabled;
    private Component _scenery;

    [UnitySetUp]
    public IEnumerator SetUp()
    {
        _cleanup.Capture();
        _backend = Resources.Load("BackendSettings");
        if (_backend != null)
        {
            var field = _backend.GetType().GetField("enableBackend", Flags);
            _backendEnabled = (bool)field.GetValue(_backend);
            field.SetValue(_backend, false);
        }
        Call(T("ProgressResetService"), "ResetAll");
        PlayerPrefs.SetString("StoryFlags", "story.main.rescue|story.lab.intro|story.field.phase_intro|story.chapter4.sample_intro");
        PlayerPrefs.SetInt("MainScene.ClassRoom.Hidden", 1);
        PlayerPrefs.SetInt("FirstControlGuide.Completed.v2", 1);
        PlayerPrefs.SetInt("FirstControlGuide.FieldCompleted.v1", 1);
        Call(Get(T("StorySystem.StoryDirector"), "Instance"), "ReloadFlags");
        yield return SceneManager.LoadSceneAsync("MainScene");

        float waited = 0f;
        while (waited < 20f)
        {
            _scenery = (Component)Get(T("FieldScenery"), "Current");
            if (_scenery != null && (bool)Get(_scenery, "IsBuilt")) break;
            waited += Time.unscaledDeltaTime;
            yield return null;
        }
        Assert.IsNotNull(_scenery, "MainScene gets a FieldScenery component on load.");
        Assert.IsTrue((bool)Get(_scenery, "IsBuilt"), "The field scenery finishes building within 20 s.");
        var director = Get(T("StorySystem.StoryDirector"), "Instance");
        Call(director, "CancelPlayback");
        Call(Get(T("QuestSystem.QuestManager"), "Instance"), "CancelPendingPlayback");
        Call(T("Core.GameInputState"), "ReleaseAll");
        Time.timeScale = 1f;
    }

    [UnityTearDown]
    public IEnumerator TearDown()
    {
        if (_backend != null) _backend.GetType().GetField("enableBackend", Flags).SetValue(_backend, _backendEnabled);
        Call(T("ProgressResetService"), "ResetAll");
        yield return _cleanup.Restore();
    }

    [UnityTest]
    public IEnumerator FieldScenery_ShouldStayCheapAndLeaveSamplingAlone()
    {
        // 1. fog
        Assert.IsTrue(RenderSettings.fog, "Field fog is on.");
        Assert.AreEqual(FogMode.Linear, RenderSettings.fogMode);
        Assert.Greater(RenderSettings.fogStartDistance, 30f, "Fog starts beyond the outcrop views.");

        // 2. grass coat: an extra slot, never the stratum's own (sampled) material.
        var strata = UnityEngine.Object.FindObjectsByType(T("GeologyLayer"), FindObjectsInactive.Exclude, FindObjectsSortMode.None)
            .Cast<Component>()
            .Select(layer => layer.GetComponent<MeshRenderer>())
            .Where(renderer => renderer != null && (renderer.bounds.size.x >= 20f || renderer.bounds.size.z >= 20f))
            .ToArray();
        Assert.Greater(strata.Length, 0, "MainScene has terrain-sized strata.");
        Assert.AreEqual(strata.Length, (int)Get(_scenery, "GroundCoverRendererCount"));
        foreach (var renderer in strata)
        {
            var materials = renderer.sharedMaterials;
            Assert.GreaterOrEqual(materials.Length, 2, renderer.name + " has the grass coat slot.");
            Assert.AreEqual("GeoModel/FieldGroundCover", materials[materials.Length - 1].shader.name, renderer.name);
            Assert.AreNotEqual("GeoModel/FieldGroundCover", renderer.sharedMaterial.shader.name,
                renderer.name + ": sharedMaterial (copied into samples) stays the stratum material.");
        }

        // 3 + 4. vegetation, path and props: no colliders, small budget.
        Assert.AreEqual(0, _scenery.GetComponentsInChildren<Collider>(true).Length, "Scenery never blocks walking, tools or sampling rays.");
        int triangles = (int)Get(_scenery, "TriangleCount");
        int meshes = (int)Get(_scenery, "MeshCount");
        Assert.Greater(triangles, 5000, "Vegetation was actually placed along the route.");
        Assert.Less(triangles, 150000, "Scenery stays within the weak-PC triangle budget.");
        Assert.Less(meshes, 80, "Scenery is merged into a few dozen draw calls at most.");
        Assert.Less((float)Get(_scenery, "BuildSeconds"), 5f, "Building the scenery is quick even in the editor.");

        // Hammer faces stay in clear view: the eye-to-face ray still lands on a stratum.
        var targets = FieldSiteTestData.GetHammerTargetsFromMainScene();
        for (int i = 0; i < targets.Length; i++)
        {
            Vector3 eye = targets[i].position + Vector3.up * 1.08f;
            Vector3 face = FieldSiteTestData.HammerFacePoints[i];
            Assert.IsTrue(Physics.Raycast(eye, (face - eye).normalized, out RaycastHit hit, 5f), "Site " + i + " face is reachable.");
            Assert.IsNotNull(hit.collider.GetComponentInParent(T("GeologyLayer")), "Site " + i + " face is still the stratum.");
        }

        // The before/after switch used for comparisons restores the scene's own state.
        Call(_scenery, "SetDressingVisible", false);
        Assert.IsTrue(strata.All(r => r.sharedMaterials.All(m => m == null || m.shader.name != "GeoModel/FieldGroundCover")));
        Call(_scenery, "SetDressingVisible", true);
        Assert.IsTrue(RenderSettings.fog);
        Assert.AreEqual(strata.Length, (int)Get(_scenery, "GroundCoverRendererCount"));

        string output = Environment.GetEnvironmentVariable("GEOMODEL_SCENERY_CAPTURE");
        if (!string.IsNullOrEmpty(output)) yield return CaptureBeforeAfter(output, targets);
    }

    // ------------------------------------------------------------------ opt-in capture

    private IEnumerator CaptureBeforeAfter(string output, Transform[] targets)
    {
        Directory.CreateDirectory(output);
        var notes = new List<string>
        {
            "triangles = " + Get(_scenery, "TriangleCount"),
            "meshes = " + Get(_scenery, "MeshCount"),
            "groundCoverRenderers = " + Get(_scenery, "GroundCoverRendererCount"),
            "buildSeconds = " + ((float)Get(_scenery, "BuildSeconds")).ToString("0.000"),
            "buildFrames = " + Get(_scenery, "BuildFrames"),
            "groundRays = " + Get(_scenery, "GroundRayCount"),
            "qualityLevel = " + QualitySettings.GetQualityLevel() + " (" + QualitySettings.names[QualitySettings.GetQualityLevel()] + ")",
        };

        Vector3 arrival = (Vector3)T("FieldSiteLayout").GetField("ArrivalPosition").GetValue(null);
        Quaternion arrivalRotation = (Quaternion)T("FieldSiteLayout").GetField("ArrivalRotation").GetValue(null);
        Vector3 drill = (Vector3)T("FieldSiteLayout").GetField("DrillPosition").GetValue(null);
        Vector3 forward = arrivalRotation * Vector3.forward;

        var views = new List<(string name, Vector3 position, Vector3 lookAt)>
        {
            ("01-arrival-player-view", arrival + Vector3.up * 1.6f, arrival + Vector3.up * 1.2f + forward * 20f),
            ("02-arrival-look-back", arrival + Vector3.up * 1.6f + forward * 4f, arrival - forward * 8f),
            ("03-site-a", InFrontOfFace(targets[0].position, FieldSiteTestData.HammerFacePoints[0], 6f), FieldSiteTestData.HammerFacePoints[0]),
            ("04-site-b-and-drill", drill + new Vector3(-9f, 5f, -9f), drill),
            ("05-site-c", InFrontOfFace(targets[2].position, FieldSiteTestData.HammerFacePoints[2], 4.5f), FieldSiteTestData.HammerFacePoints[2]),
            ("06-mountain-panorama", drill + new Vector3(-30f, 22f, 30f), drill + new Vector3(10f, 0f, -15f)),
            ("07-route-overview", arrival + new Vector3(-25f, 45f, 25f), (arrival + drill) * 0.5f),
        };

        foreach (var view in views)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                bool visible = pass == 0;
                Call(_scenery, "SetDressingVisible", visible);
                // Distance culling follows the capture camera, not the player's.
                Call(_scenery, "UpdateCullingFrom", view.position);
                yield return null;
                yield return Render(view.position, view.lookAt, Path.Combine(output, view.name + (visible ? "" : "-before") + ".png"));
            }
        }
        Call(_scenery, "SetDressingVisible", true);
        File.WriteAllLines(Path.Combine(output, "notes.txt"), notes);
    }

    /// <summary>A standing eye some metres back from a cliff face (horizontally), 1.7 m above the ground there.</summary>
    private static Vector3 InFrontOfFace(Vector3 foot, Vector3 face, float distance)
    {
        Vector3 back = Vector3.ProjectOnPlane(foot - face, Vector3.up);
        if (back.sqrMagnitude < 1e-4f) back = Vector3.back;
        Vector3 at = foot + back.normalized * distance;
        float ground = foot.y;
        if (Physics.Raycast(at + Vector3.up * 200f, Vector3.down, out RaycastHit hit, 400f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            ground = hit.point.y;
        return new Vector3(at.x, ground + 1.7f, at.z);
    }

    private static IEnumerator Render(Vector3 position, Vector3 lookAt, string path)
    {
        var main = Camera.main;
        var go = new GameObject("SceneryCaptureCamera");
        var camera = go.AddComponent<Camera>();
        if (main != null) camera.CopyFrom(main);
        camera.nearClipPlane = 0.05f;
        camera.farClipPlane = 1000f;
        camera.fieldOfView = 60f;
        go.transform.position = position;
        go.transform.LookAt(lookAt);
        camera.enabled = false;
        yield return null;
        const int width = 1280, height = 720;
        var target = new RenderTexture(width, height, 24);
        var previous = RenderTexture.active;
        var capture = new Texture2D(width, height, TextureFormat.RGB24, false);
        try
        {
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            capture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            capture.Apply();
            File.WriteAllBytes(path, capture.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = previous;
            target.Release();
            UnityEngine.Object.Destroy(target);
            UnityEngine.Object.Destroy(capture);
            UnityEngine.Object.Destroy(go);
        }
    }
}
