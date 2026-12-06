# strata — thinner buried layers in the field model

`thin_strata.py` rewrites `Assets/Model/Terrier/0629final.fbx` so that the story drill site
(`FieldSiteLayout.DrillPosition`) passes through five strata in its 0–10 m of cores, while
the ground surface, every outcrop and every exposed layer boundary stay exactly where they
were.

## What the model is

`0629final.fbx` holds `dem (2)` (unused in the game) and `GeologyStratum_Layer_1`…`_8`.
Together the eight layers are a 10 Blender-unit (20 m in MainScene, which scales the
prefab by 2) thick shell under the terrain, cut by horizontal planes every 2.78 units
(5.56 m). A layer therefore shows on the ground where the terrain crosses its height band,
and at the drill site the 0–10 m core used to see only 大年寺層 → 向山層 → 広瀬川凝灰岩部層.

## What the script does

1. `S(x, z)` = first hit from above on all layers (the ground).
2. Every buried flat boundary (stored as a few huge triangles whose corners all sit on
   the ground) is re-triangulated: constrained Delaunay over its exact outline plus a
   1-unit grid where it is less than 3 units deep and a 3-unit grid below that. Its edges
   along the model's outer walls are split to the same spacing.
3. Each vertex below the ground moves to depth `f(S − y)`; `f` is the piecewise-linear map
   given by `--knots` in metres. Ground vertices have depth 0 and do not move.
4. Where the new flat triangles would rise above a dip in the ground between their corners
   (checked at every ground vertex inside them and along their edges), points are added and
   the boundary is triangulated again, up to 12 rounds.
5. Unmoved faces keep their original normals; new boundary faces get the plane normal so
   Unity can share their vertices.
6. Exported with Blender's FBX defaults, as the original was (Blender 3.6.5, FBX IO 5.4.0),
   so object and mesh names — and with them Unity's fileIDs, the prefab and MainScene
   references and the MeshColliders — are unchanged.

Default depth map (`--knots`): `0:0, 1.3:1.3, 6.03:3.0, 17.14:7.0, 20:12`. Down to 1.3 m
nothing changes; the old 6.03 m and 17.14 m boundaries under the drill site move to 3 m and
7 m (the layers between become about 2 m thick); the shell's bottom moves from 20 m to 12 m
deep, still below the 10 m the drill tower reaches.

The script writes a JSON report (`--report`) with the column under the drill site before
and after, vertex counts, and a check on a 0.73-unit grid that the ground is unchanged and
the layers are still stacked in order.

## Re-running

The input must be the **original** model (the committed one is already thinned). It is
the LFS object of `Assets/Model/Terrier/0629final.fbx` at commit `a2e5d17`:

```bash
git show a2e5d17:Assets/Model/Terrier/0629final.fbx | git lfs smudge > /tmp/0629final-original.fbx
/Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup \
  --python tools/art-pipeline/strata/thin_strata.py -- \
  --input /tmp/0629final-original.fbx \
  --output Assets/Model/Terrier/0629final.fbx \
  --report tools/art-pipeline/strata/last-run.json
```

It takes a few minutes. Change `--knots` (metres) to move the boundaries; `--probe`
(mesh-space x,z) is the drill site the report describes.
