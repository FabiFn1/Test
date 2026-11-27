"""Förderbänder (1 x 1): gerade (band_s), Kurve links (band_l), Kurve rechts (band_r), hoch (band_u), runter (band_d).
Laufrichtung +X (Blender), wie im Spiel. Maße wie bisher, damit die Teile auf dem Band liegen bleiben:
Gurtoberkante 0,344, Gurtbreite 0,704, Seitenwangen bis 0,40.
– Gurt: Spielmaterial 'Band' (läuft über die Texturverschiebung), U entlang der Laufrichtung
– Seitenwangen: Spielmaterial 'Rahmen' (je Bandstufe eingefärbt: gelb, rot, blau)
– Tragrollen, Untergurt, Querträger, Stützen, Fußplatten, Schrauben: gebacken
Kurven: Mittelpunkt an der Ecke (+0,5 | ±0,5) im Spiel, Radius 0,5; Einlauf von der Seite, Auslauf nach +X.
Schrägen: Höhe 0 → 1 mit weichem Übergang (wie die Teile in der Simulation)."""
import math
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gemeinsam import *  # noqa: E402,F403
from gemeinsam import _fertig  # noqa: E402

GURT = 0.344
BREITE = 0.704
WANGE = 0.385  # halber Abstand der Seitenwangen


def weich(u):
    return u * u * (3 - 2 * u)


def pfad(art, t):
    """Mittellinie: (x, y, z) in Blender und Richtung (dx, dy) in der Ebene."""
    if art in ("s", "u", "d"):
        z = 0.0 if art == "s" else (weich(t) if art == "u" else 1 - weich(t))
        return (-0.5 + t, 0.0, z), (1.0, 0.0)
    cv = 1 if art == "l" else -1  # Spiel: Kurve um (0,5 | cv·0,5); Blender y = −Spiel z
    f = t * math.pi / 2
    gx, gz = 0.5 - 0.5 * math.cos(f), cv * (0.5 - 0.5 * math.sin(f))
    tx, tz = 0.5 * math.sin(f), -cv * 0.5 * math.cos(f)
    l = math.hypot(tx, tz)
    return (gx, -gz, 0.0), (tx / l, -tz / l)


def streifen(name, art, n, quer0, quer1, hoehe0, hoehe1=None, u_skala=1.0, mat=None):
    """Fläche entlang des Pfads zwischen zwei Querabständen (links positiv) und Höhen (relativ zur Pfadhöhe)."""
    hoehe1 = hoehe0 if hoehe1 is None else hoehe1
    V, F, UV = [], [], []
    for i in range(n + 1):
        t = i / n
        (x, y, z), (dx, dy) = pfad(art, t)
        nx, ny = -dy, dx
        V.append((x + nx * quer0, y + ny * quer0, z + hoehe0))
        V.append((x + nx * quer1, y + ny * quer1, z + hoehe1))
    for i in range(n):
        a = 2 * i
        F.append((a, a + 2, a + 3, a + 1))
        UV.append([(i / n * u_skala, 0), ((i + 1) / n * u_skala, 0), ((i + 1) / n * u_skala, 1), (i / n * u_skala, 1)])
    me = bpy.data.meshes.new(name)
    me.from_pydata(V, [], F)
    uv = me.uv_layers.new(name="UV")
    for p in me.polygons:
        for k, li in enumerate(p.loop_indices):
            uv.data[li].uv = UV[p.index][k]
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    if mat:
        ob.data.materials.append(mat)
    return ob


def an_pfad(art, t, quer, hoehe):
    (x, y, z), (dx, dy) = pfad(art, t)
    return (x - dy * quer, y + dx * quer, z + hoehe), math.atan2(dy, dx), z


def band(art):
    leeren()
    S = Satz()
    n = 1 if art in ("s",) else 8
    gurt_mat = lack("GurtVorschau", (0.06, 0.06, 0.065), 0.8, 0.0, False)
    wange_mat = lack("WangeVorschau", (0.78, 0.55, 0.06))
    # Gurt (Spielmaterial 'Band')
    gurt = [streifen("Gurt", art, n, -BREITE / 2, BREITE / 2, GURT, mat=gurt_mat)]
    # Seitenwangen als C-Profil: außen, oben, innen (Spielmaterial 'Rahmen')
    wangen = []
    for sg in (-1, 1):
        a, b = sg * WANGE, sg * (WANGE + 0.035)
        wangen.append(streifen("WangeAussen", art, n, b, b, 0.224, 0.40, mat=wange_mat))
        wangen.append(streifen("WangeOben", art, n, a, b, 0.40, mat=wange_mat))
        wangen.append(streifen("WangeInnen", art, n, a, a, 0.40, 0.33, mat=wange_mat))
        wangen.append(streifen("WangeUnten", art, n, a, b, 0.224, mat=wange_mat))
    teile = []
    # Untergurt und Bodenblech (gebacken)
    teile.append(streifen("Untergurt", art, n, -BREITE / 2 + 0.03, BREITE / 2 - 0.03, 0.262, mat=S.stahl_d))
    # Tragrollen quer unter dem Gurt
    rollen = 3 if art in ("s", "l", "r") else 0  # bei Schrägen würden die Rollen durch den geneigten Gurt ragen
    for k in range(rollen):
        t = (k + 0.5) / rollen
        (x, y, z), w, _ = an_pfad(art, t, 0, 0.312)
        teile.append(zylinder("Tragrolle", S.stahl, 0.03, BREITE + 0.02, (x, y, z), ecken=6, fase=0.0, drehung=(math.pi / 2, 0, w)))
    # Stützen: ein Bock je Feld (Mitte), bei Schrägen je nach Höhe länger
    for t in ((0.5,) if art in ("s", "l", "r") else (0.25, 0.75)):
        (x, y, z), w, hz = an_pfad(art, t, 0, 0)
        teile.append(quader("Quertraeger", S.grau, (0.05, 2 * WANGE + 0.06, 0.04), (x, y, hz + 0.205), 0.004, drehung=(0, 0, w)))
        for sg in (-1, 1):
            (px, py, _), _, _ = an_pfad(art, t, sg * (WANGE - 0.02), 0)
            teile.append(quader("Stuetze", S.grau, (0.04, 0.04, hz + 0.19), (px, py, (hz + 0.19) / 2 + 0.02), 0.004, drehung=(0, 0, w)))
            teile.append(quader("Fussplatte", S.stahl_d, (0.1, 0.08, 0.012), (px, py, 0.026), 0.0, drehung=(0, 0, w)))
        # Diagonale bei hohen Stützen
        if hz > 0.3:
            (ax, ay, _), _, _ = an_pfad(art, t, -(WANGE - 0.02), 0)
            (bx, by, _), _, _ = an_pfad(art, t, WANGE - 0.02, 0)
            teile.append(zwischen("Diagonale", S.grau, (ax, ay, 0.06), (bx, by, hz + 0.18), 0.012, ecken=4))
    # Kleiner Betonsockel unter jeder Stütze
    for t in ((0.5,) if art in ("s", "l", "r") else (0.25, 0.75)):
        (x, y, _), w, _ = an_pfad(art, t, 0, 0)
        teile.append(quader("Sockel", S.beton, (0.14, 2 * WANGE + 0.12, 0.02), (x, y, 0.01), 0.004, drehung=(0, 0, w)))
    name = {"s": "band_s", "l": "band_l", "r": "band_r", "u": "band_u", "d": "band_d"}[art]
    ausgeben(name, teile, groesse=512, spielteile=[(gurt, "Band"), (wangen, "Rahmen")])
    vorschau(None, os.path.join(AUS, name + "_vorschau.png"), abstand=2.4, hoehe=1.5, z_mitte=0.3)


if __name__ == "__main__":
    for a in sys.argv[1:] or ["s", "l", "r", "u", "d"]:
        band(a)
