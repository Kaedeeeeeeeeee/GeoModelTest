using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Dresses the field scene (MainScene) at run time, with weak school PCs in mind
/// (2–4 CPU cores, integrated graphics, WebGL):
///  1. distance fog, so the far map edge and the coarse far terrain fade out;
///  2. a grass coat on gentle slopes, drawn as an extra pass over each stratum (steep faces stay
///     bare rock, so the outcrops the students sample stand out; the strata materials that sampling
///     copies are not touched);
///  3. sparse vegetation (grass tufts, bushes, rocks, cedar and broadleaf trees) only around the
///     students' route, merged into a few meshes per 24 m chunk, with distance culling and fewer
///     details on the lowest quality level;
///  4. a worn footpath along the route and a few field-survey props (camp, route board, site stakes).
/// Nothing has colliders, so walking, tools and sampling are unaffected. Everything is generated
/// from code (no scene or asset changes). Add <c>?scenery=off</c> to the WebGL URL to compare frame rates.
/// </summary>
public class FieldScenery : MonoBehaviour
{
    public const string FieldSceneName = "MainScene";
    private const string GroundCoverShaderName = "GeoModel/FieldGroundCover";
    private const string SceneryShaderName = "GeoModel/FieldVertexColorLit";
    private const int Seed = 20261129;
    private const float ChunkSize = 32f;      // bushes, rocks, tufts
    private const float TreeChunkSize = 64f;  // trees spread wider, so coarser chunks keep the draw count low
    private const int RaysPerFrame = 250;

    // Fog: starts beyond the outcrop views (sites are 5–40 m apart), hides the map edge.
    public static readonly Color FogColor = new Color(0.73f, 0.79f, 0.86f);
    public const float FogStart = 45f;
    public const float FogEnd = 300f;

    private enum Kind { Tufts, Bushes, Trees, Fixed }

    private sealed class Chunk
    {
        public Kind Kind;
        public Renderer Renderer;
        public Bounds Bounds;
    }

    private readonly List<Chunk> _chunks = new List<Chunk>();
    private readonly List<Object> _owned = new List<Object>();
    private readonly HashSet<GeologyLayer> _strata = new HashSet<GeologyLayer>();
    private readonly RaycastHit[] _hits = new RaycastHit[8];
    private Material _solidMaterial, _bladeMaterial, _pathMaterial, _coverMaterial;
    private float _nextCullTime;
    private float _coveredAngle = 22f, _outcropAngle = 32f;

    public static FieldScenery Current { get; private set; }
    public bool IsBuilt { get; private set; }
    public int TriangleCount { get; private set; }
    public int GroundCoverRendererCount { get; private set; }
    public int MeshCount => _chunks.Count;
    /// <summary>Wall-clock time from the first build step to the last, spread over frames.</summary>
    public float BuildSeconds { get; private set; }
    public int BuildFrames { get; private set; }
    public int GroundRayCount { get; private set; }
    public bool DressingVisible => !_hidden;

    private bool _hidden;
    private bool _sceneFog;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name != FieldSceneName || !IsEnabledByUrl()) return;
        if (Current != null && Current.gameObject.scene == scene) return;
        var go = new GameObject("FieldScenery");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<FieldScenery>();
    }

    /// <summary>The WebGL page can switch the scenery off with ?scenery=off (for frame-rate comparisons).</summary>
    public static bool IsEnabledByUrl()
    {
        string url = Application.absoluteURL;
        return string.IsNullOrEmpty(url) || !url.ToLowerInvariant().Contains("scenery=off");
    }

    private void Awake()
    {
        Current = this;
    }

    private void OnDestroy()
    {
        if (Current == this) Current = null;
        foreach (Object owned in _owned)
        {
            if (owned != null) Destroy(owned);
        }
        _owned.Clear();
    }

    private void Start()
    {
        if (OutcropSurface.Config != null)
        {
            _coveredAngle = OutcropSurface.Config.coveredAngle;
            _outcropAngle = OutcropSurface.Config.outcropAngle;
        }

        _sceneFog = RenderSettings.fog;
        ApplyFog();
        CollectStrata();
        CreateMaterials();
        ApplyGroundCover();
        StartCoroutine(BuildRoutine());
    }

    // ------------------------------------------------------------------ 1. fog

    private static void ApplyFog()
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = FogColor;
        RenderSettings.fogStartDistance = FogStart;
        RenderSettings.fogEndDistance = FogEnd;
    }

    /// <summary>Shows or hides everything this component adds (fog, grass coat, meshes), for before/after comparisons.</summary>
    public void SetDressingVisible(bool visible)
    {
        _hidden = !visible;
        if (visible)
        {
            ApplyFog();
            ApplyGroundCover();
        }
        else
        {
            RenderSettings.fog = _sceneFog;
            RemoveGroundCover();
        }
        UpdateCulling(true);
    }

    // ------------------------------------------------------------------ 2. grass coat

    private void CollectStrata()
    {
        foreach (GeologyLayer layer in GeologyLayer.Active)
        {
            if (layer == null || layer.gameObject.scene != gameObject.scene) continue;
            var renderer = layer.GetComponent<MeshRenderer>();
            var filter = layer.GetComponent<MeshFilter>();
            if (renderer == null || filter == null || filter.sharedMesh == null) continue;
            // Only the terrain-sized strata, never a sample or a small test layer.
            Vector3 size = renderer.bounds.size;
            if (size.x < 20f && size.z < 20f) continue;
            _strata.Add(layer);
        }
    }

    private void CreateMaterials()
    {
        Shader scenery = Shader.Find(SceneryShaderName);
        if (scenery == null)
        {
            Debug.LogWarning("[FieldScenery] Shader not found: " + SceneryShaderName);
        }
        else
        {
            _solidMaterial = Own(new Material(scenery) { name = "FieldScenery_Solid" });
            _bladeMaterial = Own(new Material(scenery) { name = "FieldScenery_Blades" });
            _bladeMaterial.SetFloat("_Cull", (float)CullMode.Off);
            _pathMaterial = Own(new Material(scenery) { name = "FieldScenery_Path" });
            // The path is lifted 5 cm; a units-only bias is enough and cannot pull buried faces forward.
            _pathMaterial.SetFloat("_OffsetFactor", 0f);
            _pathMaterial.SetFloat("_OffsetUnits", -1f);
        }

        Shader cover = Shader.Find(GroundCoverShaderName);
        if (cover == null)
        {
            Debug.LogWarning("[FieldScenery] Shader not found: " + GroundCoverShaderName);
        }
        else
        {
            _coverMaterial = Own(new Material(cover) { name = "FieldScenery_GroundCover" });
            _coverMaterial.SetFloat("_CoveredAngle", _coveredAngle);
            _coverMaterial.SetFloat("_OutcropAngle", _outcropAngle);
        }
    }

    // Bare outcrop radii around the sampling sites (grass fades back in between the two radii).
    public const float HammerBareRadius = 3.5f, HammerBareFade = 6f;
    public const float DrillBareRadius = 3f, DrillBareFade = 5.5f;

    /// <summary>Tells the grass coat where the sampling sites are, so they stay bare outcrops (露頭).</summary>
    private void SetBareSpots()
    {
        Vector2[] targets = ResolveHammerTargets();
        var spots = new Vector4[4];
        for (int i = 0; i < 3 && i < targets.Length; i++)
        {
            // Centred between the foot and the struck face, so both are bare.
            Vector2 centre = i < FieldSceneryRoute.HammerFacePoints.Length
                ? (targets[i] + FieldSceneryRoute.HammerFacePoints[i]) * 0.5f
                : targets[i];
            spots[i] = new Vector4(centre.x, centre.y, HammerBareRadius, HammerBareFade);
        }
        Vector3 drill = FieldSiteLayout.DrillPosition;
        spots[3] = new Vector4(drill.x, drill.z, DrillBareRadius, DrillBareFade);
        for (int i = 0; i < spots.Length; i++) _coverMaterial.SetVector("_Bare" + i, spots[i]);
    }

    private void ApplyGroundCover()
    {
        if (_coverMaterial == null) return;
        SetBareSpots();
        foreach (GeologyLayer layer in _strata)
        {
            var renderer = layer.GetComponent<MeshRenderer>();
            Material[] current = renderer.sharedMaterials;
            if (System.Array.IndexOf(current, _coverMaterial) >= 0) continue;
            // Appended slot: Unity draws the (single) sub-mesh again with this material.
            // materials[0] stays the stratum's own material, which sampling reads.
            var extended = new Material[current.Length + 1];
            current.CopyTo(extended, 0);
            extended[current.Length] = _coverMaterial;
            renderer.sharedMaterials = extended;
            GroundCoverRendererCount++;
        }
    }

    private void RemoveGroundCover()
    {
        if (_coverMaterial == null) return;
        foreach (GeologyLayer layer in _strata)
        {
            if (layer == null) continue;
            var renderer = layer.GetComponent<MeshRenderer>();
            var kept = new List<Material>(renderer.sharedMaterials);
            if (kept.RemoveAll(m => m == _coverMaterial) == 0) continue;
            renderer.sharedMaterials = kept.ToArray();
            GroundCoverRendererCount--;
        }
    }

    // ------------------------------------------------------------------ 3 + 4. vegetation, path, props

    private struct Anchor
    {
        public Vector2 Position;
        public float Trees, Bushes, Tufts, Rocks; // clear radius per kind (m)

        public Anchor(Vector2 position, float trees, float bushes, float tufts, float rocks)
        {
            Position = position; Trees = trees; Bushes = bushes; Tufts = tufts; Rocks = rocks;
        }
    }

    private readonly List<Anchor> _anchors = new List<Anchor>();
    private readonly Dictionary<long, FieldMeshBuilder> _builders = new Dictionary<long, FieldMeshBuilder>();

    private IEnumerator BuildRoutine()
    {
        // Let the scene's own initialisers settle (player, tools, story) before the first raycasts.
        yield return null;
        float started = Time.realtimeSinceStartup;
        int startFrame = Time.frameCount;
        if (_solidMaterial == null || _strata.Count == 0)
        {
            IsBuilt = true;
            yield break;
        }

        var rng = new System.Random(Seed);
        Vector2[] targets = ResolveHammerTargets();
        Vector2 arrival = XZ(FieldSiteLayout.ArrivalPosition);
        Vector2 drill = XZ(FieldSiteLayout.DrillPosition);
        Vector3 arrivalForward = FieldSiteLayout.ArrivalRotation * Vector3.forward;
        Vector2 forward = new Vector2(arrivalForward.x, arrivalForward.z).normalized;
        Vector2 right = new Vector2(forward.y, -forward.x);

        // Clear zones: keep the cliffs in view and the tool footprints free.
        _anchors.Add(new Anchor(arrival, 7f, 3.5f, 1.0f, 2f));
        // The sampling sites are bare outcrops (no grass coat, no tufts or bushes) out to the fade radius.
        _anchors.Add(new Anchor(drill, 9f, DrillBareFade, DrillBareFade, 4f));
        foreach (Vector2 t in targets) _anchors.Add(new Anchor(t, 10f, HammerBareFade, HammerBareFade, 2.5f));
        foreach (Vector2 f in FieldSceneryRoute.HammerFacePoints) _anchors.Add(new Anchor(f, 10f, HammerBareFade, HammerBareFade, 2.5f));

        // ---- 4. props (placed first so vegetation keeps clear of them)
        var fixedBuilder = new FieldMeshBuilder();
        BuildCamp(fixedBuilder, arrival, forward, right, rng);
        BuildRouteBoard(fixedBuilder, arrival, forward, right);
        BuildSiteStakes(fixedBuilder, targets);
        var pathBuilder = new FieldMeshBuilder();
        BuildFootpath(pathBuilder, rng);
        AddChunk(Kind.Fixed, fixedBuilder, _solidMaterial, "FieldScenery_Props");
        AddChunk(Kind.Fixed, pathBuilder, _pathMaterial, "FieldScenery_Footpath");
        yield return null;

        // ---- 3. vegetation
        Rect routeRect = RouteBounds();
        Vector2 centre = routeRect.center;
        int rays = 0;

        IEnumerable<Vector2> Grid(Rect area, float step)
        {
            for (float x = area.xMin; x < area.xMax; x += step)
            for (float z = area.yMin; z < area.yMax; z += step)
                yield return new Vector2(x + (float)rng.NextDouble() * step, z + (float)rng.NextDouble() * step);
        }

        // Trees: forest patches over the visible mountain, sparse elsewhere.
        foreach (Vector2 p in Grid(Expand(routeRect, 110f), 7.5f))
        {
            if ((p - centre).sqrMagnitude > 125f * 125f) continue;
            float patch = Mathf.PerlinNoise(p.x * 0.025f + 11.3f, p.y * 0.025f + 7.1f);
            float chance = patch > 0.48f ? 0.8f : 0.07f;
            if (rng.NextDouble() > chance) continue;
            if (DistanceToRoute(p) < 3.5f || IsCleared(p, a => a.Trees)) continue;
            if (++rays % RaysPerFrame == 0) yield return null;
            if (!Ground(p, out Vector3 ground, out Vector3 normal) || Coverage(normal) < 0.9f) continue;
            bool cedar = Mathf.PerlinNoise(p.x * 0.04f + 50f, p.y * 0.04f + 20f) > 0.47f;
            if (cedar) FieldSceneryShapes.Cedar(Builder(Kind.Trees, p), ground, rng);
            else FieldSceneryShapes.Broadleaf(Builder(Kind.Trees, p), ground, rng);
        }

        // Bushes and rocks near the route.
        foreach (Vector2 p in Grid(Expand(routeRect, 30f), 4.5f))
        {
            float d = DistanceToRoute(p);
            if (d < 2.2f || d > 30f) continue;
            if (rng.NextDouble() > 0.55f * (1f - Mathf.InverseLerp(14f, 30f, d))) continue;
            if (IsCleared(p, a => a.Bushes)) continue;
            if (++rays % RaysPerFrame == 0) yield return null;
            if (!Ground(p, out Vector3 ground, out Vector3 normal) || Coverage(normal) < 0.6f) continue;
            // Rest on the lowest of the ground around it, so the downhill side does not float.
            foreach (Vector2 o in BushFootprint)
            {
                if (Ground(p + o, out Vector3 around, out _)) ground.y = Mathf.Min(ground.y, around.y);
            }
            rays += BushFootprint.Length;
            FieldSceneryShapes.Bush(Builder(Kind.Bushes, p), ground, rng);
        }
        foreach (Vector2 p in Grid(Expand(routeRect, 25f), 6f))
        {
            float d = DistanceToRoute(p);
            if (d < 1.2f || d > 25f || rng.NextDouble() > 0.3f) continue;
            if (IsCleared(p, a => a.Rocks)) continue;
            if (++rays % RaysPerFrame == 0) yield return null;
            // Rocks may sit on gentle and medium slopes, but never on the outcrop faces.
            if (!Ground(p, out Vector3 ground, out Vector3 normal) || OutcropSurface.SlopeAngle(normal) > _outcropAngle - 2f) continue;
            FieldSceneryShapes.Rock(Builder(Kind.Bushes, p), ground, rng);
        }

        // Grass tufts close to the route.
        foreach (Vector2 p in Grid(Expand(routeRect, 20f), 1.5f))
        {
            float d = DistanceToRoute(p);
            if (d < 0.8f || d > 20f) continue;
            float noise = Mathf.PerlinNoise(p.x * 0.15f, p.y * 0.15f);
            if (rng.NextDouble() > (0.35f + 0.6f * noise) * (1f - Mathf.InverseLerp(8f, 20f, d))) continue;
            if (IsCleared(p, a => a.Tufts)) continue;
            if (++rays % RaysPerFrame == 0) yield return null;
            if (!Ground(p, out Vector3 ground, out Vector3 normal) || Coverage(normal) < 0.75f) continue;
            FieldSceneryShapes.GrassTuft(Builder(Kind.Tufts, p), ground, rng);
        }

        foreach (KeyValuePair<long, FieldMeshBuilder> pair in _builders)
        {
            var kind = (Kind)(pair.Key >> 48);
            AddChunk(kind, pair.Value, kind == Kind.Tufts ? _bladeMaterial : _solidMaterial, "FieldScenery_" + kind + "_" + (pair.Key & 0xFFFFFFFFFFFFL));
        }
        _builders.Clear();

        IsBuilt = true;
        BuildSeconds = Time.realtimeSinceStartup - started;
        GroundRayCount = rays;
        BuildFrames = Time.frameCount - startFrame;
        UpdateCulling(true);
        Debug.Log($"[FieldScenery] built: {_chunks.Count} meshes, {TriangleCount} triangles, {rays} ground rays in {BuildSeconds:0.00}s over {BuildFrames} frames, grass coat on {GroundCoverRendererCount} strata");
    }

    private void BuildCamp(FieldMeshBuilder b, Vector2 arrival, Vector2 forward, Vector2 right, System.Random rng)
    {
        // Behind and to the left of the arrival point, out of the first view towards site A.
        Vector2[] tries = { -right * 5.5f - forward * 1.5f, right * 5.5f - forward * 1.5f, -right * 6f + forward * 2f, -forward * 5f };
        foreach (Vector2 offset in tries)
        {
            Vector2 centre = arrival + offset;
            if (DistanceToRoute(centre) < 3.5f) continue;
            if (!Ground(centre, out Vector3 ground, out Vector3 normal, true) || OutcropSurface.SlopeAngle(normal) > 16f) continue;
            Vector2 toArrival = (arrival - centre).normalized;
            float faceYaw = Mathf.Atan2(toArrival.x, toArrival.y) * Mathf.Rad2Deg;
            Vector2 side = new Vector2(toArrival.y, -toArrival.x);

            FieldSceneryShapes.Tent(b, ground, faceYaw);
            if (Ground(centre + side * 2.4f + toArrival * 0.8f, out Vector3 tableGround, out _, true))
                FieldSceneryShapes.FieldTable(b, tableGround, faceYaw);
            for (int i = 0; i < 3; i++)
            {
                Vector2 c = centre + toArrival * 2.2f + side * (-1.6f + i * 0.9f);
                if (Ground(c, out Vector3 coneGround, out _, true))
                    FieldSceneryShapes.TrafficCone(b, coneGround, (float)rng.NextDouble() * 360f);
            }
            _anchors.Add(new Anchor(centre, 5f, 3.5f, 3f, 3.5f));
            return;
        }
    }

    private void BuildRouteBoard(FieldMeshBuilder b, Vector2 arrival, Vector2 forward, Vector2 right)
    {
        Vector2 at = arrival + forward * 5.5f + right * 2.4f;
        if (!Ground(at, out Vector3 ground, out _, true)) return;
        Vector2 toArrival = (arrival - at).normalized;
        float yaw = Mathf.Atan2(toArrival.x, toArrival.y) * Mathf.Rad2Deg;
        FieldSceneryShapes.RouteBoard(b, ground, yaw, BoardStripes);
        _anchors.Add(new Anchor(at, 3f, 1.5f, 0.8f, 1.5f));
    }

    private void BuildSiteStakes(FieldMeshBuilder b, Vector2[] targets)
    {
        for (int i = 0; i < targets.Length && i < FieldSceneryRoute.HammerFacePoints.Length; i++)
        {
            Vector2 toFace = FieldSceneryRoute.HammerFacePoints[i] - targets[i];
            if (toFace.sqrMagnitude < 1e-4f) continue;
            toFace.Normalize();
            Vector2 side = new Vector2(toFace.y, -toFace.x);
            Vector2 a = targets[i] + side * 1.4f - toFace * 0.3f;
            Vector2 c = targets[i] - side * 1.4f - toFace * 0.3f;
            // Off the footpath: try the side farther from the route first.
            Vector2[] spots = DistanceToRoute(a) >= DistanceToRoute(c) ? new[] { a, c } : new[] { c, a };
            foreach (Vector2 at in spots)
            {
                if (!Ground(at, out Vector3 ground, out Vector3 normal, true) || OutcropSurface.SlopeAngle(normal) > 30f) continue;
                FieldSceneryShapes.SurveyStake(b, ground, Mathf.Atan2(toFace.x, toFace.y) * Mathf.Rad2Deg);
                break;
            }
        }
    }

    private void BuildFootpath(FieldMeshBuilder b, System.Random rng)
    {
        const float step = 0.4f;
        foreach (Vector2[] path in FieldSceneryRoute.Paths)
        {
            var samples = new List<Vector2>();
            for (int i = 0; i < path.Length - 1; i++)
            {
                float length = Vector2.Distance(path[i], path[i + 1]);
                int n = Mathf.Max(1, Mathf.CeilToInt(length / step));
                for (int k = 0; k < n; k++) samples.Add(Vector2.Lerp(path[i], path[i + 1], k / (float)n));
            }
            samples.Add(path[path.Length - 1]);

            bool havePrevious = false;
            Vector3 prevLeft = default, prevCentre = default, prevRight = default;
            for (int i = 0; i < samples.Count; i++)
            {
                Vector2 tangent = (samples[Mathf.Min(i + 1, samples.Count - 1)] - samples[Mathf.Max(i - 1, 0)]).normalized;
                Vector2 left = new Vector2(-tangent.y, tangent.x);
                float half = 0.42f + 0.12f * Mathf.PerlinNoise(samples[i].x * 0.6f, samples[i].y * 0.6f);
                if (!Ground(samples[i] + left * half, out Vector3 l, out _, true) ||
                    !Ground(samples[i] - left * half, out Vector3 r, out _, true) ||
                    !Ground(samples[i], out Vector3 c, out _, true))
                {
                    havePrevious = false;
                    continue;
                }
                // Each edge follows its own ground; the centre line rides on whichever is higher, the
                // ground there or the mid-point of the edges, so the terrain cannot poke through.
                l.y += 0.05f;
                r.y += 0.05f;
                c.y = Mathf.Max(c.y + 0.05f, (l.y + r.y) * 0.5f);
                if (havePrevious)
                {
                    float k = 1f + ((float)rng.NextDouble() * 2f - 1f) * 0.06f;
                    var dirt = new Color(0.52f * k, 0.42f * k, 0.30f * k);
                    b.Quad(prevLeft, l, c, prevCentre, dirt);
                    b.Quad(prevCentre, c, r, prevRight, dirt);
                }
                prevLeft = l;
                prevCentre = c;
                prevRight = r;
                havePrevious = true;
            }
        }
    }

    // ------------------------------------------------------------------ helpers

    private Vector2[] ResolveHammerTargets()
    {
        var result = new Vector2[FieldSceneryRoute.HammerTargetIds.Length];
        for (int i = 0; i < result.Length; i++)
        {
            // The guidance targets register themselves with the GuidanceManager; fall back to the surveyed anchors.
            GuidanceSystem.GuidanceManager guidance = GuidanceSystem.GuidanceManager.Current;
            result[i] = guidance != null && guidance.TryGetTargetPosition(FieldSceneryRoute.HammerTargetIds[i], out Vector3 position)
                ? XZ(position)
                : FieldSceneryRoute.HammerTargetFallbacks[i];
        }
        return result;
    }

    // A generic stratigraphic column for the route board (sand, silt, tuff, gravel, mudstone).
    private static readonly Vector2[] BushFootprint =
    {
        new Vector2(0.6f, 0f), new Vector2(-0.6f, 0f), new Vector2(0f, 0.6f), new Vector2(0f, -0.6f)
    };

    private static readonly Color[] BoardStripes =
    {
        new Color(0.86f, 0.74f, 0.50f), new Color(0.66f, 0.52f, 0.36f), new Color(0.90f, 0.88f, 0.80f),
        new Color(0.58f, 0.58f, 0.55f), new Color(0.48f, 0.38f, 0.30f)
    };

    private float Coverage(Vector3 normal)
    {
        return 1f - Mathf.Clamp01(Mathf.InverseLerp(_coveredAngle, _outcropAngle, OutcropSurface.SlopeAngle(normal)));
    }

    /// <summary>
    /// Drops a point onto the strata. Moving bodies (the player, NPCs, dropped samples) are looked through.
    /// Unless <paramref name="throughStatic"/> is set, false when a static object (a building, a placed tool)
    /// is the first thing above the ground, so vegetation never grows inside it.
    /// </summary>
    private bool Ground(Vector2 xz, out Vector3 point, out Vector3 normal, bool throughStatic = false)
    {
        point = default;
        normal = Vector3.up;
        var origin = new Vector3(xz.x, 400f, xz.y);
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, _hits, 800f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (count == 0) return false;
        int nearest = -1;
        for (int i = 0; i < count; i++)
        {
            Collider collider = _hits[i].collider;
            if (collider is CharacterController || collider.attachedRigidbody != null) continue;
            bool stratum = IsStratum(collider);
            if (throughStatic && !stratum) continue;
            if (nearest < 0 || _hits[i].distance < _hits[nearest].distance) nearest = i;
        }
        if (nearest < 0 || !IsStratum(_hits[nearest].collider)) return false;
        point = _hits[nearest].point;
        normal = _hits[nearest].normal;
        return true;
    }

    private bool IsStratum(Collider collider)
    {
        GeologyLayer layer = collider.GetComponentInParent<GeologyLayer>();
        return layer != null && _strata.Contains(layer);
    }

    private bool IsCleared(Vector2 p, System.Func<Anchor, float> radius)
    {
        foreach (Anchor anchor in _anchors)
        {
            float r = radius(anchor);
            if ((p - anchor.Position).sqrMagnitude < r * r) return true;
        }
        return false;
    }

    public static float DistanceToRoute(Vector2 p)
    {
        float best = float.MaxValue;
        foreach (Vector2[] path in FieldSceneryRoute.Paths)
        {
            for (int i = 0; i < path.Length - 1; i++)
            {
                best = Mathf.Min(best, DistanceToSegment(p, path[i], path[i + 1]));
            }
        }
        return best;
    }

    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = ab.sqrMagnitude < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, a + ab * t);
    }

    private static Rect RouteBounds()
    {
        float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;
        foreach (Vector2[] path in FieldSceneryRoute.Paths)
        foreach (Vector2 p in path)
        {
            minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x);
            minZ = Mathf.Min(minZ, p.y); maxZ = Mathf.Max(maxZ, p.y);
        }
        return Rect.MinMaxRect(minX, minZ, maxX, maxZ);
    }

    private static Rect Expand(Rect r, float by) => Rect.MinMaxRect(r.xMin - by, r.yMin - by, r.xMax + by, r.yMax + by);
    private static Vector2 XZ(Vector3 v) => new Vector2(v.x, v.z);

    private FieldMeshBuilder Builder(Kind kind, Vector2 p)
    {
        float size = kind == Kind.Trees ? TreeChunkSize : ChunkSize;
        long cx = Mathf.FloorToInt(p.x / size) + 2048;
        long cz = Mathf.FloorToInt(p.y / size) + 2048;
        long key = ((long)kind << 48) | (cx << 16) | cz;
        if (!_builders.TryGetValue(key, out FieldMeshBuilder builder))
        {
            builder = new FieldMeshBuilder();
            _builders[key] = builder;
        }
        return builder;
    }

    private void AddChunk(Kind kind, FieldMeshBuilder builder, Material material, string name)
    {
        if (builder == null || builder.IsEmpty || material == null) return;
        Mesh mesh = Own(builder.ToMesh(name));
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        renderer.allowOcclusionWhenDynamic = false;
        TriangleCount += builder.TriangleCount;
        _chunks.Add(new Chunk { Kind = kind, Renderer = renderer, Bounds = renderer.bounds });
    }

    private T Own<T>(T obj) where T : Object
    {
        _owned.Add(obj);
        return obj;
    }

    // ------------------------------------------------------------------ culling and quality

    /// <summary>Grass tufts are dropped on the lowest quality level (Very Low), which the automatic
    /// quality policy falls back to when a PC cannot hold its frame rate.</summary>
    public static bool TuftsAllowed(int qualityLevel) => qualityLevel >= 1;

    private static float ViewDistance(Kind kind)
    {
        switch (kind)
        {
            case Kind.Tufts: return 40f;
            case Kind.Bushes: return 90f;
            default: return float.MaxValue;
        }
    }

    private void Update()
    {
        if (!IsBuilt || Time.unscaledTime < _nextCullTime) return;
        UpdateCulling(false);
    }

    /// <summary>Applies distance culling as seen from <paramref name="eye"/> (for helper cameras such as screenshots).</summary>
    public void UpdateCullingFrom(Vector3 eye)
    {
        ApplyCulling(eye);
        _nextCullTime = Time.unscaledTime + 5f;
    }

    private void UpdateCulling(bool force)
    {
        _nextCullTime = Time.unscaledTime + 0.25f;
        Camera cam = Camera.main;
        if (cam == null && !force) return;
        ApplyCulling(cam != null ? cam.transform.position : FieldSiteLayout.ArrivalPosition);
    }

    private void ApplyCulling(Vector3 eye)
    {
        bool tufts = TuftsAllowed(QualitySettings.GetQualityLevel());
        foreach (Chunk chunk in _chunks)
        {
            if (chunk.Renderer == null) continue;
            bool visible = !_hidden && (chunk.Kind != Kind.Tufts || tufts);
            float max = ViewDistance(chunk.Kind);
            if (visible && max < float.MaxValue)
            {
                visible = chunk.Bounds.SqrDistance(eye) < max * max;
            }
            if (chunk.Renderer.enabled != visible) chunk.Renderer.enabled = visible;
        }
    }
}
