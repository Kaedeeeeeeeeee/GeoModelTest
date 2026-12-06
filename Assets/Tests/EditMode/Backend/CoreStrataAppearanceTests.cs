using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>Mesh data and materials that give a drill core its bedding and layer-boundary lines.</summary>
public class CoreStrataAppearanceTests
{
    private const float Radius = 0.1f;

    private static Type T => BackendTestReflection.GetType("CoreStrataAppearance");
    private static object Static(string method, params object[] args) => BackendTestReflection.InvokeStatic(T, method, args);
    private static Mesh Build(float height, float depthTop, bool top, bool bottom) =>
        (Mesh)Static("BuildSegmentMesh", Radius, height, depthTop, top, bottom);
    private static int Sides => (int)BackendTestReflection.GetField(T, "Sides");

    private static List<Vector4> Channel(Mesh mesh, int channel)
    {
        var values = new List<Vector4>();
        mesh.GetUVs(channel, values);
        return values;
    }

    [Test]
    public void SegmentMesh_ShouldKeepTheSizeOfTheOldCylinder()
    {
        Mesh mesh = Build(0.8f, 2.4f, false, false);
        Assert.AreEqual(0.8f, mesh.bounds.size.y, 0.0001f);
        Assert.AreEqual(Radius * 2f, mesh.bounds.size.x, 0.0001f);
        Assert.AreEqual(Vector3.zero.y, mesh.bounds.center.y, 0.0001f, "Segments are positioned by their centre.");
        Assert.AreEqual(Sides * 4 * 3, mesh.triangles.Length);
    }

    [Test]
    public void SegmentMesh_ShouldCarryDepthBelowTheSurface_SoBeddingContinuesIntoTheNextCore()
    {
        Mesh mesh = Build(0.8f, 2.4f, false, false);
        Vector3[] vertices = mesh.vertices;
        List<Vector4> core = Channel(mesh, 1);
        Assert.AreEqual(vertices.Length, core.Count);
        for (int i = 0; i < vertices.Length; i++)
        {
            float expectedDepth = vertices[i].y > 0f ? 2.4f : 3.2f;
            Assert.AreEqual(expectedDepth, core[i].x, 0.0001f, "vertex " + i);
            Assert.AreEqual(0.8f, core[i].y + core[i].z, 0.0001f, "Distances to both ends add up to the length.");
            Assert.AreEqual(vertices[i].y > 0f ? 0f : 0.8f, core[i].y, 0.0001f, "Distance below the top.");
        }
    }

    [Test]
    public void SegmentMesh_ShouldTileTheRockTextureByLength_NotStretchItOverTheSegment()
    {
        Vector2[] shortUv = Build(0.2f, 0f, false, false).uv;
        Vector2[] longUv = Build(1.8f, 0f, false, false).uv;
        float circumference = 2f * Mathf.PI * Radius;
        // Side vertices come first: bottom, top, bottom, top...
        Assert.AreEqual(0.2f / circumference, Mathf.Abs(shortUv[0].y - shortUv[1].y), 0.0001f);
        Assert.AreEqual(1.8f / circumference, Mathf.Abs(longUv[0].y - longUv[1].y), 0.0001f);
        Assert.AreEqual(0f, shortUv[0].x, 0.0001f);
        Assert.AreEqual(1f, shortUv[Sides * 2].x, 0.0001f, "The texture wraps exactly once around the core.");
    }

    [TestCase(true, false)]
    [TestCase(false, true)]
    [TestCase(true, true)]
    [TestCase(false, false)]
    public void SegmentMesh_ShouldMarkBoundaryLinesOnTheSideOnly(bool top, bool bottom)
    {
        Mesh mesh = Build(0.5f, 1f, top, bottom);
        List<Vector4> flags = Channel(mesh, 2);
        int sideCount = (Sides + 1) * 2;
        for (int i = 0; i < flags.Count; i++)
        {
            bool side = i < sideCount;
            Assert.AreEqual(side && top ? 1f : 0f, flags[i].x, "top flag, vertex " + i);
            Assert.AreEqual(side && bottom ? 1f : 0f, flags[i].y, "bottom flag, vertex " + i);
            Assert.AreEqual(1f, flags[i].z, "Core data marker.");
        }
    }

    [Test]
    public void SegmentMesh_ShouldFaceOutwards()
    {
        Mesh mesh = Build(0.5f, 0f, false, false);
        Vector3[] vertices = mesh.vertices;
        Vector3[] normals = mesh.normals;
        int[] triangles = mesh.triangles;
        for (int t = 0; t < triangles.Length; t += 3)
        {
            Vector3 a = vertices[triangles[t]], b = vertices[triangles[t + 1]], c = vertices[triangles[t + 2]];
            Vector3 face = Vector3.Cross(b - a, c - a);
            Vector3 stored = normals[triangles[t]] + normals[triangles[t + 1]] + normals[triangles[t + 2]];
            Assert.Greater(Vector3.Dot(face, stored), 0f, "triangle " + t / 3);
            Assert.Greater(Vector3.Dot(face, (a + b + c) / 3f), 0f, "triangle " + t / 3 + " faces away from the centre");
        }
    }

    [Test]
    public void Bedding_ShouldBeTheSameEveryTimeForALayer_AndDifferBetweenLayers()
    {
        string[] layers = { "向山層", "大年寺層", "青葉山層", "竜ノ口層", "亀岡層", "広瀬川凝灰岩部層" };
        var seeds = new List<float>();
        foreach (string layer in layers)
        {
            object first = Static("BeddingFor", layer);
            object second = Static("BeddingFor", layer);
            foreach (string field in new[] { "Seed", "CoarseBands", "FineBands", "BandStrength", "Wobble", "BedTint", "PaleTint" })
            {
                Assert.AreEqual(BackendTestReflection.GetField(first, field), BackendTestReflection.GetField(second, field), layer + "." + field);
            }
            seeds.Add((float)BackendTestReflection.GetField(first, "Seed"));
            Assert.That((float)BackendTestReflection.GetField(first, "BandStrength"), Is.InRange(0.24f, 0.34f));
            Assert.That((float)BackendTestReflection.GetField(first, "CoarseBands"), Is.InRange(5f, 11f));
        }
        Assert.AreEqual(layers.Length, seeds.Distinct().Count(), "Each stratum has its own bedding.");
        Assert.AreEqual(2166136261u, (uint)Static("StableHash", ""));
        Assert.AreEqual(0xE40C292Cu, (uint)Static("StableHash", "a"), "FNV-1a reference value.");
    }

    [Test]
    public void CoreMaterial_ShouldKeepTheStratumTextureAndTint_AndBeSharedPerLayer()
    {
        var texture = new Texture2D(2, 2);
        var stratum = new Material(Shader.Find("Standard")) { name = "Stratum" };
        stratum.SetTexture("_MainTex", texture);
        stratum.SetColor("_Color", new Color(0.8f, 0.7f, 0.6f, 1f));
        try
        {
            var core = (Material)Static("MaterialFor", stratum, "向山層");
            Assert.AreEqual("GeoModel/CoreStrata", core.shader.name, "The bedding shader ships in Resources.");
            Assert.IsTrue(core.shader.isSupported);
            // isSupported stays true when the surface shader fails to generate and Unity draws the error shader.
            Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(core.shader),
                string.Join("\n", UnityEditor.ShaderUtil.GetShaderMessages(core.shader).Select(m => m.message)));
            Assert.AreSame(texture, core.GetTexture("_MainTex"));
            Assert.AreEqual(new Color(0.8f, 0.7f, 0.6f, 1f), core.GetColor("_Color"));
            Assert.AreEqual(stratum.color, core.color, "Code that reads material.color still gets the stratum tint.");
            Assert.AreSame(core, Static("MaterialFor", stratum, "向山層"), "Every core of a layer shares one material.");
            Assert.AreNotSame(core, Static("MaterialFor", stratum, "大年寺層"));
            Assert.AreNotSame(stratum, core, "The stratum's own material is left untouched.");
            Assert.AreEqual("Standard", stratum.shader.name);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(stratum);
            UnityEngine.Object.DestroyImmediate(texture);
        }
    }

    [Test]
    public void CoreShader_ShouldCompileForWebGL_WithTheBusiestLightingVariant()
    {
        var shader = Resources.Load<Shader>((string)BackendTestReflection.GetField(T, "ShaderResource"));
        Assert.IsNotNull(shader);
        // Fog, shadows, light probes and vertex lights together use the most interpolators.
        string[] keywords = { "DIRECTIONAL", "LIGHTPROBE_SH", "SHADOWS_SCREEN", "VERTEXLIGHT_ON", "FOG_EXP2" };
        var data = UnityEditor.ShaderUtil.GetShaderData(shader);
        var sub = data.GetSubshader(0);
        Assert.Greater(sub.PassCount, 1, "The surface shader generated its own passes instead of the error shader.");
        for (int p = 0; p < sub.PassCount; p++)
        {
            var pass = sub.GetPass(p);
            foreach (var stage in new[] { UnityEditor.Rendering.ShaderType.Vertex, UnityEditor.Rendering.ShaderType.Fragment })
            {
                if (!pass.HasShaderStage(stage)) continue;
                var result = pass.CompileVariant(stage, keywords, UnityEditor.Rendering.ShaderCompilerPlatform.GLES3x,
                    UnityEditor.BuildTarget.WebGL);
                Assert.IsTrue(result.Success, pass.Name + " " + stage + ": " +
                    string.Join("\n", result.Messages.Select(m => m.message)));
            }
        }
    }
}
