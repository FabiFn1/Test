"""Kreuzung, Gleis und Rohrleitungsteile (Maße wie die bisherigen Spielmodelle).
   kreuzung      – Bandkreuzung: flaches Band quer (Spiel-Z), Brückenband in Laufrichtung (+X) mit Bogen bis 0,78 über Grund,
                   Brückenrahmen mit Stützen; Gurte im Spielmaterial 'BandStill'
   gleis         – Gleisstück 1 Feld (das Spiel setzt es halbiert): Schotterbett, Betonschwellen, Schienen mit Klemmen
   rohr_halb     – halbes Rohrstück entlang +X (0 … 0,5), Radius 0,13, mit Schweißnaht
   rohr_knoten   – Rohrknoten (Kugel r 0,14) mit Schweißnähten
   rohr_flansch  – Flansch bei x = 0,47 (Radius 0,17) mit Schrauben
   rohr_stuetze  – Rohrstütze (0,2 hoch) mit Rohrschelle"""
import math
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gemeinsam import *  # noqa: E402,F403
from baender import streifen  # noqa: E402



def bogen_gurt(name, n=16, breite=0.6, hoehe=0.44, z0=0.344):
    """Gurt entlang X mit Bogen: z = z0 + hoehe · sin(π t)."""
    V, F, UV = [], [], []
    for i in range(n + 1):
        t = i / n
        x, z = -0.5 + t, z0 + hoehe * math.sin(math.pi * t)
        V += [(x, -breite / 2, z), (x, breite / 2, z)]
    for i in range(n):
        a = 2 * i
        F.append((a, a + 2, a + 3, a + 1))
        UV.append([(i / n, 0), ((i + 1) / n, 0), ((i + 1) / n, 1), (i / n, 1)])
    me = bpy.data.meshes.new(name)
    me.from_pydata(V, [], F)
    uv = me.uv_layers.new(name="UV")
    for p in me.polygons:
        for k, li in enumerate(p.loop_indices):
            uv.data[li].uv = UV[p.index][k]
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    ob.data.materials.append(lack("GurtV", (0.06, 0.06, 0.065), 0.8, 0.0, False))
    return ob


def kreuzung():
    leeren()
    S = Satz()
    gurt_q = streifen("GurtQuer", "s", 1, -0.33, 0.33, 0.344)
    gurt_q.rotation_euler = (0, 0, math.pi / 2)
    gurt_b = bogen_gurt("GurtBruecke")
    T = [quader("Sockel", S.beton, (0.96, 0.96, 0.04), (0, 0, 0.02), 0.01)]
    # Rahmen des Querbands
    for x in (-0.37, 0.37):
        T.append(quader("Wange", S.gelb, (0.035, 1.0, 0.16), (x, 0, 0.31), 0.004))
    T.append(quader("Unterbau", S.stahl_d, (0.7, 0.98, 0.04), (0, 0, 0.26), 0.004))
    # Brücke: Wangen folgen dem Bogen in Abschnitten
    n = 8
    for i in range(n):
        t0, t1 = i / n, (i + 1) / n
        for y in (-0.33, 0.33):
            a = (-0.5 + t0, y, 0.344 + 0.44 * math.sin(math.pi * t0) + 0.02)
            b = (-0.5 + t1, y, 0.344 + 0.44 * math.sin(math.pi * t1) + 0.02)
            T.append(zwischen("Brueckenwange", S.gelb, a, b, 0.03, ecken=4))
    for x in (-0.3, 0.3):
        for y in (-0.36, 0.36):
            z = 0.344 + 0.44 * math.sin(math.pi * (x + 0.5)) - 0.03
            T.append(quader("Bruecken stuetze", S.stahl_d, (0.035, 0.035, z - 0.04), (x, y, 0.04 + (z - 0.04) / 2), 0.004))
        T.append(quader("Joch", S.stahl_d, (0.04, 0.76, 0.035), (x, 0, 0.344 + 0.44 * math.sin(math.pi * (x + 0.5)) - 0.03), 0.004))
    ausgeben("kreuzung", T, groesse=512, spielteile=[([gurt_q, gurt_b], "BandStill")])


def gleis():
    leeren()
    S = Satz()
    schotter = foto("Schotter", "geroell", skala=1.2, relief=1.0, schmutz=0.3)
    T = [quader("Bett", schotter, (1.0, 0.62, 0.06), (0, 0, 0.05), 0.0),
         quader("Boeschung", schotter, (1.0, 0.7, 0.03), (0, 0, 0.015), 0.0)]
    for x in (-0.375, -0.125, 0.125, 0.375):
        T.append(quader("Schwelle", S.beton_h, (0.09, 0.56, 0.035), (x, 0, 0.095), 0.006))
        for y in (-0.15, 0.15):
            for d in (-0.025, 0.025):
                T.append(quader("Klemme", S.stahl_d, (0.02, 0.015, 0.012), (x, y + d, 0.118), 0.0))
    for y in (-0.15, 0.15):
        T.append(quader("Schienenfuss", S.stahl, (1.0, 0.04, 0.01), (0, y, 0.117), 0.0))
        T.append(quader("Schienensteg", S.stahl, (1.0, 0.012, 0.025), (0, y, 0.134), 0.0))
        T.append(quader("Schienenkopf", S.stahl, (1.0, 0.026, 0.014), (0, y, 0.152), 0.0))
    ausgeben("gleis", T, groesse=512)


def rohr_halb():
    leeren()
    S = Satz()
    T = [zylinder("Rohr", S.stahl, 0.13, 0.5, (0.25, 0, 0), ecken=20, fase=0.0, drehung=(0, math.pi / 2, 0), kappe=False),
         zylinder("Naht", S.stahl_d, 0.133, 0.012, (0.02, 0, 0), ecken=20, fase=0.0, drehung=(0, math.pi / 2, 0), kappe=False),
         quader("Schild", S.gelb, (0.12, 0.004, 0.04), (0.3, -0.132, 0.03), 0.0)]
    ausgeben("rohr_halb", T, groesse=256)


def rohr_knoten():
    leeren()
    S = Satz()
    bpy.ops.mesh.primitive_uv_sphere_add(segments=14, ring_count=8, radius=0.14)
    k = bpy.context.object
    from gemeinsam import _fertig
    T = [_fertig(k, S.stahl, 0)]
    for rot in ((0, math.pi / 2, 0), (math.pi / 2, 0, 0)):
        T.append(zylinder("Naht", S.stahl_d, 0.135, 0.01, (0, 0, 0), ecken=14, fase=0.0, drehung=rot, kappe=False))
    ausgeben("rohr_knoten", T, groesse=256)


def rohr_flansch():
    leeren()
    S = Satz()
    T = [zylinder("Flansch", S.stahl_d, 0.17, 0.05, (0.47, 0, 0), ecken=16, fase=0.0, drehung=(0, math.pi / 2, 0))]
    for i in range(6):
        a = i / 6 * math.tau
        T.append(zylinder("Schraube", S.stahl, 0.014, 0.07, (0.47, 0.145 * math.cos(a), 0.145 * math.sin(a)), ecken=6, fase=0.0, drehung=(0, math.pi / 2, 0)))
    ausgeben("rohr_flansch", T, groesse=256)


def rohr_stuetze():
    leeren()
    S = Satz()
    T = [quader("Stiel", S.gelb, (0.06, 0.06, 0.2), (0, 0, 0), 0.0),
         quader("Fuss", S.stahl_d, (0.14, 0.14, 0.015), (0, 0, -0.095), 0.0),
         quader("Sattel", S.stahl_d, (0.08, 0.2, 0.02), (0, 0, 0.1), 0.0),
         ring("Schelle", S.stahl, 0.135, 0.012, (0, 0, 0.2), ecken=12)]
    T[-1].rotation_euler = (0, math.pi / 2, 0)
    ausgeben("rohr_stuetze", T, groesse=256)


for n in sys.argv[1:] or ["kreuzung", "gleis", "rohr_halb", "rohr_knoten", "rohr_flansch", "rohr_stuetze"]:
    globals()[n]()
