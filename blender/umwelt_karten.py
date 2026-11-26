"""Karten-Texturen für die Pflanzen: in Blender gebaut und von oben gerendert (mit Transparenz).
   nadel: Tannenzweig mit Seitenzweigen und einzelnen Nadeln (prozedural)
   laub:  Laubbüschel aus gescannten Blättern (Blatt-Atlas shrub_03, CC0 Poly Haven)
   bluete: Blüte mit weißen Blütenblättern und gelber Mitte (wird im Spiel je Instanz eingefärbt)
Ausgabe: blender/ausgabe/umwelt/<name>_farbe.jpg und <name>_alpha.jpg"""
import math
import os
import random
import sys

import bpy
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gemeinsam import leeren  # noqa: E402

HIER = os.path.dirname(os.path.abspath(__file__))
AUS = os.path.join(HIER, "ausgabe", "umwelt")
os.makedirs(AUS, exist_ok=True)
TEX = os.path.join(HIER, "texturen", "pflanzen")
R = random.Random(7)


def netz(name, verts, faces, farben=None, uvs=None):
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    me.update()
    if farben is not None:
        a = me.color_attributes.new("Farbe", "FLOAT_COLOR", "CORNER")
        for poly in me.polygons:
            for li in poly.loop_indices:
                a.data[li].color = (*farben[poly.index], 1)
    if uvs is not None:
        uv = me.uv_layers.new(name="UV")
        for poly in me.polygons:
            for k, li in enumerate(poly.loop_indices):
                uv.data[li].uv = uvs[poly.index][k]
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    for p in me.polygons:
        p.use_smooth = True
    return ob


def mat_farbe(name, rauh=0.55):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    a = nt.nodes.new("ShaderNodeVertexColor")
    a.layer_name = "Farbe"
    nt.links.new(a.outputs["Color"], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = rauh
    return m


def mat_blatt():
    m = bpy.data.materials.new("Blatt")
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    f = nt.nodes.new("ShaderNodeTexImage")
    f.image = bpy.data.images.load(os.path.join(TEX, "blatt_farbe.jpg"))
    a = nt.nodes.new("ShaderNodeTexImage")
    a.image = bpy.data.images.load(os.path.join(TEX, "blatt_alpha.jpg"))
    a.image.colorspace_settings.name = "Non-Color"
    # Leichte Farbunterschiede je Blatt über die Eckfarbe
    vc = nt.nodes.new("ShaderNodeVertexColor")
    vc.layer_name = "Farbe"
    mx = nt.nodes.new("ShaderNodeMix")
    mx.data_type = "RGBA"
    mx.blend_type = "MULTIPLY"
    mx.inputs["Factor"].default_value = 1.0
    nt.links.new(f.outputs["Color"], mx.inputs[6])
    nt.links.new(vc.outputs["Color"], mx.inputs[7])
    nt.links.new(mx.outputs[2], b.inputs["Base Color"])
    nt.links.new(a.outputs["Color"], b.inputs["Alpha"])
    b.inputs["Roughness"].default_value = 0.6
    return m


def rendern(pfad, breite, hoehe, ortho, mitte):
    s = bpy.context.scene
    s.render.engine = "CYCLES"
    s.cycles.samples = 48
    s.cycles.transparent_max_bounces = 128
    s.render.film_transparent = True
    s.render.resolution_x, s.render.resolution_y = breite, hoehe
    s.render.image_settings.file_format = "PNG"
    s.render.image_settings.color_mode = "RGBA"
    s.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("Licht")
    s.world = w
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs["Color"].default_value = (0.75, 0.78, 0.82, 1)
    w.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.9
    bpy.ops.object.light_add(type="SUN", rotation=(math.radians(25), math.radians(15), 0))
    bpy.context.object.data.energy = 2.2
    bpy.ops.object.camera_add(location=(mitte[0], mitte[1], 5), rotation=(0, 0, 0))
    cam = bpy.context.object
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = ortho
    s.camera = cam
    s.render.filepath = pfad
    bpy.ops.render.render(write_still=True)


def teilen(png, name):
    """RGBA-PNG -> Farbe (Ränder in die durchsichtigen Bereiche ausgedehnt, gegen dunkle Säume) + Alpha als JPG."""
    from PIL import Image, ImageFilter
    im = Image.open(png).convert("RGBA")
    a = np.asarray(im).astype(np.float32) / 255
    rgb, al = a[..., :3], a[..., 3:4]
    farbe = np.where(al > 0.02, rgb / np.maximum(al, 0.02), 0)  # vormultipliziertes Alpha aufheben
    gew = (al > 0.3).astype(np.float32)
    acc, w = farbe * gew, gew.copy()
    for _ in range(24):  # Farbe nach außen schmieren
        k = Image.fromarray((np.clip(acc / np.maximum(w, 1e-4), 0, 1) * 255).astype(np.uint8))
        k = np.asarray(k.filter(ImageFilter.BoxBlur(2))).astype(np.float32) / 255
        wm = np.asarray(Image.fromarray((w[..., 0] > 0).astype(np.uint8) * 255).filter(ImageFilter.MaxFilter(5)))[..., None] / 255
        neu = (wm > 0) & (w == 0)
        acc = np.where(neu, k, acc)
        w = np.where(neu, 1.0, w)
    voll = np.where(w > 0, np.clip(acc / np.maximum(w, 1e-4), 0, 1), farbe.mean((0, 1)))
    Image.fromarray((voll * 255).astype(np.uint8)).save(os.path.join(AUS, name + "_farbe.jpg"), quality=90)
    Image.fromarray((al[..., 0] * 255).astype(np.uint8)).save(os.path.join(AUS, name + "_alpha.jpg"), quality=92)


# ---------- Tannenzweig ----------
def nadelzweig():
    leeren()
    V, Fc, Col = [], [], []

    def nadel(p, d, l, r=0.0045):
        # Dreikantige Nadel: Basis-Dreieck senkrecht zu d, Spitze in Richtung d
        d = np.array(d) / np.linalg.norm(d)
        a = np.cross(d, [0, 0, 1])
        if np.linalg.norm(a) < 0.1:
            a = np.cross(d, [0, 1, 0])
        a /= np.linalg.norm(a)
        b = np.cross(d, a)
        i = len(V)
        for k in range(3):
            q = 2 * math.pi * k / 3
            V.append(tuple(np.array(p) + (a * math.cos(q) + b * math.sin(q)) * r))
        V.append(tuple(np.array(p) + d * l))
        g = R.uniform(0.75, 1.15)
        c = (0.05 * g, 0.16 * g, 0.06 * g) if R.random() > 0.15 else (0.10 * g, 0.22 * g, 0.07 * g)
        for f in ((i, i + 1, i + 3), (i + 1, i + 2, i + 3), (i + 2, i, i + 3)):
            Fc.append(f)
            Col.append(c)

    def ast(p0, richtung, laenge, dichte, tiefe):
        richtung = np.array(richtung) / np.linalg.norm(richtung)
        schritte = int(laenge / 0.012)
        for s in range(schritte):
            t = s / schritte
            p = np.array(p0) + richtung * laenge * t
            # Nadeln rundum, nach vorn geneigt, zur Spitze kürzer
            for _ in range(dichte):
                q = R.uniform(0, 2 * math.pi)
                seit = np.array([-richtung[1], richtung[0], 0])
                d = richtung * 0.55 + seit * math.cos(q) + np.array([0, 0, 1]) * math.sin(q) * 0.6
                nadel(tuple(p), d, R.uniform(0.035, 0.05) * (1 - 0.35 * t))
            if tiefe and s % 7 == 3 and t < 0.85:
                for sg in (-1, 1):
                    seit = np.array([-richtung[1], richtung[0], 0]) * sg
                    ast(tuple(p), richtung * 0.6 + seit, laenge * (1 - t) * 0.42, max(2, dichte - 1), tiefe - 1)

    ast((0.02, 0, 0), (1, 0, 0), 0.94, 6, 1)
    ob = netz("Zweig", V, Fc, Col)
    ob.data.materials.append(mat_farbe("Nadeln"))
    # Holziger Mittelstrang
    bpy.ops.mesh.primitive_cylinder_add(vertices=6, radius=0.007, depth=0.94, location=(0.49, 0, 0), rotation=(0, math.pi / 2, 0))
    st = bpy.context.object
    m = bpy.data.materials.new("Holz")
    m.use_nodes = True
    m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.12, 0.07, 0.04, 1)
    st.data.materials.append(m)
    p = os.path.join(AUS, "nadel.png")
    rendern(p, 1024, 512, 1.0, (0.5, 0))
    teilen(p, "nadel")
    print("nadel", len(Fc), "Dreiecke im Zweig")


# ---------- Laubbüschel ----------
BLAETTER = [(0.031, 0.312, 0.312, 0.648), (0.479, 0.605, 0.750, 0.932), (0.055, 0.041, 0.264, 0.297),
            (0.318, 0.121, 0.510, 0.350), (0.051, 0.676, 0.242, 0.902), (0.422, 0.381, 0.590, 0.592)]


def laubbuesche(name, n, radius, gross):
    leeren()
    V, Fc, Col, UV = [], [], [], []
    for _ in range(n):
        u0, y0, u1, y1 = R.choice(BLAETTER)
        w, h = (u1 - u0), (y1 - y0)
        s = gross * R.uniform(0.75, 1.2)
        bw, bh = s * w / max(w, h), s * h / max(w, h)
        r = radius * math.sqrt(R.random())
        a = R.uniform(0, 2 * math.pi)
        rot = a + R.uniform(-0.6, 0.6) if r > radius * 0.35 else R.uniform(0, 2 * math.pi)  # Blattspitze grob nach außen
        # Blattmitte (nicht der Stiel) liegt auf dem Zufallspunkt
        cx, cy = r * math.cos(a) - math.cos(rot) * bh * 0.5, r * math.sin(a) - math.sin(rot) * bh * 0.5
        z = R.uniform(0, 0.3) + (radius - r) * 0.4
        neig = R.uniform(0.1, 0.7)
        ecken = []
        for ex, ey in ((-0.5, 0), (0.5, 0), (0.5, 1), (-0.5, 1)):
            lx, ly = ex * bw, ey * bh
            lz = ly * math.sin(neig) * 0.5
            ly *= math.cos(neig * 0.5)
            x = cx + lx * math.cos(rot - math.pi / 2) - ly * math.sin(rot - math.pi / 2)
            y = cy + lx * math.sin(rot - math.pi / 2) + ly * math.cos(rot - math.pi / 2)
            ecken.append((x, y, z + lz))
        i = len(V)
        V += ecken
        Fc.append((i, i + 1, i + 2, i + 3))
        g = R.uniform(0.7, 1.1)
        Col.append((g * R.uniform(0.85, 1.0), g, g * R.uniform(0.6, 0.85)))
        # Bild-Koordinaten (y von oben) -> UV (v von unten); Stiel unten im Bild
        UV.append([(u0, 1 - y1), (u1, 1 - y1), (u1, 1 - y0), (u0, 1 - y0)])
    ob = netz("Laub", V, Fc, Col, UV)
    ob.data.materials.append(mat_blatt())
    p = os.path.join(AUS, name + ".png")
    rendern(p, 1024, 1024, radius * 2 + gross * 1.2, (0, 0))
    teilen(p, name)
    print(name, n, "Blätter")


# ---------- Blüte ----------
def bluete():
    leeren()
    V, Fc, Col = [], [], []
    n = 12
    for k in range(n):
        a = 2 * math.pi * k / n
        i = len(V)
        c, s = math.cos(a), math.sin(a)
        for r, w in ((0.08, 0.035), (0.42, 0.07), (0.46, 0.0)):
            V.append((c * r - s * w, s * r + c * w, 0.0))
            if w:
                V.append((c * r + s * w, s * r - c * w, 0.0))
        Fc.append((i, i + 1, i + 3, i + 2))
        Fc.append((i + 2, i + 3, i + 4))
        Col += [(0.92, 0.92, 0.9)] * 2
    i = len(V)
    for k in range(16):
        a = 2 * math.pi * k / 16
        V.append((math.cos(a) * 0.12, math.sin(a) * 0.12, 0.02))
    V.append((0, 0, 0.05))
    for k in range(16):
        Fc.append((i + k, i + (k + 1) % 16, i + 16))
        Col.append((0.95, 0.72, 0.12))
    ob = netz("Bluete", V, Fc, Col)
    ob.data.materials.append(mat_farbe("Bluete", 0.5))
    p = os.path.join(AUS, "bluete.png")
    rendern(p, 256, 256, 1.0, (0, 0))
    teilen(p, "bluete")


nadelzweig()
laubbuesche("laub", 95, 0.4, 0.2)
bluete()
