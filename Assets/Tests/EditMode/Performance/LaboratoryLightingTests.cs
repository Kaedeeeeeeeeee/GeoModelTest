using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public class LaboratoryLightingTests
{
    private const string ScenePath =
        "Assets/3D Laboratory Environment with Appratus/Scenes/Laboratory Scene.unity";

    private Scene _scene;

    [SetUp]
    public void LoadRoom()
    {
        _scene = EditorSceneManager.OpenPreviewScene(ScenePath);
    }

    [TearDown]
    public void CloseRoom()
    {
        EditorSceneManager.ClosePreviewScene(_scene);
    }

    [Test]
    public void Room_Should_UseOnlyBakedLightsAndIncludeProbes()
    {
        var roots = _scene.GetRootGameObjects();
        var lights = roots.SelectMany(root => root.GetComponentsInChildren<Light>(true)).ToArray();
        Assert.That(lights, Is.Not.Empty);
        Assert.That(lights.All(light => light.lightmapBakeType == LightmapBakeType.Baked), Is.True);
        Assert.That(roots.SelectMany(root => root.GetComponentsInChildren<LightProbeGroup>(true))
            .Sum(group => group.probePositions.Length), Is.GreaterThan(0));
        var maps = AssetDatabase.GetDependencies(ScenePath)
            .Where(path => path.EndsWith("_comp_light.exr")).ToArray();
        Assert.That(maps.Length, Is.InRange(1, 2));
        foreach (string path in maps)
        {
            var map = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            Assert.That(Mathf.Max(map.width, map.height), Is.LessThanOrEqualTo(1024));
        }
    }

    [Test]
    public void Collection_Should_ShareOneMaterialAndStayWithinItsGeometryBudget()
    {
        var collection = _scene.GetRootGameObjects().Single(root => root.name == "Geoscience collection");
        var meshes = collection.GetComponentsInChildren<MeshFilter>(true);
        Assert.That(meshes, Is.Not.Empty);
        int triangles = meshes.Sum(filter => (int)filter.sharedMesh.GetIndexCount(0) / 3);
        Assert.That(triangles, Is.InRange(1, 10000));
        foreach (var filter in meshes)
        {
            Assert.That(filter.sharedMesh.subMeshCount, Is.EqualTo(1));
            Assert.That(GameObjectUtility.AreStaticEditorFlagsSet(filter.gameObject,
                StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI), Is.True, filter.name);
        }

        var materials = collection.GetComponentsInChildren<MeshRenderer>(true)
            .SelectMany(renderer => renderer.sharedMaterials).Distinct().ToArray();
        Assert.That(materials.Length, Is.EqualTo(1));
        var atlas = materials[0].mainTexture;
        Assert.That(Mathf.Max(atlas.width, atlas.height), Is.LessThanOrEqualTo(1024));
        Assert.That(collection.GetComponentsInChildren<Collider>(true), Is.Empty);
    }
}
