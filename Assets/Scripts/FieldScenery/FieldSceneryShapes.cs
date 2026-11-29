using UnityEngine;

/// <summary>
/// Procedural low-poly shapes for the field scenery: grass tufts, bushes, rocks, Japanese cedar
/// and broadleaf trees, and a few field-survey props. "Realistic shape, slightly cartoon material",
/// matching the field tools. Triangle budgets are noted on each shape.
/// </summary>
public static class FieldSceneryShapes
{
    private static Color Vary(Color c, System.Random rng, float amount)
    {
        float k = 1f + ((float)rng.NextDouble() * 2f - 1f) * amount;
        return new Color(Mathf.Clamp01(c.r * k), Mathf.Clamp01(c.g * k), Mathf.Clamp01(c.b * k), 1f);
    }

    private static float Range(System.Random rng, float min, float max) => min + (float)rng.NextDouble() * (max - min);

    private static Matrix4x4 Place(Vector3 position, float yaw, float scale = 1f)
    {
        return Matrix4x4.TRS(position, Quaternion.Euler(0f, yaw, 0f), Vector3.one * scale);
    }

    // ---------------------------------------------------------------- vegetation

    /// <summary>Grass tuft: 5–7 blades, about 6 triangles, occasionally with small flowers. Needs Cull Off.</summary>
    public static void GrassTuft(FieldMeshBuilder b, Vector3 ground, System.Random rng)
    {
        Color baseColor = Vary(new Color(0.22f, 0.36f, 0.13f), rng, 0.15f);
        Color tipColor = Vary(new Color(0.55f, 0.70f, 0.30f), rng, 0.12f);
        int blades = rng.Next(5, 8);
        float height = Range(rng, 0.22f, 0.42f);
        for (int i = 0; i < blades; i++)
        {
            float yaw = Range(rng, 0f, Mathf.PI * 2f);
            Vector3 dir = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
            Vector3 side = new Vector3(-dir.z, 0f, dir.x);
            Vector3 root = ground + dir * Range(rng, 0f, 0.09f) - Vector3.up * 0.03f;
            float h = height * Range(rng, 0.65f, 1.1f);
            float width = Range(rng, 0.035f, 0.06f);
            Vector3 tip = root + Vector3.up * h + dir * h * Range(rng, 0.25f, 0.55f);
            b.Triangle(root - side * width, tip, root + side * width, baseColor, tipColor, baseColor, Vector3.up);
        }

        if (rng.NextDouble() < 0.12)
        {
            Color[] petals = { new Color(0.97f, 0.88f, 0.30f), new Color(0.95f, 0.95f, 0.92f), new Color(0.78f, 0.62f, 0.90f) };
            Color petal = petals[rng.Next(petals.Length)];
            for (int i = 0; i < 2; i++)
            {
                Vector3 head = ground + new Vector3(Range(rng, -0.08f, 0.08f), height * Range(rng, 0.8f, 1.05f), Range(rng, -0.08f, 0.08f));
                const float s = 0.045f;
                b.Triangle(head + new Vector3(-s, 0f, -s), head + new Vector3(0f, 0.01f, s), head + new Vector3(s, 0f, -s), petal, petal, petal, Vector3.up);
            }
        }
    }

    /// <summary>Bush: one or two lumpy blobs, 32–64 triangles.</summary>
    public static void Bush(FieldMeshBuilder b, Vector3 ground, System.Random rng)
    {
        Color leaf = Vary(new Color(0.24f, 0.42f, 0.17f), rng, 0.18f);
        float r = Range(rng, 0.45f, 0.85f);
        Matrix4x4 m = Place(ground + Vector3.up * (r * 0.45f), Range(rng, 0f, 360f));
        b.Blob(m, new Vector3(r, r * Range(rng, 0.6f, 0.8f), r * Range(rng, 0.8f, 1.1f)), leaf, rng, 0.18f);
        if (rng.NextDouble() < 0.5)
        {
            Matrix4x4 m2 = Place(ground + new Vector3(Range(rng, -0.5f, 0.5f), r * 0.35f, Range(rng, -0.5f, 0.5f)), Range(rng, 0f, 360f));
            float r2 = r * Range(rng, 0.55f, 0.8f);
            b.Blob(m2, new Vector3(r2, r2 * 0.75f, r2), Vary(leaf, rng, 0.1f), rng, 0.2f);
        }
    }

    /// <summary>Rock: one jittered blob, 32 triangles, half sunk into the ground.</summary>
    public static void Rock(FieldMeshBuilder b, Vector3 ground, System.Random rng)
    {
        float grey = Range(rng, 0.42f, 0.58f);
        Color stone = new Color(grey, grey * 0.97f, grey * 0.92f);
        float r = Range(rng, 0.18f, 0.55f);
        Matrix4x4 m = Matrix4x4.TRS(ground + Vector3.up * (r * 0.15f),
            Quaternion.Euler(Range(rng, -12f, 12f), Range(rng, 0f, 360f), Range(rng, -12f, 12f)), Vector3.one);
        b.Blob(m, new Vector3(r * Range(rng, 1f, 1.4f), r * Range(rng, 0.5f, 0.8f), r), stone, rng, 0.28f, stone * 0.75f);
    }

    /// <summary>Japanese cedar (sugi): trunk and three stacked cones, about 40 triangles.</summary>
    public static void Cedar(FieldMeshBuilder b, Vector3 ground, System.Random rng)
    {
        float height = Range(rng, 6f, 10f);
        float yaw = Range(rng, 0f, 360f);
        Matrix4x4 m = Place(ground - Vector3.up * 0.2f, yaw);
        Color bark = Vary(new Color(0.36f, 0.24f, 0.16f), rng, 0.1f);
        Color needle = Vary(new Color(0.14f, 0.30f, 0.17f), rng, 0.15f);
        float trunkTop = height * 0.3f;
        b.Frustum(m, 0f, trunkTop, height * 0.028f, height * 0.018f, 5, bark, false);

        float radius = height * 0.2f;
        float y = trunkTop * 0.75f;
        for (int tier = 0; tier < 3; tier++)
        {
            float tierHeight = (height - y) * (tier == 2 ? 1f : 0.62f);
            b.Cone(m, y, y + tierHeight, radius, 7, tier == 0 ? needle * 0.9f : needle, tier * 0.4f, true);
            y += tierHeight * 0.55f;
            radius *= 0.72f;
        }
    }

    /// <summary>Broadleaf tree (konara oak / beech): trunk and two or three blob crowns, 70–110 triangles.</summary>
    public static void Broadleaf(FieldMeshBuilder b, Vector3 ground, System.Random rng)
    {
        float height = Range(rng, 4.5f, 7.5f);
        Matrix4x4 m = Place(ground - Vector3.up * 0.2f, Range(rng, 0f, 360f));
        Color bark = Vary(new Color(0.40f, 0.33f, 0.25f), rng, 0.1f);
        Color leaf = rng.NextDouble() < 0.15
            ? Vary(new Color(0.55f, 0.60f, 0.22f), rng, 0.1f)
            : Vary(new Color(0.27f, 0.45f, 0.18f), rng, 0.15f);
        float trunkTop = height * 0.5f;
        b.Frustum(m, 0f, trunkTop, height * 0.035f, height * 0.024f, 5, bark, false);

        float crown = height * 0.3f;
        Vector3 top = m.MultiplyPoint3x4(new Vector3(0f, trunkTop + crown * 0.55f, 0f));
        b.Blob(Matrix4x4.TRS(top, Quaternion.Euler(0f, Range(rng, 0f, 360f), 0f), Vector3.one),
            new Vector3(crown, crown * 0.82f, crown * 0.95f), leaf, rng, 0.16f);
        int extra = rng.Next(1, 3);
        for (int i = 0; i < extra; i++)
        {
            float a = Range(rng, 0f, Mathf.PI * 2f);
            Vector3 offset = new Vector3(Mathf.Cos(a), Range(rng, -0.35f, 0.1f), Mathf.Sin(a)) * crown * 0.75f;
            float r = crown * Range(rng, 0.55f, 0.75f);
            b.Blob(Matrix4x4.TRS(top + offset, Quaternion.identity, Vector3.one), new Vector3(r, r * 0.8f, r), Vary(leaf, rng, 0.08f), rng, 0.18f);
        }
    }

    // ---------------------------------------------------------------- field-survey props

    private static readonly Color Wood = new Color(0.66f, 0.50f, 0.32f);
    private static readonly Color WoodDark = new Color(0.45f, 0.33f, 0.21f);
    private static readonly Color Orange = new Color(0.95f, 0.45f, 0.10f);
    private static readonly Color White = new Color(0.93f, 0.93f, 0.90f);
    private static readonly Color Metal = new Color(0.55f, 0.57f, 0.60f);

    /// <summary>Traffic cone, about 30 triangles.</summary>
    public static void TrafficCone(FieldMeshBuilder b, Vector3 ground, float yaw)
    {
        Matrix4x4 m = Place(ground, yaw);
        b.Box(m, new Vector3(0f, 0.015f, 0f), new Vector3(0.36f, 0.03f, 0.36f), Orange * 0.8f);
        b.Frustum(m, 0.03f, 0.25f, 0.13f, 0.09f, 8, Orange, false);
        b.Frustum(m, 0.25f, 0.37f, 0.09f, 0.065f, 8, White, false);
        b.Cone(m, 0.37f, 0.62f, 0.065f, 8, Orange);
    }

    /// <summary>Survey stake with a pink ribbon (a geologist's site marker), about 20 triangles.</summary>
    public static void SurveyStake(FieldMeshBuilder b, Vector3 ground, float yaw)
    {
        Matrix4x4 m = Place(ground - Vector3.up * 0.1f, yaw);
        b.Box(m, new Vector3(0f, 0.55f, 0f), new Vector3(0.06f, 1.1f, 0.06f), Wood);
        b.Box(m, new Vector3(0f, 1.05f, 0f), new Vector3(0.065f, 0.1f, 0.065f), new Color(0.85f, 0.15f, 0.15f));
        Color pink = new Color(0.98f, 0.38f, 0.62f);
        Vector3 a = m.MultiplyPoint3x4(new Vector3(0.03f, 0.98f, 0f));
        Vector3 c = m.MultiplyPoint3x4(new Vector3(0.03f, 0.92f, 0f));
        Vector3 tail1 = m.MultiplyPoint3x4(new Vector3(0.32f, 0.86f, 0.06f));
        Vector3 tail2 = m.MultiplyPoint3x4(new Vector3(0.28f, 0.78f, -0.05f));
        Vector3 n = (m.MultiplyVector(Vector3.forward)).normalized;
        // Both sides, because the solid scenery mesh is drawn with back-face culling.
        b.Triangle(a, tail1, c, pink, pink, pink, n);
        b.Triangle(c, tail1, tail2, pink, pink, pink, n);
        b.Triangle(c, tail1, a, pink, pink, pink, -n);
        b.Triangle(tail2, tail1, c, pink, pink, pink, -n);
    }

    /// <summary>Two-person A-frame tent, about 16 triangles. Faces +Z.</summary>
    public static void Tent(FieldMeshBuilder b, Vector3 ground, float yaw)
    {
        Matrix4x4 m = Place(ground - Vector3.up * 0.05f, yaw);
        Color fly = new Color(0.20f, 0.52f, 0.78f);
        Color flyDark = new Color(0.15f, 0.40f, 0.62f);
        Color door = new Color(0.10f, 0.14f, 0.20f);
        float w = 0.95f, h = 1.25f, l = 1.1f;
        Vector3 P(float x, float y, float z) => m.MultiplyPoint3x4(new Vector3(x, y, z));
        // Roof slopes.
        b.Quad(P(-w, 0f, l), P(0f, h, l), P(0f, h, -l), P(-w, 0f, -l), flyDark);
        b.Quad(P(w, 0f, -l), P(0f, h, -l), P(0f, h, l), P(w, 0f, l), fly);
        // Back wall and front with a dark door.
        b.Triangle(P(w, 0f, -l), P(-w, 0f, -l), P(0f, h, -l), fly);
        b.Triangle(P(-w, 0f, l), P(w, 0f, l), P(0f, h, l), fly);
        b.Triangle(P(-0.45f, 0f, l + 0.01f), P(0.45f, 0f, l + 0.01f), P(0f, h * 0.72f, l + 0.01f), door);
        // Floor (hidden underneath, keeps the shape closed from low angles).
        b.Quad(P(-w, 0.01f, -l), P(w, 0.01f, -l), P(w, 0.01f, l), P(-w, 0.01f, l), flyDark * 0.7f);
    }

    /// <summary>Folding table with a field notebook and a sample box, about 60 triangles.</summary>
    public static void FieldTable(FieldMeshBuilder b, Vector3 ground, float yaw)
    {
        Matrix4x4 m = Place(ground, yaw);
        b.Box(m, new Vector3(0f, 0.7f, 0f), new Vector3(1.2f, 0.04f, 0.6f), White * 0.95f);
        for (int sx = -1; sx <= 1; sx += 2)
        for (int sz = -1; sz <= 1; sz += 2)
            b.Box(m, new Vector3(sx * 0.55f, 0.34f, sz * 0.25f), new Vector3(0.03f, 0.68f, 0.03f), Metal);
        b.Box(m, new Vector3(-0.3f, 0.735f, 0.02f), new Vector3(0.21f, 0.03f, 0.29f), new Color(0.80f, 0.20f, 0.18f)); // field notebook
        b.Box(m, new Vector3(0.25f, 0.8f, -0.05f), new Vector3(0.36f, 0.16f, 0.26f), Wood);                        // sample box
        b.Box(m, new Vector3(0.25f, 0.885f, -0.05f), new Vector3(0.37f, 0.012f, 0.27f), WoodDark);
        // Two stools.
        for (int s = -1; s <= 1; s += 2)
        {
            b.Box(m, new Vector3(s * 0.4f, 0.42f, 0.65f), new Vector3(0.32f, 0.04f, 0.32f), new Color(0.25f, 0.45f, 0.30f));
            b.Box(m, new Vector3(s * 0.4f, 0.2f, 0.65f), new Vector3(0.04f, 0.4f, 0.04f), Metal);
        }
    }

    /// <summary>
    /// Route board: two posts and a board painted as a simple stratigraphic column, so it reads as
    /// "geology trail" without any text (no localisation needed). About 40 triangles. Faces +Z.
    /// </summary>
    public static void RouteBoard(FieldMeshBuilder b, Vector3 ground, float yaw, Color[] stripes)
    {
        Matrix4x4 m = Place(ground - Vector3.up * 0.1f, yaw);
        b.Box(m, new Vector3(-0.55f, 0.75f, 0f), new Vector3(0.09f, 1.5f, 0.09f), WoodDark);
        b.Box(m, new Vector3(0.55f, 0.75f, 0f), new Vector3(0.09f, 1.5f, 0.09f), WoodDark);
        b.Box(m, new Vector3(0f, 1.2f, -0.02f), new Vector3(1.3f, 0.75f, 0.04f), Wood);
        b.Box(m, new Vector3(0f, 1.62f, 0f), new Vector3(1.45f, 0.06f, 0.16f), WoodDark); // little roof
        if (stripes == null || stripes.Length == 0) return;
        float top = 1.5f, bottom = 0.9f;
        float step = (top - bottom) / stripes.Length;
        for (int i = 0; i < stripes.Length; i++)
        {
            float y1 = top - i * step, y0 = y1 - step;
            Vector3 a = m.MultiplyPoint3x4(new Vector3(-0.55f, y0, 0.005f));
            Vector3 c = m.MultiplyPoint3x4(new Vector3(0.55f, y1, 0.005f));
            Vector3 bb = m.MultiplyPoint3x4(new Vector3(0.55f, y0, 0.005f));
            Vector3 d = m.MultiplyPoint3x4(new Vector3(-0.55f, y1, 0.005f));
            b.Quad(bb, c, d, a, stripes[i]);
        }
    }
}
