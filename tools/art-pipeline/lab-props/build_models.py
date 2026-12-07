#!/usr/bin/env python3
"""Build the laboratory OBJ set and a single 1024 px atlas. Requires numpy and Pillow.
Set LAB_JP_FONT to a Japanese TrueType/OpenType font on systems without Hiragino."""

import math
import os
import sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE.parent / "field-tools"))
from meshlib import Model, box, cyl, ring, loft, lathe, tube, moved, rot_x, rot_z  # noqa: E402

OUT = HERE.parents[2] / "Assets" / "Art" / "LabProps"
OUT.mkdir(parents=True, exist_ok=True)
COLORS = dict(
    iron="#364d50",
    enamel="#607e77",
    brass="#be9759",
    oak="#ab8058",
    edge="#d4ab77",
    paper="#e6dfc7",
    red="#a65342",
    ochre="#cd9a57",
    slate="#606977",
    marl="#ad8975",
    basalt="#50555a",
    ash="#a9a99a",
    pack="#567269",
    rubber="#494740",
    helmet="#dba745",
    sand="#d4c2a2",
)
TILES = {name: (i * 60 + 30, 991) for i, name in enumerate(COLORS)}
ART = {}
FONT = os.environ.get("LAB_JP_FONT", "/System/Library/Fonts/ヒラギノ角ゴシック W6.ttc")


def font(size):
    return ImageFont.truetype(FONT, size)


def make_atlas():
    atlas = Image.new("RGB", (1024, 1024), "#efe7cf")
    d = ImageDraw.Draw(atlas)
    for name, (x, y) in TILES.items():
        d.rectangle((x - 29, y - 30, x + 29, y + 31), fill=COLORS[name])
    for i, (title, eng) in enumerate(
        [
            ("地質図", "GEOLOGICAL MAP"),
            ("地層柱状図", "COLUMNAR LOG"),
            ("地質年代表", "GEOLOGICAL TIME"),
            ("地形図", "TOPOGRAPHY"),
        ]
    ):
        p = Image.new("RGB", (252, 360), "#eee6d2")
        g = ImageDraw.Draw(p)
        ink = "#344d4c"
        accent = ["#a55b40", "#6a8377", "#946c4d", "#597c82"][i]
        g.rectangle((0, 0, 252, 6), fill=accent)
        g.text(
            (15, 13), f"FIELD SURVEY    /    PL. 0{i + 1}", font=font(10), fill=accent
        )
        g.text((13, 31), title, font=font(29), fill=ink)
        g.text((16, 70), eng, font=font(11), fill=ink)
        g.line((16, 94, 236, 94), fill=ink)
        if i == 0:
            # Fictional survey sheet. Unit IDs have no connection to the playable field.
            g.rectangle((16, 108, 236, 293), fill="#cab98b")
            for j, c in enumerate(
                ["#a5b696", "#d6af7c", "#a0b4ad", "#ba8268", "#e3c59b"]
            ):
                pts = [
                    (
                        x,
                        120
                        + j * 26
                        + 12 * math.sin(x / 34 + j * 0.35)
                        + 4 * math.cos(x / 16),
                    )
                    for x in range(16, 237, 4)
                ]
                g.polygon(pts + [(236, 293), (16, 293)], fill=c)
                g.line(pts, fill="#836d52")
            g.line(
                [
                    (24, 249),
                    (63, 231),
                    (94, 241),
                    (128, 210),
                    (167, 205),
                    (202, 180),
                    (230, 184),
                ],
                fill="#587986",
                width=4,
            )
            for x, y in [(58, 179), (126, 226), (193, 151)]:
                g.ellipse((x - 3, y - 3, x + 3, y + 3), fill=ink)
            g.text(
                (17, 301), "A     B     C     /     1 : 25 000", font=font(12), fill=ink
            )
        elif i == 1:
            for j, (y, h, col) in enumerate(
                [
                    (110, 44, "#bc8c69"),
                    (154, 34, "#93a59b"),
                    (188, 59, "#d4b886"),
                    (247, 42, "#969eaa"),
                ]
            ):
                g.rectangle((64, y, 133, y + h - 2), fill=col)
                for yy in range(y + 8, y + h - 3, 9):
                    for xx in range(69, 128, 14):
                        g.line((xx, yy, xx + 4 + j, yy + (j % 2) * 2), fill=ink)
                g.line((136, y, 159, y), fill=ink)
                g.text((162, y + 2), f"U-{4 - j:02d}", font=font(12), fill=ink)
            for j in range(19):
                yy = 110 + j * 10
                g.line((46 - (j % 5 == 0) * 6, yy, 55, yy), fill=ink)
            g.text((17, 301), "観察区間   /   模式柱", font=font(13), fill=ink)
        elif i == 2:
            for j, (label, t, col) in enumerate(
                [
                    ("新生代", "66 Ma", "#c58f61"),
                    ("中生代", "252 Ma", "#809f94"),
                    ("古生代", "539 Ma", "#a69bb2"),
                    ("先カンブリア時代", "4600 Ma", "#b1917c"),
                ]
            ):
                y = 111 + j * 47
                g.rectangle((19, y, 51, y + 38), fill=col)
                g.text((62, y + 1), label, font=font(16), fill=ink)
                g.text((64, y + 22), t, font=font(10), fill=ink)
            g.text((17, 307), "年代境界   /   概数", font=font(12), fill=ink)
        else:
            img = Image.new("RGB", (220, 185), "#d8d7b1")
            g2 = ImageDraw.Draw(img)
            for j in range(23, 0, -1):
                pts = []
                for a in np.linspace(0, 2 * math.pi, 110):
                    r = (
                        j
                        * 5.5
                        * (
                            1
                            + 0.13 * math.sin(3 * a + 0.5)
                            + 0.08 * math.cos(5 * a + j * 0.04)
                        )
                    )
                    pts.append((105 + r * math.cos(a) * 1.35, 107 + r * math.sin(a)))
                g2.polygon(
                    pts,
                    fill=["#c8cba3", "#cfd1ac", "#d9d7b1", "#e1dbb8"][
                        min(3, (23 - j) // 6)
                    ],
                )
                g2.line(pts + [pts[0]], fill="#8e9271", width=2 if j % 5 == 0 else 1)
            p.paste(img, (16, 108))
            g.text((17, 301), "等高線   /   10 m", font=font(13), fill=ink)
        g.line((16, 327, 236, 327), fill=accent)
        g.text((16, 334), "G-LAB    /    地学研究室", font=font(11), fill=ink)
        x = 2 + i * 256
        atlas.paste(p, (x, 2))
        ART["plate" + str(i)] = (x + 1, 3, x + 250, 360)
    # One matte scenic print behind the window frame.
    p = Image.new("RGB", (508, 224), "#c5d6d1")
    g = ImageDraw.Draw(p)
    g.ellipse((356, 25, 391, 60), fill="#eadbb4")
    for j, c in enumerate(["#afbab0", "#8faaa2", "#748f84", "#536e61"]):
        pts = [
            (
                x,
                107
                + j * 26
                + 16 * math.sin(x / (59 - j * 5) + 2 * j)
                + 7 * math.cos(x / 29 + j),
            )
            for x in range(0, 510, 3)
        ]
        g.polygon(pts + [(509, 224), (0, 224)], fill=c)
    atlas.paste(p, (2, 370))
    ART["window"] = (3, 371, 508, 592)
    for i, (k, t) in enumerate(
        [("core", "岩芯資料室"), ("spec", "岩石標本"), ("gear", "野外装備")]
    ):
        y = 612 + i * 80
        d.rectangle((4, y, 504, y + 68), fill="#3e5856")
        d.text((17, y + 4), t, font=font(36), fill="#f1e4c9")
        d.text(
            (261, y + 25),
            ["CORE ARCHIVE", "SPECIMENS", "FIELD KIT"][i],
            font=font(16),
            fill="#d5c49e",
        )
        ART[k] = (5, y + 1, 503, y + 67)
    # Powder-coated drawer fronts. The inset pocket and folded lip stay legible
    # on the nearest bench without adding separate draw calls for the hardware.
    panel = Image.new("RGB", (272, 404), "#817e75")
    g = ImageDraw.Draw(panel)
    for top, bottom in [(3, 112), (117, 245), (250, 400)]:
        g.rectangle((3, top, 268, bottom), fill="#d9d5c8")
        g.line((4, top + 1, 267, top + 1), fill="#ece9dc", width=2)
        g.line((267, top + 2, 267, bottom), fill="#b8b5aa", width=2)
        g.rounded_rectangle((94, top + 15, 179, top + 30), radius=3, fill="#a8a69d")
        g.rounded_rectangle((97, top + 16, 176, top + 26), radius=2, fill="#424a4a")
        g.line((99, top + 25, 174, top + 25), fill="#747e7c", width=2)
    atlas.paste(panel, (524, 401))
    ART["drawers"] = (524, 401, 795, 804)
    # Field sketches use anonymous sections, not layers or answers from the game.
    board = Image.new("RGB", (210, 130), "#eff0e6")
    g = ImageDraw.Draw(board)
    g.text((9, 5), "露頭スケッチ", font=font(14), fill="#394e53")
    g.line((10, 26, 198, 26), fill="#a4b0ac")
    for i, heights in enumerate([(17, 15, 31), (22, 25, 16), (29, 13, 21)]):
        x, y = 14 + i * 44, 39
        for j, height in enumerate(heights):
            g.rectangle((x, y, x + 21, y + height), outline="#4f6667")
            for h in range(y + 3, y + height - 2, 5):
                if j == 1:
                    g.line((x + 3, h, x + 18, h - 1), fill="#88948d")
                else:
                    for dx in (4, 11, 17):
                        g.point((x + dx + h % 2, h), fill="#667c78")
            y += height
        g.text((x + 5, 105), chr(65 + i), font=font(12), fill="#495e64")
    for y, width in [(43, 39), (56, 46), (69, 30), (91, 41)]:
        g.line((146, y, 146 + width, y - 1), fill="#8b968d", width=2)
    atlas.paste(board, (808, 410))
    ART["whiteboard"] = (808, 410, 1017, 539)
    atlas.save(OUT / "LabAtlas.png")


class Prop(Model):
    def block(self, c, s, color):
        self.add(box(c, s), color, 0)

    def rod(self, a, b, r, color, seg=8):
        self.add(cyl(a, b, r, seg=seg), color, 42)

    def print_face(self, x, y, z, w, h, key):
        # Front is -Z. Store identical local projection for both triangles.
        verts = [
            (x - w / 2, y - h / 2, z),
            (x - w / 2, y + h / 2, z),
            (x + w / 2, y + h / 2, z),
            (x + w / 2, y - h / 2, z),
        ]
        self.add((verts, [(0, 1, 2, 3)]), (key, x, y, w, h), 0)

    def write(self):
        vertices = {}
        normals = {}
        uvs = {}
        faces = []

        def index(table, values):
            key = tuple(round(float(v), 5) for v in values)
            return table.setdefault(key, len(table) + 1)

        for mat, pts, norms in self.triangles():
            face = []
            for (x, y, z), (nx, ny, nz) in zip(pts, norms):
                if isinstance(mat, tuple):
                    key, cx, cy, w, h = mat
                    left, top, right, bottom = ART[key]
                    px = left + (right - left) * (0.5 + (x - cx) / w)
                    py = bottom - (bottom - top) * (0.5 + (y - cy) / h)
                else:
                    px, py = TILES[mat]
                face.append(
                    (
                        index(vertices, (-x, y, z)),
                        index(uvs, (px / 1024, 1 - py / 1024)),
                        index(normals, (-nx, ny, nz)),
                    )
                )
            faces.append(face[::-1])
        with (OUT / (self.name + ".obj")).open("w", newline="\n") as f:
            f.write("# Generated by lab-props/build_models.py\no " + self.name + "\n")
            for typ, items in [("v", vertices), ("vt", uvs), ("vn", normals)]:
                for key in items:
                    f.write(typ + " " + " ".join(f"{v:.5f}" for v in key) + "\n")
            for face in faces:
                f.write("f " + " ".join("%d/%d/%d" % corner for corner in face) + "\n")
        return len(faces)


def archive():
    m = Prop("CoreArchive")
    for x in [-1.78, 0, 1.78]:
        for z in [-0.20, 0.23]:
            m.block((x, 1.13, z), (0.055, 2.26, 0.055), "iron")
    m.block((0, 2.18, 0.02), (3.62, 0.28, 0.46), "enamel")
    m.print_face(0, 2.18, -0.216, 1.9, 0.245, "core")
    colors = ["marl", "slate", "ochre", "basalt", "ash", "sand", "red"]
    for tier in range(3):
        y = 0.26 + tier * 0.59
        m.block((0, y, 0.02), (3.61, 0.065, 0.54), "iron")
        for side in range(2):
            x = (side - 0.5) * 1.77
            # Tip each open tray towards eye level to expose the core lengths from the aisle.
            transform = rot_x(-48)
            origin = (x, y + 0.20, 0)

            def part(shape, mat):
                m.add(moved(shape, origin, transform), mat, 32)

            part(box((0, 0, 0), (1.64, 0.034, 0.44)), "oak")
            for sx in [-0.805, 0.805]:
                part(box((sx, 0.066, 0), (0.035, 0.14, 0.44)), "edge")
            for row in range(4):
                z = -0.213 + row * 0.143
                part(box((0, 0.047, z), (1.59, 0.09, 0.025)), "edge")
            for row in range(3):
                z = -0.144 + row * 0.143
                for seg in range(4):
                    start = -0.766 + seg * 0.386
                    part(
                        cyl((start, 0.071, z), (start + 0.358, 0.071, z), 0.062, seg=8),
                        colors[(tier * 3 + row + seg // 2 + side * 2) % len(colors)],
                    )
            m.block((x + 0.62, y + 0.068, -0.255), (0.20, 0.07, 0.01), "paper")
    return m


def cabinet():
    m = Prop("SpecimenCabinet")
    for x in [-1.18, 1.18]:
        m.block((x, 0.92, 0), (0.07, 1.84, 0.45), "oak")
    m.block((0, 0.94, 0.19), (2.35, 1.82, 0.05), "enamel")
    for y in [0.12, 0.57, 1.1, 1.68]:
        m.block((0, y, 0), (2.4, 0.06, 0.46), "edge")
    for i in range(3):
        x = (i - 1) * 0.77
        m.block((x, 0.33, -0.04), (0.73, 0.34, 0.38), "oak")
        m.block((x, 0.35, -0.24), (0.17, 0.035, 0.045), "iron")
    rng = np.random.default_rng(42)
    for i in range(8):
        x = -0.88 + (i % 4) * 0.59
        y = 0.61 + (i // 4) * 0.53
        m.block((x, y, -0.04), (0.46, 0.028, 0.28), "iron")
        m.block((x, y + 0.023, -0.156), (0.14, 0.012, 0.045), "paper")
        rings = []
        for yy, r in [(0, 0.15), (0.085, 0.20), (0.18, 0.125), (0.24, 0.061)]:
            rings.append(
                [
                    (
                        x + r * (0.86 + 0.27 * rng.random()) * math.cos(a),
                        y + 0.03 + yy + 0.02 * rng.random(),
                        r * 0.69 * math.sin(a),
                    )
                    for a in np.arange(7) * 2 * math.pi / 7
                ]
            )
        m.add(
            loft(rings),
            ["slate", "red", "ash", "basalt", "ochre", "sand", "marl", "slate"][i],
            0,
        )
        if i in (2, 5):
            pts = []
            for a in np.linspace(0, math.pi * 4.5, 40):
                r = 0.008 + 0.0067 * a
                pts.append((x + r * math.cos(a), y + 0.135 + r * math.sin(a), -0.114))
            m.add(tube(pts, 0.010, seg=5), "edge", 38)
    m.print_face(0, 1.78, -0.23, 1.5, 0.19, "spec")
    m.block((0, 1.78, 0), (2.4, 0.2, 0.45), "enamel")
    return m


def equipment():
    m = Prop("FieldEquipment")
    m.block((0, 1.42, 0.045), (2.04, 0.16, 0.1), "oak")
    for x in [-0.70, -0.06, 0.68]:
        m.rod((x, 1.44, 0), (x, 1.40, -0.14), 0.023, "brass")
    # Safety helmet with a brim and a raised longitudinal rib.
    m.add(
        lathe(
            (-0.68, 1.30, -0.16),
            (0, 1, 0),
            [
                (0.225, 0),
                (0.223, 0.023),
                (0.173, 0.042),
                (0.165, 0.12),
                (0.11, 0.184),
                (0.046, 0.202),
            ],
            seg=16,
        ),
        "helmet",
        45,
    )
    m.block((-0.68, 1.49, -0.16), (0.027, 0.035, 0.19), "ochre")
    for x in [-0.17, 0.14]:
        m.add(
            tube(
                [
                    (x, 1.40, -0.07),
                    (x, 1.26, -0.20),
                    (x, 0.88, -0.26),
                    (x, 0.78, -0.11),
                ],
                0.037,
                seg=6,
            ),
            "rubber",
        )

    def bag(x, y, z, w, h, d, col):
        m.add(
            loft(
                [
                    ring((x, y + dy * h, z), (0, 1, 0), w * r, d * r, seg=8)
                    for dy, r in [(0, 0.78), (0.12, 1), (0.8, 1), (1, 0.68)]
                ]
            ),
            col,
            35,
        )

    bag(0, 0.72, -0.18, 0.238, 0.60, 0.15, "pack")
    bag(0, 0.77, -0.32, 0.16, 0.26, 0.065, "enamel")
    for x in [-0.125, 0.125]:
        m.block((x, 1.09, -0.315), (0.029, 0.36, 0.027), "edge")
    m.add(
        moved(
            cyl((0, -0.24, 0), (0, 0.22, 0), 0.026, seg=9),
            (0.66, 1.15, -0.14),
            rot_z(-15),
        ),
        "oak",
    )
    m.add(
        loft(
            [
                ring((x, 1.37 + dy, -0.15), (1, 0, 0), h, w, seg=6)
                for x, dy, h, w in [
                    (0.43, -0.07, 0.012, 0.005),
                    (0.58, 0, 0.044, 0.043),
                    (0.77, 0, 0.044, 0.045),
                ]
            ]
        ),
        "iron",
    )
    for x in [0.40, 0.68]:
        bag(x, 0.08, -0.12, 0.10, 0.41, 0.115, "rubber")
        bag(x, 0.034, -0.20, 0.12, 0.15, 0.20, "rubber")
        m.block((x, 0.033, -0.19), (0.23, 0.044, 0.37), "oak")
    m.block((0, 1.73, 0.03), (2.03, 0.22, 0.12), "enamel")
    m.print_face(0, 1.73, -0.034, 1.48, 0.19, "gear")
    return m


def panel(i):
    m = Prop("SurveyPlate" + str(i + 1))
    m.block((0, 0, 0), (0.77, 1.09, 0.045), "oak")
    m.print_face(0, 0, -0.025, 0.735, 1.053, "plate" + str(i))
    return m


def drawer_front():
    front = Prop("BenchDrawers")
    front.print_face(0, 0, 0, 0.55, 0.84, "drawers")
    return front


def window():
    m = Prop("LandscapeWindow")
    m.block((0, 0, 0), (2.77, 1.26, 0.09), "edge")
    m.print_face(0, 0, -0.05, 2.64, 1.14, "window")
    m.block((0, 0, -0.065), (0.043, 1.19, 0.04), "oak")
    m.block((0, -0.64, -0.04), (2.86, 0.08, 0.24), "edge")
    return m


def bench():
    m = Prop("ProcessingTools")
    for i in range(3):
        m.add(
            lathe(
                (-0.33, 0.03 + i * 0.057, 0),
                (0, 1, 0),
                [
                    (0.13, 0),
                    (0.153, 0.006),
                    (0.153, 0.048),
                    (0.144, 0.058),
                    (0.13, 0.052),
                ],
                seg=16,
            ),
            "brass",
            30,
        )
    m.block((0.09, 0.034, 0), (0.28, 0.068, 0.22), "enamel")
    m.rod((0.09, 0.071, 0), (0.09, 0.135, 0), 0.027, "iron")
    m.rod((0.09, 0.135, 0), (0.09, 0.148, 0), 0.12, "ash", 12)
    for i in range(2):
        x = 0.37 + i * 0.13
        m.add(
            loft(
                [
                    ring((x, y, 0), (0, 1, 0), rx, rz, seg=6)
                    for y, rx, rz in [
                        (0, 0.075, 0.038),
                        (0.12, 0.09, 0.041),
                        (0.20, 0.072, 0.013),
                    ]
                ]
            ),
            "paper",
            0,
        )
        m.block((x, 0.18, -0.021), (0.135, 0.027, 0.02), "red")
    return m


def whiteboard():
    m = Prop("FieldNotes")
    m.block((0, 0, 0), (1.46, 0.93, 0.053), "iron")
    m.print_face(0, 0, -0.033, 1.40, 0.87, "whiteboard")
    m.block((0, -0.49, -0.02), (1.46, 0.032, 0.095), "iron")
    return m


if __name__ == "__main__":
    make_atlas()
    props = [
        archive(),
        cabinet(),
        equipment(),
        window(),
        bench(),
        whiteboard(),
        drawer_front(),
    ] + [panel(i) for i in range(4)]
    total = sum(p.write() for p in props)
    print(f"{len(props)} models, {total} triangles")
    if total > 10000:
        raise ValueError("Triangle budget exceeded")
