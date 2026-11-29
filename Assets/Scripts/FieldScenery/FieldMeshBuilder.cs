using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Collects vertex-coloured, flat-shaded triangles in world space and turns them into one mesh.
/// The field scenery is built from a handful of procedural shapes (no imported assets), merged
/// per chunk so that the whole decoration costs only a few draw calls.
/// </summary>
public sealed class FieldMeshBuilder
{
    private readonly List<Vector3> _vertices = new List<Vector3>();
    private readonly List<Vector3> _normals = new List<Vector3>();
    private readonly List<Color32> _colors = new List<Color32>();
    private readonly List<int> _indices = new List<int>();

    public int VertexCount => _vertices.Count;
    public int TriangleCount => _indices.Count / 3;
    public bool IsEmpty => _indices.Count == 0;

    /// <summary>Flat-shaded triangle (its own three vertices and face normal).</summary>
    public void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color)
    {
        Vector3 n = Vector3.Cross(b - a, c - a);
        if (n.sqrMagnitude < 1e-12f) return;
        n.Normalize();
        int start = _vertices.Count;
        _vertices.Add(a); _vertices.Add(b); _vertices.Add(c);
        _normals.Add(n); _normals.Add(n); _normals.Add(n);
        Color32 c32 = color;
        _colors.Add(c32); _colors.Add(c32); _colors.Add(c32);
        _indices.Add(start); _indices.Add(start + 1); _indices.Add(start + 2);
    }

    /// <summary>Triangle with a given normal on every vertex (used for grass blades and ground strips).</summary>
    public void Triangle(Vector3 a, Vector3 b, Vector3 c, Color ca, Color cb, Color cc, Vector3 normal)
    {
        int start = _vertices.Count;
        _vertices.Add(a); _vertices.Add(b); _vertices.Add(c);
        _normals.Add(normal); _normals.Add(normal); _normals.Add(normal);
        _colors.Add(ca); _colors.Add(cb); _colors.Add(cc);
        _indices.Add(start); _indices.Add(start + 1); _indices.Add(start + 2);
    }

    public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
    {
        Triangle(a, b, c, color);
        Triangle(a, c, d, color);
    }

    /// <summary>Axis-aligned box in the local frame of <paramref name="m"/>.</summary>
    public void Box(Matrix4x4 m, Vector3 center, Vector3 size, Color color)
    {
        Vector3 h = size * 0.5f;
        Vector3 P(float x, float y, float z) => m.MultiplyPoint3x4(center + new Vector3(x * h.x, y * h.y, z * h.z));
        Vector3 p000 = P(-1, -1, -1), p100 = P(1, -1, -1), p010 = P(-1, 1, -1), p110 = P(1, 1, -1);
        Vector3 p001 = P(-1, -1, 1), p101 = P(1, -1, 1), p011 = P(-1, 1, 1), p111 = P(1, 1, 1);
        Quad(p000, p010, p110, p100, color); // -z
        Quad(p101, p111, p011, p001, color); // +z
        Quad(p001, p011, p010, p000, color); // -x
        Quad(p100, p110, p111, p101, color); // +x
        Quad(p010, p011, p111, p110, color); // +y
        Quad(p001, p000, p100, p101, color); // -y
    }

    /// <summary>Open-ended frustum (cylinder when the radii match) with an optional top cap.</summary>
    public void Frustum(Matrix4x4 m, float y0, float y1, float r0, float r1, int sides, Color color, bool capTop, float twist = 0f)
    {
        for (int i = 0; i < sides; i++)
        {
            float a0 = (i / (float)sides) * Mathf.PI * 2f + twist;
            float a1 = ((i + 1) / (float)sides) * Mathf.PI * 2f + twist;
            Vector3 b0 = m.MultiplyPoint3x4(new Vector3(Mathf.Cos(a0) * r0, y0, Mathf.Sin(a0) * r0));
            Vector3 b1 = m.MultiplyPoint3x4(new Vector3(Mathf.Cos(a1) * r0, y0, Mathf.Sin(a1) * r0));
            Vector3 t0 = m.MultiplyPoint3x4(new Vector3(Mathf.Cos(a0) * r1, y1, Mathf.Sin(a0) * r1));
            Vector3 t1 = m.MultiplyPoint3x4(new Vector3(Mathf.Cos(a1) * r1, y1, Mathf.Sin(a1) * r1));
            if (r1 > 0.0001f) Quad(b0, t0, t1, b1, color);
            else Triangle(b0, t0, b1, color);
            if (capTop && r1 > 0.0001f)
            {
                Vector3 top = m.MultiplyPoint3x4(new Vector3(0f, y1, 0f));
                Triangle(t0, top, t1, color);
            }
        }
    }

    /// <summary>Cone from a ring at <paramref name="y0"/> to an apex.</summary>
    public void Cone(Matrix4x4 m, float y0, float apexY, float radius, int sides, Color color, float twist = 0f, bool capBottom = false)
    {
        Frustum(m, y0, apexY, radius, 0f, sides, color, false, twist);
        if (!capBottom) return;
        Vector3 center = m.MultiplyPoint3x4(new Vector3(0f, y0, 0f));
        for (int i = 0; i < sides; i++)
        {
            float a0 = (i / (float)sides) * Mathf.PI * 2f + twist;
            float a1 = ((i + 1) / (float)sides) * Mathf.PI * 2f + twist;
            Vector3 b0 = m.MultiplyPoint3x4(new Vector3(Mathf.Cos(a0) * radius, y0, Mathf.Sin(a0) * radius));
            Vector3 b1 = m.MultiplyPoint3x4(new Vector3(Mathf.Cos(a1) * radius, y0, Mathf.Sin(a1) * radius));
            Triangle(center, b0, b1, color);
        }
    }

    /// <summary>Low-poly lumpy blob (octahedron subdivided once, vertices jittered). 32 triangles.</summary>
    public void Blob(Matrix4x4 m, Vector3 radii, Color color, System.Random rng, float lumpiness, Color? shade = null)
    {
        Vector3[] baseVerts =
        {
            Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back
        };
        int[,] faces =
        {
            { 0, 4, 3 }, { 0, 3, 5 }, { 0, 5, 2 }, { 0, 2, 4 },
            { 1, 3, 4 }, { 1, 5, 3 }, { 1, 2, 5 }, { 1, 4, 2 }
        };

        // One jitter per unique direction so shared edges stay closed.
        var jitter = new Dictionary<Vector3Int, float>();
        float J(Vector3 dir)
        {
            var key = Vector3Int.RoundToInt(dir * 1000f);
            if (!jitter.TryGetValue(key, out float value))
            {
                value = 1f + ((float)rng.NextDouble() * 2f - 1f) * lumpiness;
                jitter[key] = value;
            }
            return value;
        }
        Vector3 P(Vector3 dir)
        {
            dir.Normalize();
            float s = J(dir);
            return m.MultiplyPoint3x4(new Vector3(dir.x * radii.x, dir.y * radii.y, dir.z * radii.z) * s);
        }

        Color lower = shade ?? color * 0.82f;
        lower.a = 1f;
        for (int f = 0; f < faces.GetLength(0); f++)
        {
            Vector3 a = baseVerts[faces[f, 0]], b = baseVerts[faces[f, 1]], c = baseVerts[faces[f, 2]];
            Vector3 ab = (a + b) * 0.5f, bc = (b + c) * 0.5f, ca = (c + a) * 0.5f;
            Color tone = a.y < 0f ? lower : color;
            Triangle(P(a), P(ab), P(ca), tone);
            Triangle(P(ab), P(b), P(bc), tone);
            Triangle(P(ca), P(bc), P(c), tone);
            Triangle(P(ab), P(bc), P(ca), tone);
        }
    }

    public Mesh ToMesh(string name)
    {
        var mesh = new Mesh { name = name };
        if (_vertices.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(_vertices);
        mesh.SetNormals(_normals);
        mesh.SetColors(_colors);
        mesh.SetTriangles(_indices, 0, true);
        mesh.UploadMeshData(true);
        return mesh;
    }
}
