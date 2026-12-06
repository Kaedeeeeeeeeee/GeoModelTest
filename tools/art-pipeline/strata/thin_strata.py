"""Thin the buried strata of the field model without moving the ground surface.

Run with the Blender that wrote the model (3.6.5):

    /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup \
        --python tools/art-pipeline/strata/thin_strata.py -- \
        --input  /path/to/original/0629final.fbx \
        --output Assets/Model/Terrier/0629final.fbx \
        --report tools/art-pipeline/strata/last-run.json

See README.md next to this file for where the original model comes from and why the
script works the way it does. In short:

* Each GeologyStratum_Layer_N mesh is the 20 m thick ground shell (the terrain surface
  and a copy of it 10 Blender units lower) cut by horizontal planes 2.78 units apart.
* Let S(x, z) be the ground surface (the first hit from above on all layers). Every
  vertex below the ground is moved to the depth f(S - y), where f is a monotone
  piecewise-linear depth map with f(d) = d near the surface. A vertex on the ground has
  depth 0 and stays where it is, so the terrain, every outcrop and every exposed layer
  boundary is unchanged; only buried boundaries move up.
* The flat layer boundaries were stored as a few huge triangles whose corners all lie on
  the ground. Moving vertices alone would therefore leave them in place, so each buried
  boundary is first re-triangulated on a regular grid (constrained Delaunay, the
  outline kept exactly) and its edges along the model's outer walls are split to the
  same spacing.
* Faces that do not move keep the normals they had in the original file.
"""

import argparse
import json
import math
import sys

import bmesh
import bpy
from mathutils import Vector, kdtree
from mathutils.bvhtree import BVHTree
from mathutils.geometry import delaunay_2d_cdt
from mathutils.interpolate import poly_3d_calc

LAYER_PREFIX = "GeologyStratum_Layer_"
UP = Vector((0.0, 1.0, 0.0))  # mesh space: +Y is up (objects carry the 90 degree X rotation)
DOWN = Vector((0.0, -1.0, 0.0))
ON_GROUND = 1e-4  # Blender units
FINE_DEPTH = 3.0  # Blender units: boundaries shallower than this get the fine grid
POKE_TOLERANCE = 0.005  # Blender units (1 cm) a moved boundary may rise above a dip in the ground
REFINE_ROUNDS = 12
EDGE_STEP = 0.06  # Blender units
# Points inside a triangle where the ground is compared with the moved boundary (1/6 lattice).
LATTICE = [(i / 6, j / 6, (6 - i - j) / 6) for i in range(7) for j in range(7 - i) if max(i, j, 6 - i - j) < 6]


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    p = argparse.ArgumentParser()
    p.add_argument("--input", required=True)
    p.add_argument("--output", required=True)
    p.add_argument("--report", default="")
    # Depth map knots in metres: "in:out,in:out,...". Must start at 0:0 and rise strictly.
    p.add_argument("--knots", default="0:0,1.3:1.3,6.03:3.0,17.14:7.0,20:12")
    p.add_argument("--meters-per-unit", type=float, default=2.0,
                   help="MainScene places the model at scale 2: 1 Blender unit = 2 m.")
    p.add_argument("--grid", type=float, default=1.0, help="Grid spacing of buried boundaries, Blender units.")
    p.add_argument("--probe", default="-108.75,115",
                   help="Mesh-space x,z of the story drill site (FieldSiteLayout.DrillPosition).")
    return p.parse_args(argv)


class DepthMap:
    def __init__(self, text, meters_per_unit):
        pts = [tuple(float(v) for v in k.split(":")) for k in text.split(",")]
        if pts[0] != (0.0, 0.0):
            raise ValueError("depth map must start at 0:0")
        for (a, b), (c, d) in zip(pts, pts[1:]):
            if not (c > a and d > b):
                raise ValueError("depth map must rise strictly")
        self.pts = [(a / meters_per_unit, b / meters_per_unit) for a, b in pts]

    def __call__(self, d):
        pts = self.pts
        for (a, b), (c, e) in zip(pts, pts[1:]):
            if d <= c:
                return b + (d - a) * (e - b) / (c - a)
        (a, b), (c, e) = pts[-2], pts[-1]
        return e + (d - c) * (e - b) / (c - a)


def layers():
    return sorted((o for o in bpy.data.objects if o.type == "MESH" and o.name.startswith(LAYER_PREFIX)),
                  key=lambda o: int(o.name[len(LAYER_PREFIX):]))


def union_bvh(objs):
    verts, faces = [], []
    for o in objs:
        off = len(verts)
        verts += [v.co.copy() for v in o.data.vertices]
        faces += [[off + i for i in p.vertices] for p in o.data.polygons]
    return BVHTree.FromPolygons(verts, faces)


class Ground:
    def __init__(self, bvh):
        self.bvh = bvh

    def __call__(self, x, z):
        for dx, dz in ((0, 0), (2e-4, 2e-4), (-2e-4, 2e-4), (2e-4, -2e-4), (-2e-4, -2e-4)):
            hit = self.bvh.ray_cast(Vector((x + dx, 1000.0, z + dz)), DOWN)
            if hit[0] is not None:
                return hit[0].y
        return None


def interface_planes(objs):
    """Heights of the flat boundaries between consecutive layers (top of N == bottom of N+1)."""
    planes = []
    for lower, upper in zip(objs, objs[1:]):
        top = max(v.co.y for v in lower.data.vertices)
        bottom = min(v.co.y for v in upper.data.vertices)
        if abs(top - bottom) > 1e-3:
            raise RuntimeError(f"{lower.name} top {top} != {upper.name} bottom {bottom}")
        planes.append(top)
    return planes


def capture_normals(mesh):
    mesh.calc_normals_split()
    attr = mesh.attributes.get("orig_nrm") or mesh.attributes.new("orig_nrm", "FLOAT_VECTOR", "CORNER")
    for i, loop in enumerate(mesh.loops):
        attr.data[i].vector = loop.normal


def plane_faces(bm, y, ground):
    out = []
    for f in bm.faces:
        if abs(f.normal.y) < 0.999:
            continue
        if any(abs(v.co.y - y) > 1e-4 for v in f.verts):
            continue
        c = f.calc_center_median()
        s = ground(c.x, c.z)
        if s is None or s - c.y <= ON_GROUND:
            continue  # flat ground, not a buried boundary
        out.append(f)
    return out


def split_buried_outline(bm, faces, ground, grid):
    face_set = set(faces)
    by_cuts = {}
    for f in faces:
        for e in f.edges:
            if sum(1 for lf in e.link_faces if lf in face_set) != 1:
                continue
            mid = (e.verts[0].co + e.verts[1].co) * 0.5
            s = ground(mid.x, mid.z)
            if s is None or s - mid.y <= ON_GROUND:
                continue  # outcrop line on the ground: keep exactly
            cuts = int(math.ceil(e.calc_length() / grid)) - 1
            if cuts > 0:
                by_cuts.setdefault(cuts, set()).add(e)
    n = 0
    for cuts, edges in by_cuts.items():
        bmesh.ops.subdivide_edges(bm, edges=list(edges), cuts=cuts, use_grid_fill=False)
        n += len(edges)
    return n


def retriangulate(bm, faces, y, grid, uv_layer, cdt_layer, stats, ground, depth_map):
    """Replace the flat faces at height y with a constrained Delaunay grid triangulation."""
    face_set = set(faces)
    sign = 1.0 if sum(f.normal.y for f in faces) > 0 else -1.0
    material = faces[0].material_index
    smooth = faces[0].smooth

    # Region lookup (also gives UVs for the new corners).
    region_verts = []
    index = {}
    for f in faces:
        for v in f.verts:
            if v not in index:
                index[v] = len(region_verts)
                region_verts.append(v)
    polys = [[index[v] for v in f.verts] for f in faces]
    region_bvh = BVHTree.FromPolygons([v.co.copy() for v in region_verts], polys)
    poly_uv = [[l[uv_layer].uv.copy() for l in f.loops] for f in faces]
    poly_co = [[v.co.copy() for v in f.verts] for f in faces]

    def inside(x, z):
        hit = region_bvh.ray_cast(Vector((x, y + 0.5, z)), DOWN, 1.0)
        return hit[2] if hit[0] is not None else None

    outline = []
    for f in faces:
        for e in f.edges:
            if sum(1 for lf in e.link_faces if lf in face_set) == 1:
                outline.append((index[e.verts[0]], index[e.verts[1]]))
    kd = kdtree.KDTree(len(outline) * 2)
    for a, b in outline:
        kd.insert(region_verts[a].co, a)
        kd.insert(region_verts[b].co, b)
    kd.balance()

    xs = [v.co.x for v in region_verts]
    zs = [v.co.z for v in region_verts]
    # A fine grid where the boundary is shallow (that is where the ground's relief matters),
    # a coarse one deeper down.
    grid_pts = []
    seen = set()
    for spacing, max_depth in ((grid * 3.0, None), (grid, FINE_DEPTH)):
        x = math.floor(min(xs) / spacing) * spacing + spacing * 0.5
        while x < max(xs):
            z = math.floor(min(zs) / spacing) * spacing + spacing * 0.5
            while z < max(zs):
                key = (round(x, 4), round(z, 4))
                if key not in seen and inside(x, z) is not None and kd.find(Vector((x, y, z)))[2] > grid * 0.3:
                    s = ground(x, z)
                    if max_depth is None or (s is not None and s - y < max_depth):
                        seen.add(key)
                        grid_pts.append((x, z))
                z += spacing
            x += spacing

    # The face between grid points is flat, the ground is not: where the moved boundary would
    # rise above a dip in the ground between its corners, add a point there and triangulate again.
    def lifted(x, z):
        s = ground(x, z)
        if s is None or s - y <= ON_GROUND:
            return y, s
        return s - depth_map(s - y), s

    extra = []
    taken = kdtree.KDTree(len(region_verts) + len(grid_pts))
    for v in region_verts:
        taken.insert(Vector((v.co.x, 0.0, v.co.z)), 0)
    for gx, gz in grid_pts:
        taken.insert(Vector((gx, 0.0, gz)), 0)
    taken.balance()
    for rnd in range(REFINE_ROUNDS):
        coords = [Vector((v.co.x, v.co.z)) for v in region_verts] + [Vector(p) for p in grid_pts + extra]
        out_co, _, out_faces, out_orig, _, _ = delaunay_2d_cdt(coords, outline, [], 0, 1e-7, True)
        keep = []
        for tri in out_faces:
            cx = sum(out_co[i].x for i in tri) / len(tri)
            cz = sum(out_co[i].y for i in tri) / len(tri)
            if inside(cx, cz) is not None:
                keep.append(tri)
        height = [lifted(c.x, c.y)[0] for c in out_co]
        added = []
        for tri in keep:
            hs = [height[i] for i in tri]
            if all(abs(h - y) < 1e-7 for h in hs):
                continue  # still flat at its old height, which is below the ground
            a, b, c = (out_co[i] for i in tri)
            worst, at = POKE_TOLERANCE, None
            samples = list(LATTICE)
            # The ground is flat between its own vertices, so checking at every ground vertex
            # inside the triangle (plus the edge walk below) finds where it dips the most.
            cx, cz = (a.x + b.x + c.x) / 3.0, (a.y + b.y + c.y) / 3.0
            radius = max((Vector((cx, cz)) - q).length for q in (a, b, c))
            det = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y)
            if abs(det) > 1e-12:
                for co, _, _ in GROUND_POINTS.find_range(Vector((cx, 0.0, cz)), radius):
                    wa = ((b.y - c.y) * (co.x - c.x) + (c.x - b.x) * (co.z - c.y)) / det
                    wb = ((c.y - a.y) * (co.x - c.x) + (a.x - c.x) * (co.z - c.y)) / det
                    wc = 1.0 - wa - wb
                    if min(wa, wb, wc) > 1e-6:
                        samples.append((wa, wb, wc))
            # The ground can stay flat next to an outline corner and only then rise: walk the
            # edges that leave a raised corner in small steps as well.
            for i, j in ((0, 1), (1, 2), (2, 0)):
                if abs(hs[i] - y) < 1e-7 and abs(hs[j] - y) < 1e-7:
                    continue
                pa, pb = out_co[tri[i]], out_co[tri[j]]
                n = max(2, int(math.ceil((pa - pb).length / EDGE_STEP)))
                for k in range(1, n):
                    t = k / n
                    w = [0.0, 0.0, 0.0]
                    w[i], w[j] = 1.0 - t, t
                    samples.append(tuple(w))
            for wa, wb, wc in samples:
                px, pz = a.x * wa + b.x * wb + c.x * wc, a.y * wa + b.y * wb + c.y * wc
                s = ground(px, pz)
                if s is None:
                    continue
                over = hs[0] * wa + hs[1] * wb + hs[2] * wc - s
                if over > worst:
                    worst, at = over, (px, pz)
            if at is not None and inside(*at) is not None:
                if taken.find(Vector((at[0], 0.0, at[1])))[2] > 1e-3 and all(
                        (at[0] - q[0]) ** 2 + (at[1] - q[1]) ** 2 > 1e-6 for q in added[-4:]):
                    added.append(at)
        stats["refine_points"] += len(added)
        if not added:
            break
        extra += added
        taken = kdtree.KDTree(len(region_verts) + len(grid_pts) + len(extra))
        for v in region_verts:
            taken.insert(Vector((v.co.x, 0.0, v.co.z)), 0)
        for gx, gz in grid_pts + extra:
            taken.insert(Vector((gx, 0.0, gz)), 0)
        taken.balance()
    else:
        stats["refine_unfinished"] += 1

    nreg = len(region_verts)
    new_verts = []
    for i, co2 in enumerate(out_co):
        orig = [o for o in out_orig[i]]
        reg = [o for o in orig if o < nreg]
        if reg:
            if len(reg) > 1:
                stats["merged_outline_verts"] += len(reg) - 1
            new_verts.append(region_verts[reg[0]])
        else:
            new_verts.append(bm.verts.new((co2.x, y, co2.y)))

    bmesh.ops.delete(bm, geom=list(faces), context="FACES_ONLY")
    created = 0
    for tri in keep:
        vs = [new_verts[i] for i in tri]
        if len(set(vs)) < 3:
            continue
        try:
            f = bm.faces.new(vs)
        except ValueError:
            stats["skipped_duplicate_faces"] += 1
            continue
        f.normal_update()
        if f.normal.y * sign < 0:
            f.normal_flip()
        f.material_index = material
        f.smooth = smooth
        f[cdt_layer] = 1 if sign > 0 else -1
        for loop in f.loops:
            co = loop.vert.co
            pi = inside(co.x, co.z)
            if pi is None:  # outline corner exactly on the edge of the region: nudge to the centroid
                c = f.calc_center_median()
                pi = inside(co.x * 0.999 + c.x * 0.001, co.z * 0.999 + c.z * 0.001)
            if pi is not None:
                w = poly_3d_calc(poly_co[pi], co)
                loop[uv_layer].uv = sum((poly_uv[pi][k] * w[k] for k in range(len(w))), Vector((0.0, 0.0)))
        created += 1
    stats["grid_points"] += len(grid_pts)
    stats["faces_removed"] += len(faces)
    stats["faces_created"] += created


def process_layer(obj, planes, ground, depth_map, grid, report):
    mesh = obj.data
    capture_normals(mesh)
    before = (len(mesh.vertices), len(mesh.polygons))
    lo = min(v.co.y for v in mesh.vertices) - 1e-3
    hi = max(v.co.y for v in mesh.vertices) + 1e-3

    bm = bmesh.new()
    bm.from_mesh(mesh)
    uv_layer = bm.loops.layers.uv.active
    cdt_layer = bm.faces.layers.int.new("cdt_face")
    stats = {"outline_edges_split": 0, "grid_points": 0, "faces_removed": 0, "faces_created": 0,
             "merged_outline_verts": 0, "skipped_duplicate_faces": 0, "refine_points": 0,
             "refine_unfinished": 0}
    for y in planes:
        if not (lo <= y <= hi):
            continue
        faces = plane_faces(bm, y, ground)
        if not faces:
            continue
        stats["outline_edges_split"] += split_buried_outline(bm, faces, ground, grid)
        faces = plane_faces(bm, y, ground)
        retriangulate(bm, faces, y, grid, uv_layer, cdt_layer, stats, ground, depth_map)

    ngons = [f for f in bm.faces if len(f.verts) > 4]
    if ngons:
        bmesh.ops.triangulate(bm, faces=ngons)
    bmesh.ops.delete(bm, geom=[e for e in bm.edges if not e.link_faces], context="EDGES")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_edges], context="VERTS")

    moved = 0
    max_shift = 0.0
    for v in bm.verts:
        s = ground(v.co.x, v.co.z)
        if s is None:
            raise RuntimeError(f"{obj.name}: no ground above {v.co}")
        d = s - v.co.y
        if d <= ON_GROUND:
            v.tag = False
            continue
        ny = s - depth_map(d)
        v.tag = abs(ny - v.co.y) > 1e-6
        if v.tag:
            moved += 1
            max_shift = max(max_shift, ny - v.co.y)
            v.co.y = ny
    bm.faces.index_update()
    moved_faces = {f.index for f in bm.faces if any(v.tag for v in f.verts)}
    bm.normal_update()
    bm.to_mesh(mesh)
    bm.free()

    # Unmoved faces keep their original corner normals. The new buried boundary faces all get the
    # plane's normal, so Unity can share their vertices (they are never seen); other moved faces
    # use their own normal.
    attr = mesh.attributes["orig_nrm"]
    cdt = mesh.attributes["cdt_face"]
    normals = []
    for p in mesh.polygons:
        fresh = p.index in moved_faces
        side = cdt.data[p.index].value
        for li in p.loop_indices:
            n = Vector(attr.data[li].vector)
            if side:
                normals.append(Vector((0.0, float(side), 0.0)))
            else:
                normals.append(p.normal.copy() if fresh or n.length < 0.5 else n.normalized())
    mesh.use_auto_smooth = True
    mesh.normals_split_custom_set(normals)
    mesh.attributes.remove(mesh.attributes["orig_nrm"])
    mesh.attributes.remove(mesh.attributes["cdt_face"])
    mesh.update()

    after = (len(mesh.vertices), len(mesh.polygons))
    report[obj.name] = dict(stats, verts_before=before[0], faces_before=before[1], verts_after=after[0],
                            faces_after=after[1], verts_moved=moved, max_rise_m=round(max_shift * MPU, 3))


def column(objs, x, z, mpu, ground_y):
    """Layer intervals straight down at (x, z), in metres below the ground."""
    out = []
    for o in objs:
        bvh = BVHTree.FromPolygons([v.co for v in o.data.vertices], [list(p.vertices) for p in o.data.polygons])
        hits, start = [], Vector((x, 1000.0, z))
        while len(hits) < 40:
            h = bvh.ray_cast(start, DOWN)
            if h[0] is None:
                break
            if not hits or hits[-1] - h[0].y > 1e-4:
                hits.append(h[0].y)
            start = h[0] + DOWN * 1e-4
        for top, bottom in zip(hits[0::2], hits[1::2]):
            out.append((o.name, round((ground_y - top) * mpu, 3), round((ground_y - bottom) * mpu, 3)))
    return sorted(out, key=lambda r: r[1])


def check(objs, ground, mpu, step=0.73):
    """Ground unchanged and layers still stacked in order (sampled on a grid)."""
    new_ground = Ground(union_bvh(objs))
    bvhs = [BVHTree.FromPolygons([v.co for v in o.data.vertices], [list(p.vertices) for p in o.data.polygons])
            for o in objs]
    worst_ground = 0.0
    worst_at = None
    changed = 0
    order_errors = 0
    samples = 0
    x = -149.414 + step * 0.5
    while x < 0:
        z = step * 0.5
        while z < 149.414:
            s0, s1 = ground(x, z), new_ground(x, z)
            if s0 is not None and s1 is not None:
                samples += 1
                if abs(s0 - s1) > 1e-3:
                    changed += 1
                if abs(s0 - s1) > worst_ground:
                    worst_ground, worst_at = abs(s0 - s1), (round(x, 2), round(z, 2))
                tops = []
                for b in bvhs:
                    h = b.ray_cast(Vector((x, 1000.0, z)), DOWN)
                    tops.append(h[0].y if h[0] is not None else None)
                present = [t for t in tops if t is not None]
                # first hit of a lower layer must not be above the first hit of a higher one
                if any(a > b + 2e-3 for a, b in zip(present, present[1:])):
                    order_errors += 1
            z += step
        x += step
    return {"samples": samples, "ground_changed_samples": changed, "max_ground_change_m": round(worst_ground * mpu, 5),
            "max_ground_change_at": worst_at, "order_errors": order_errors}


MPU = 2.0
GROUND_POINTS = None  # KD tree of the original ground's vertices (x, 0, z)


def main():
    global MPU
    args = parse_args()
    MPU = args.meters_per_unit
    depth_map = DepthMap(args.knots, MPU)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=args.input)
    objs = layers()
    planes = interface_planes(objs)
    ground = Ground(union_bvh(objs))
    global GROUND_POINTS
    on_ground = []
    for o in objs:
        for v in o.data.vertices:
            s = ground(v.co.x, v.co.z)
            if s is not None and abs(s - v.co.y) <= ON_GROUND:
                on_ground.append(v.co.copy())
    GROUND_POINTS = kdtree.KDTree(len(on_ground))
    for i, co in enumerate(on_ground):
        GROUND_POINTS.insert(Vector((co.x, 0.0, co.z)), i)
    GROUND_POINTS.balance()
    px, pz = (float(v) for v in args.probe.split(","))
    probe_ground = ground(px, pz)

    report = {"input": args.input, "knots_m": args.knots, "grid_units": args.grid, "planes": planes,
              "probe_before": column(objs, px, pz, MPU, probe_ground), "layers": {}}
    for o in objs:
        process_layer(o, planes, ground, depth_map, args.grid, report["layers"])
    report["probe_after"] = column(objs, px, pz, MPU, probe_ground)
    report["check"] = check(objs, ground, MPU)

    # Same exporter and defaults as the original file (Blender 3.6.5, FBX IO 5.4.0).
    bpy.ops.export_scene.fbx(filepath=args.output, use_selection=False)
    text = json.dumps(report, ensure_ascii=False, indent=1)
    if args.report:
        with open(args.report, "w", encoding="utf-8") as fh:
            fh.write(text)
    print("THIN_STRATA_REPORT", text)


main()
