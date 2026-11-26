"""Arbeiter: Spielfigur mit Sicherheitsschuhen, Arbeitshose, Hemd, Warnweste mit Reflexstreifen, Handschuhen, Gesicht und Schutzhelm.
Maßstab wie die bisherige Figur (0,47 hoch; das Spiel skaliert sie). Blick nach +X.
Je Teil: Farbe, aT (0 fest, 1/2 Beine mit Drehpunkt in Hüfthöhe 0,20, 3/4 Arme mit Drehpunkt in Schulterhöhe 0,345)
und aV (1 = wird je Instanz eingefärbt: die Weste zeigt die Aufgabe des Arbeiters).
Ausgabe: blender/ausgabe/figuren/arbeiter.json (Spiel-Koordinaten, Y oben)."""
import base64
import json
import math
import os
import sys

import bpy
import bmesh
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gemeinsam import leeren  # noqa: E402

AUS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "ausgabe", "figuren")
os.makedirs(AUS, exist_ok=True)
leeren()
TEILE = []

HOSE, HEMD, HAUT, SCHUH, HANDSCHUH, HELM, REFLEX, GURT, WESTE = (
    (0.17, 0.2, 0.27), (0.23, 0.36, 0.55), (0.85, 0.64, 0.5), (0.12, 0.1, 0.09), (0.3, 0.28, 0.24),
    (0.95, 0.7, 0.16), (0.82, 0.85, 0.86), (0.1, 0.1, 0.1), (1.0, 1.0, 1.0))


def teil(ob, farbe, aT=0, aV=0, glatt=True):
    ob["farbe"], ob["aT"], ob["aV"] = farbe, aT, aV
    for p in ob.data.polygons:
        p.use_smooth = glatt
    TEILE.append(ob)
    return ob


def kugel(r, ort, skala=(1, 1, 1), seg=12, ringe=8):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=seg, ring_count=ringe, radius=r, location=ort)
    o = bpy.context.object
    o.scale = skala
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return o


def zyl(r0, r1, a, b, seg=10, skala_y=1.0):
    """Kegelstumpf von Punkt a nach b (Blender-Koordinaten)."""
    a, b = np.array(a, float), np.array(b, float)
    d = b - a
    L = float(np.linalg.norm(d))
    bpy.ops.mesh.primitive_cone_add(vertices=seg, radius1=r0, radius2=r1, depth=L, location=tuple((a + b) / 2))
    o = bpy.context.object
    o.scale = (1, skala_y, 1)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    z = np.array([0, 0, 1.0])
    ach = np.cross(z, d / L)
    if np.linalg.norm(ach) > 1e-6:
        w = math.acos(max(-1, min(1, float(np.dot(z, d / L)))))
        o.rotation_mode = "AXIS_ANGLE"
        o.rotation_axis_angle = (w, *(ach / np.linalg.norm(ach)))
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
    return o


def kasten(gr, ort, fase=0.004):
    bpy.ops.mesh.primitive_cube_add(size=1, location=ort)
    o = bpy.context.object
    o.scale = gr
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if fase:
        m = o.modifiers.new("f", "BEVEL")
        m.width = fase
        m.segments = 2
        bpy.ops.object.modifier_apply(modifier=m.name)
    return o


# ---------- Beine (Blender y = −Spiel z: Spiel z −0,032 → y +0,032 → aT 1) ----------
for y, t in ((0.032, 1), (-0.032, 2)):
    teil(zyl(0.026, 0.021, (0, y, 0.2), (0.003, y, 0.11)), HOSE, t)  # Oberschenkel
    teil(zyl(0.021, 0.018, (0.003, y, 0.112), (0, y, 0.035)), HOSE, t)  # Unterschenkel
    teil(kugel(0.0215, (0.003, y, 0.112), seg=10, ringe=6), HOSE, t)  # Knie
    s = kasten((0.07, 0.034, 0.03), (0.013, y, 0.018), 0.008)  # Sicherheitsschuh
    teil(s, SCHUH, t)
    teil(kasten((0.072, 0.036, 0.008), (0.013, y, 0.004), 0.0), (0.05, 0.05, 0.05), t)  # Sohle
# ---------- Rumpf ----------
teil(zyl(0.05, 0.047, (0, 0, 0.19), (0, 0, 0.215), seg=14, skala_y=1.25), HOSE)  # Hüfte
teil(zyl(0.049, 0.049, (0, 0, 0.2), (0, 0, 0.212), seg=14, skala_y=1.27), GURT)  # Gürtel
teil(kasten((0.012, 0.014, 0.012), (0.045, 0, 0.206), 0.0), REFLEX)  # Schnalle
teil(zyl(0.046, 0.054, (0, 0, 0.212), (0, 0, 0.335), seg=14, skala_y=1.22), HEMD)  # Oberkörper (Hemd)
teil(zyl(0.0505, 0.057, (0, 0, 0.22), (0, 0, 0.33), seg=14, skala_y=1.24), WESTE, aV=1)  # Weste
for z in (0.245, 0.285):  # Reflexstreifen quer
    teil(zyl(0.0525, 0.0535 + (z - 0.245) * 0.06, (0, 0, z), (0, 0, z + 0.012), seg=14, skala_y=1.245), REFLEX)
for y in (0.032, -0.032):  # Reflexstreifen über die Schultern
    teil(kasten((0.115, 0.012, 0.012), (0, y, 0.334), 0.0), REFLEX)
teil(kugel(0.056, (0, 0, 0.335), (1, 1.2, 0.42), seg=14, ringe=6), HEMD)  # Schultern
# ---------- Arme (Spiel z −0,078 → aT 3) ----------
for y, t in ((0.078, 3), (-0.078, 4)):
    teil(kugel(0.021, (0, y, 0.338), seg=10, ringe=6), HEMD, t)
    teil(zyl(0.019, 0.016, (0, y, 0.338), (0.004, y * 1.02, 0.27)), HEMD, t)  # Oberarm
    teil(zyl(0.016, 0.014, (0.004, y * 1.02, 0.272), (0.01, y, 0.215)), HAUT, t)  # Unterarm
    teil(zyl(0.0172, 0.0172, (0.004, y * 1.02, 0.282), (0.004, y * 1.02, 0.268)), HEMD, t)  # Ärmelsaum
    teil(kugel(0.0165, (0.011, y, 0.2), (1.1, 0.8, 1.35), seg=10, ringe=6), HANDSCHUH, t)  # Handschuh
# ---------- Kopf ----------
teil(zyl(0.017, 0.019, (0, 0, 0.345), (0, 0, 0.378)), HAUT)  # Hals
kopf = kugel(0.041, (0.003, 0, 0.412), (0.98, 0.9, 1.06), seg=16, ringe=10)
teil(kopf, HAUT)
teil(kugel(0.008, (0.043, 0, 0.405), (1.0, 0.8, 1.3), seg=8, ringe=5), HAUT)  # Nase
for y in (0.037, -0.037):
    teil(kugel(0.009, (0.0, y, 0.41), (0.6, 0.5, 1.0), seg=8, ringe=5), HAUT)  # Ohren
    teil(kugel(0.0055, (0.036, y * 0.42, 0.418), seg=8, ringe=5), (0.06, 0.05, 0.05))  # Augen
    teil(kasten((0.006, 0.014, 0.003), (0.038, y * 0.42, 0.428), 0.0), (0.25, 0.17, 0.1))  # Augenbrauen
teil(kasten((0.004, 0.02, 0.003), (0.04, 0, 0.388), 0.0), (0.5, 0.25, 0.22))  # Mund
# ---------- Helm ----------
h = kugel(0.047, (0, 0, 0.42), (1.0, 0.95, 0.95), seg=18, ringe=10)
bm = bmesh.new()
bm.from_mesh(h.data)
bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < -0.001], context="VERTS")
bm.to_mesh(h.data)
bm.free()
teil(h, HELM)
teil(zyl(0.06, 0.058, (0.006, 0, 0.418), (0.006, 0, 0.424), seg=18, skala_y=0.92), HELM)  # Krempe
teil(kasten((0.03, 0.008, 0.012), (0.04, 0, 0.462), 0.004), HELM)  # Kamm vorn
teil(kasten((0.07, 0.01, 0.006), (0.0, 0, 0.468), 0.003), HELM)  # Kamm oben


# ---------- Ausgabe ----------
def ausgeben():
    P, Nn, C, A, V, I = [], [], [], [], [], []
    dg = bpy.context.evaluated_depsgraph_get()
    for ob in TEILE:
        me = ob.evaluated_get(dg).to_mesh()
        me.transform(ob.matrix_world)
        me.calc_loop_triangles()
        b = len(P)
        for tri in me.loop_triangles:
            for li in tri.loops:
                v = me.vertices[me.loops[li].vertex_index].co
                n = me.loops[li].normal if tri.use_smooth else tri.normal
                P.append((v.x, v.z, -v.y))
                Nn.append((n.x, n.z, -n.y))
                C.append(tuple(ob["farbe"]))
                A.append(ob["aT"])
                V.append(ob["aV"])
                I.append(len(P) - 1)
        ob.evaluated_get(dg).to_mesh_clear()
    f = lambda a, t: base64.b64encode(np.array(a, dtype=t).ravel().tobytes()).decode()
    # Farben im Spiel sind linear: sRGB-Werte umrechnen
    lin = [tuple(c ** 2.2 for c in x) for x in C]
    with open(os.path.join(AUS, "arbeiter.json"), "w") as fh:
        json.dump({"p": f(P, np.float32), "n": f(Nn, np.float32), "c": f(lin, np.float32), "aT": f(A, np.float32), "aV": f(V, np.float32), "dreiecke": len(P) // 3}, fh)
    print("arbeiter", len(P) // 3, "Dreiecke")


ausgeben()
