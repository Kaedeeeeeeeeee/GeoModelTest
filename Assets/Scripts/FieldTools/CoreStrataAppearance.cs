using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// How a drill core looks: each layer segment keeps its stratum's rock texture and gains bedding
/// inside the layer plus a dark line where the core crosses into another layer.
/// The strata themselves are not changed; only the core's mesh data and material are.
/// The drawing is done by Resources/Shaders/CoreStrata.shader from the mesh channels written here.
/// </summary>
public static class CoreStrataAppearance
{
    public const string ShaderResource = "Shaders/CoreStrata";
    public const int Sides = 20;
    /// <summary>Width (m) and darkness of the line where a core passes into another layer.</summary>
    public const float LineWidth = 0.02f;
    public const float LineDarkness = 0.7f;

    /// <summary>Bedding of one stratum. Always the same for the same layer name.</summary>
    public readonly struct Bedding
    {
        public readonly float Seed;
        public readonly float CoarseBands;
        public readonly float FineBands;
        public readonly float BandStrength;
        public readonly float Wobble;
        public readonly Color BedTint;
        public readonly Color PaleTint;

        public Bedding(float seed, float coarseBands, float fineBands, float bandStrength, float wobble,
            Color bedTint, Color paleTint)
        {
            Seed = seed;
            CoarseBands = coarseBands;
            FineBands = fineBands;
            BandStrength = bandStrength;
            Wobble = wobble;
            BedTint = bedTint;
            PaleTint = paleTint;
        }
    }

    private static readonly Dictionary<Material, Dictionary<string, Material>> MaterialCache =
        new Dictionary<Material, Dictionary<string, Material>>();
    private static Shader shader;
    private static bool shaderLoaded;

    /// <summary>FNV-1a. string.GetHashCode is not guaranteed to match between editor and player.</summary>
    public static uint StableHash(string text)
    {
        uint hash = 2166136261u;
        if (text == null) return hash;
        foreach (char c in text)
        {
            hash ^= c;
            hash *= 16777619u;
        }
        return hash;
    }

    private static float Next01(ref uint state)
    {
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        return (state & 0xFFFFFF) / (float)0x1000000;
    }

    public static Bedding BeddingFor(string layerName)
    {
        uint state = StableHash(layerName);
        if (state == 0) state = 1;
        // The first outputs of xorshift follow the seed closely; skip a few.
        for (int i = 0; i < 4; i++) Next01(ref state);

        float seed = Next01(ref state) * 40f;
        float coarse = Mathf.Lerp(5f, 11f, Next01(ref state));
        float fine = Mathf.Lerp(26f, 52f, Next01(ref state));
        float strength = Mathf.Lerp(0.24f, 0.34f, Next01(ref state));
        float wobble = Mathf.Lerp(0.008f, 0.03f, Next01(ref state));
        // Warm (iron-stained) or cool (clay-rich) beds; pale laminae read as ash or sand.
        bool warm = Next01(ref state) < 0.5f;
        float tintAmount = Mathf.Lerp(0.35f, 0.6f, Next01(ref state));
        Color bedTint = warm ? new Color(1f, 0.90f, 0.76f, tintAmount) : new Color(0.86f, 0.93f, 1f, tintAmount);
        Color paleTint = new Color(0.86f, 0.85f, 0.80f, Mathf.Lerp(0.18f, 0.32f, Next01(ref state)));
        return new Bedding(seed, coarse, fine, strength, wobble, bedTint, paleTint);
    }

    /// <summary>
    /// A core segment standing upright around its own centre.
    /// <paramref name="depthTop"/> is the depth below the surface of the segment's top, in metres.
    /// A boundary line is drawn at an end only where the core really passes into another layer there,
    /// not where the 2 m core was simply cut.
    /// </summary>
    public static Mesh BuildSegmentMesh(float radius, float height, float depthTop, bool lineAtTop, bool lineAtBottom)
    {
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var core = new List<Vector4>();
        var flags = new List<Vector4>();
        var triangles = new List<int>();

        float half = height * 0.5f;
        float circumference = Mathf.Max(0.0001f, 2f * Mathf.PI * radius);
        float depthBottom = depthTop + height;
        var sideFlags = new Vector4(lineAtTop ? 1f : 0f, lineAtBottom ? 1f : 0f, 1f, 0f);
        // The ends carry no boundary line, or a marked end would be dark all over.
        var capFlags = new Vector4(0f, 0f, 1f, 0f);

        // Side: one extra column so the texture wraps once around without a reversed seam.
        for (int i = 0; i <= Sides; i++)
        {
            float turn = (float)i / Sides;
            float angle = turn * 2f * Mathf.PI;
            var outward = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));

            vertices.Add(outward * radius + Vector3.down * half);
            normals.Add(outward);
            uvs.Add(new Vector2(turn, -depthBottom / circumference));
            core.Add(new Vector4(depthBottom, height, 0f, turn));
            flags.Add(sideFlags);

            vertices.Add(outward * radius + Vector3.up * half);
            normals.Add(outward);
            uvs.Add(new Vector2(turn, -depthTop / circumference));
            core.Add(new Vector4(depthTop, 0f, height, turn));
            flags.Add(sideFlags);
        }

        for (int i = 0; i < Sides; i++)
        {
            int bottom = i * 2, top = bottom + 1, nextBottom = bottom + 2, nextTop = bottom + 3;
            triangles.Add(bottom); triangles.Add(top); triangles.Add(nextBottom);
            triangles.Add(nextBottom); triangles.Add(top); triangles.Add(nextTop);
        }

        AddCap(false);
        AddCap(true);

        void AddCap(bool isTop)
        {
            float y = isTop ? half : -half;
            float depth = isTop ? depthTop : depthBottom;
            Vector3 normal = isTop ? Vector3.up : Vector3.down;
            int centre = vertices.Count;

            vertices.Add(new Vector3(0f, y, 0f));
            normals.Add(normal);
            uvs.Add(new Vector2(0.5f, 0.5f));
            core.Add(new Vector4(depth, isTop ? 0f : height, isTop ? height : 0f, 0f));
            flags.Add(capFlags);

            for (int i = 0; i < Sides; i++)
            {
                float turn = (float)i / Sides;
                float angle = turn * 2f * Mathf.PI;
                float x = Mathf.Cos(angle) * radius, z = Mathf.Sin(angle) * radius;
                vertices.Add(new Vector3(x, y, z));
                normals.Add(normal);
                uvs.Add(new Vector2(0.5f + x / circumference, 0.5f + z / circumference));
                core.Add(new Vector4(depth, isTop ? 0f : height, isTop ? height : 0f, turn));
                flags.Add(capFlags);
            }

            for (int i = 0; i < Sides; i++)
            {
                int current = centre + 1 + i;
                int next = centre + 1 + (i + 1) % Sides;
                triangles.Add(centre);
                if (isTop) { triangles.Add(next); triangles.Add(current); }
                else { triangles.Add(current); triangles.Add(next); }
            }
        }

        var mesh = new Mesh { name = "CoreSegmentMesh" };
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.SetUVs(1, core);
        mesh.SetUVs(2, flags);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// The material a core segment of this layer is drawn with: the stratum's own texture and tint
    /// under the bedding shader. One material per stratum material and layer name, shared by every core.
    /// Returns <paramref name="layerMaterial"/> itself when the shader is unavailable.
    /// </summary>
    public static Material MaterialFor(Material layerMaterial, string layerName)
    {
        if (layerMaterial == null) return null;
        Shader coreShader = LoadShader();
        if (coreShader == null) return layerMaterial;

        string key = layerName ?? "";
        if (!MaterialCache.TryGetValue(layerMaterial, out Dictionary<string, Material> byLayer))
        {
            byLayer = new Dictionary<string, Material>();
            MaterialCache[layerMaterial] = byLayer;
        }
        if (byLayer.TryGetValue(key, out Material cached) && cached != null) return cached;

        var material = new Material(coreShader) { name = layerMaterial.name + "_Core" };
        Texture texture = layerMaterial.HasProperty("_MainTex") ? layerMaterial.GetTexture("_MainTex") :
            layerMaterial.HasProperty("_BaseMap") ? layerMaterial.GetTexture("_BaseMap") : null;
        // The stratum's own tiling is meant for a terrain-sized mesh; the core mesh carries metric UVs.
        material.SetTexture("_MainTex", texture);
        Color tint = layerMaterial.HasProperty("_Color") ? layerMaterial.GetColor("_Color") :
            layerMaterial.HasProperty("_BaseColor") ? layerMaterial.GetColor("_BaseColor") : Color.white;
        material.SetColor("_Color", tint);

        Bedding bedding = BeddingFor(key);
        material.SetFloat("_Seed", bedding.Seed);
        material.SetFloat("_CoarseBands", bedding.CoarseBands);
        material.SetFloat("_FineBands", bedding.FineBands);
        material.SetFloat("_BandStrength", bedding.BandStrength);
        material.SetFloat("_Wobble", bedding.Wobble);
        material.SetColor("_BedTint", bedding.BedTint);
        material.SetColor("_PaleTint", bedding.PaleTint);
        material.SetFloat("_LineWidth", LineWidth);
        material.SetFloat("_LineDarkness", LineDarkness);

        byLayer[key] = material;
        return material;
    }

    private static Shader LoadShader()
    {
        if (!shaderLoaded || shader == null)
        {
            shader = Resources.Load<Shader>(ShaderResource);
            shaderLoaded = true;
        }
        return shader;
    }
}
