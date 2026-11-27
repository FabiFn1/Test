"""Teile auf den Bändern: elf Formen, passend zu den Symbolen im Spiel (iconArt in src/ui/36-bedienung.js).
Jede Form: Ecken mit eigener Farbe und aV (1 = wird mit der Farbe des Materials eingefärbt, 0 = behält die eigene Farbe,
z. B. Holz, Metallbeschläge, Chips). Unterkante bei y = −0,06 (liegt so auf dem Gurt), etwa 0,3 breit.
Ausgabe: blender/ausgabe/figuren/teile.json (Spiel-Koordinaten, Y oben)."""
import base64
import json
import math
import os
import random
import sys

import bpy
import bmesh  # noqa: E402  (erst nach bpy importierbar)
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gemeinsam import leeren  # noqa: E402

AUS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "ausgabe", "figuren")
os.makedirs(AUS, exist_ok=True)
R = random.Random(5)
U = -0.06  # Unterkante
HOLZ, METALL, DUNKEL, GOLD, WEISS = (0.55, 0.38, 0.22), (0.62, 0.64, 0.66), (0.08, 0.08, 0.09), (0.85, 0.65, 0.2), (1, 1, 1)
TEILE = []


def merk(ob, farbe=WEISS, aV=1, glatt=False, hell=None):
    ob["farbe"], ob["aV"], ob["glatt"] = farbe, aV, glatt
    ob["hell"] = hell or 0
    TEILE.append(ob)
    return ob


def kasten(gr, ort, fase=0.008, drehung=(0, 0, 0)):
    bpy.ops.mesh.primitive_cube_add(size=1, location=ort, rotation=drehung)
    o = bpy.context.object
    o.scale = gr
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if fase:
        m = o.modifiers.new("f", "BEVEL")
        m.width = fase
        m.segments = 1
        bpy.ops.object.modifier_apply(modifier=m.name)
    return o


def zyl(r, h, ort, ecken=16, drehung=(0, 0, 0), r_oben=None):
    bpy.ops.mesh.primitive_cone_add(vertices=ecken, radius1=r, radius2=r if r_oben is None else r_oben, depth=h, location=ort, rotation=drehung)
    return bpy.context.object


def ring(r, d, ort, drehung=(0, 0, 0), ecken=16):
    bpy.ops.mesh.primitive_torus_add(major_radius=r, minor_radius=d, major_segments=ecken, minor_segments=6, location=ort, rotation=drehung)
    return bpy.context.object


def stein(r, ort, seed):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=r, location=ort)
    o = bpy.context.object
    rr = random.Random(seed)
    for v in o.data.vertices:
        v.co *= rr.uniform(0.75, 1.15)
        v.co.z *= 0.8
    return o


def form_brocken():
    for i, (x, y, r) in enumerate(((-0.04, -0.03, 0.11), (0.07, 0.04, 0.085), (-0.02, 0.08, 0.07))):
        merk(stein(r, (x, y, U + r * 0.75), i), hell=0.25)


def form_platte():
    merk(kasten((0.32, 0.32, 0.07), (0, 0, U + 0.035), 0.012))
    merk(kasten((0.1, 0.05, 0.004), (0.06, 0.08, U + 0.072), 0.0), farbe=(0.75, 0.75, 0.75))  # Prägung


def form_spule():
    for y in (-0.11, 0.11):
        merk(zyl(0.14, 0.025, (0, y, U + 0.14), 14, (math.pi / 2, 0, 0)), farbe=HOLZ, aV=0, glatt=True)
    merk(zyl(0.11, 0.2, (0, 0, U + 0.14), 14, (math.pi / 2, 0, 0)), glatt=True)  # Wicklung
    for k in range(3):  # Wicklungslagen als leicht dickere Bänder
        merk(zyl(0.113, 0.012, (0, -0.06 + k * 0.06, U + 0.14), 14, (math.pi / 2, 0, 0)), glatt=True, hell=0.2)


def form_chip():
    merk(kasten((0.3, 0.24, 0.02), (0, 0, U + 0.01), 0.003))  # Platine (eingefärbt)
    for x, y, s in ((-0.06, 0, 0.1), (0.08, 0.05, 0.06), (0.08, -0.06, 0.05)):
        merk(kasten((s, s, 0.02), (x, y, U + 0.03), 0.003), farbe=DUNKEL, aV=0)
    for k in range(8):
        merk(kasten((0.012, 0.03, 0.004), (-0.13 + k * 0.015, 0.1, U + 0.022), 0.0), farbe=GOLD, aV=0)


def form_kolben():
    merk(zyl(0.1, 0.12, (0, 0, U + 0.06), 12, r_oben=0.1), glatt=True)
    bpy.ops.mesh.primitive_uv_sphere_add(segments=12, ring_count=6, radius=0.1, location=(0, 0, U + 0.12))
    merk(bpy.context.object, glatt=True)
    merk(zyl(0.035, 0.1, (0, 0, U + 0.25), 12), farbe=(0.85, 0.9, 0.92), aV=0, glatt=True)  # Hals (Glas)
    merk(zyl(0.04, 0.025, (0, 0, U + 0.31), 12), farbe=DUNKEL, aV=0)  # Stopfen


def form_fass():
    merk(zyl(0.12, 0.27, (0, 0, U + 0.135), 14), glatt=True)
    for z in (0.06, 0.135, 0.21):
        merk(zyl(0.124, 0.014, (0, 0, U + z), 14), farbe=(0.25, 0.25, 0.27), aV=0, glatt=True)
    merk(zyl(0.11, 0.006, (0, 0, U + 0.272), 14), farbe=(0.3, 0.3, 0.32), aV=0)
    merk(zyl(0.02, 0.012, (0.05, 0, U + 0.28), 8), farbe=DUNKEL, aV=0)


def form_rad():
    bm = bmesh.new()
    zaehne, ra, ri, h = 12, 0.15, 0.125, 0.07
    pts = []
    for k in range(zaehne * 4):
        a = k / (zaehne * 4) * math.tau
        r = ra if k % 4 in (1, 2) else ri
        pts.append((r * math.cos(a), r * math.sin(a)))
    unten = [bm.verts.new((x, y, U)) for x, y in pts]
    oben = [bm.verts.new((x, y, U + h)) for x, y in pts]
    bm.faces.new(unten[::-1])
    bm.faces.new(oben)
    n = len(pts)
    for i in range(n):
        bm.faces.new((unten[i], unten[(i + 1) % n], oben[(i + 1) % n], oben[i]))
    me = bpy.data.meshes.new("Rad")
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new("Rad", me)
    bpy.context.collection.objects.link(ob)
    merk(ob)
    merk(zyl(0.045, h + 0.01, (0, 0, U + h / 2), 16), farbe=METALL, aV=0, glatt=True)  # Nabe
    merk(zyl(0.02, h + 0.02, (0, 0, U + h / 2), 8), farbe=DUNKEL, aV=0)  # Bohrung


def form_stab():
    for y, z in ((-0.06, 0.04), (0.06, 0.04), (0.0, 0.135)):
        merk(zyl(0.05, 0.34, (0, y, U + z + 0.01), 10, (0, math.pi / 2, 0)), glatt=True)
    for x in (-0.1, 0.1):
        merk(kasten((0.02, 0.24, 0.012), (x, 0, U + 0.19), 0.0), farbe=DUNKEL, aV=0)  # Spannband oben
        for y in (-0.115, 0.115):
            merk(kasten((0.02, 0.012, 0.15), (x, y, U + 0.11), 0.0), farbe=DUNKEL, aV=0)


def form_akku():
    merk(kasten((0.24, 0.16, 0.2), (0, 0, U + 0.1), 0.015))
    merk(kasten((0.25, 0.17, 0.05), (0, 0, U + 0.17), 0.01), farbe=DUNKEL, aV=0)  # Deckel
    for x, c in ((-0.06, (0.75, 0.12, 0.08)), (0.06, DUNKEL)):
        merk(zyl(0.02, 0.03, (x, 0, U + 0.21), 10), farbe=c, aV=0)


def form_figur():
    merk(kasten((0.16, 0.14, 0.14), (0, 0, U + 0.11), 0.02))  # Rumpf
    merk(kasten((0.11, 0.1, 0.08), (0, 0, U + 0.23), 0.015), farbe=METALL, aV=0)  # Kopf
    merk(kasten((0.012, 0.07, 0.025), (0.056, 0, U + 0.24), 0.0), farbe=(0.3, 0.8, 1.0), aV=0, hell=1)  # Augenleiste
    for y in (-0.05, 0.05):
        merk(kasten((0.05, 0.04, 0.04), (0, y, U + 0.02), 0.005), farbe=DUNKEL, aV=0)
        merk(kasten((0.04, 0.03, 0.11), (0, y * 2.0, U + 0.12), 0.006), farbe=METALL, aV=0)


def form_kiste():
    merk(kasten((0.27, 0.27, 0.22), (0, 0, U + 0.11), 0.01))
    for z in (0.01, 0.21):  # Kanten aus Holz
        for dy in (-0.13, 0.13):
            merk(kasten((0.28, 0.02, 0.02), (0, dy, U + z), 0.0), farbe=HOLZ, aV=0)
        for dx in (-0.13, 0.13):
            merk(kasten((0.02, 0.28, 0.02), (dx, 0, U + z), 0.0), farbe=HOLZ, aV=0)
    for dx in (-0.13, 0.13):
        for dy in (-0.13, 0.13):
            merk(kasten((0.02, 0.02, 0.22), (dx, dy, U + 0.11), 0.0), farbe=HOLZ, aV=0)
    merk(kasten((0.1, 0.004, 0.06), (0.04, -0.137, U + 0.12), 0.0), farbe=(0.92, 0.92, 0.9), aV=0)  # Etikett


def ausgeben_formen():
    erg = {}
    dg = None
    for name, f in FORMEN.items():
        leeren()
        TEILE.clear()
        f()
        dg = bpy.context.evaluated_depsgraph_get()
        P, Nn, C, V = [], [], [], []
        for ob in TEILE:
            for p in ob.data.polygons:
                p.use_smooth = bool(ob["glatt"])
            me = ob.evaluated_get(dg).to_mesh()
            me.transform(ob.matrix_world)
            me.calc_loop_triangles()
            rr = random.Random(hash(ob.name) & 0xffff)
            for tri in me.loop_triangles:
                # Leichte Helligkeitsunterschiede je Fläche bei Steinen und Wicklungen: wirkt natürlicher
                g = 1.0 - ob["hell"] * rr.random() if ob["hell"] < 1 else 1.0
                for li in tri.loops:
                    v = me.vertices[me.loops[li].vertex_index].co
                    n = me.loops[li].normal if tri.use_smooth else tri.normal
                    P.append((v.x, v.z, -v.y))
                    Nn.append((n.x, n.z, -n.y))
                    C.append(tuple((c * g) ** 2.2 for c in ob["farbe"]))
                    V.append(ob["aV"])
            ob.evaluated_get(dg).to_mesh_clear()
        f64 = lambda a: base64.b64encode(np.array(a, dtype=np.float32).ravel().tobytes()).decode()
        erg[name] = {"p": f64(P), "n": f64(Nn), "c": f64(C), "aV": f64(V), "dreiecke": len(P) // 3}
        print(name, len(P) // 3, "Dreiecke")
    with open(os.path.join(AUS, "teile.json"), "w") as fh:
        json.dump(erg, fh)


FORMEN = {"brocken": form_brocken, "platte": form_platte, "spule": form_spule, "chip": form_chip, "kolben": form_kolben, "fass": form_fass,
          "rad": form_rad, "stab": form_stab, "akku": form_akku, "figur": form_figur, "kiste": form_kiste}
ausgeben_formen()
