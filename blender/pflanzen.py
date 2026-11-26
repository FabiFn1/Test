"""Pflanzen als Karten-Geometrie (Spiel-Koordinaten, Y oben), Texturen aus umwelt_karten.py.
   nadel  – Tannenkrone aus hängenden Zweigkarten in Etagen (Bezug: Teilmitte 3,4 über dem Boden, wie im Spiel)
   stamm  – Tannenstamm mit Rinde (Bezug: 0,8 über dem Boden)
   laubK  – Laubkrone aus Blattbüscheln um mehrere Kugeln (Bezug: Boden)
   laubS  – Laubbaum-Stamm mit Hauptästen (Bezug: Boden)
   busch  – Busch aus Blattbüscheln (Bezug: Boden)
   blume  – Blütenkopf (Bezug: Kopfmitte)
Normalen der Laub- und Nadelkarten zeigen überwiegend vom Kronenmittelpunkt weg: weiches, rundes Licht wie bei echten Kronen.
Ausgabe: blender/ausgabe/umwelt/pflanzen.json"""
import base64
import json
import math
import os
import random

import numpy as np

AUS = os.path.join(os.path.dirname(os.path.abspath(__file__)), "ausgabe", "umwelt")
R = random.Random(11)


class Netz:
    def __init__(self):
        self.p, self.n, self.u, self.i = [], [], [], []

    def quad(self, ecken, uvs, normalen):
        b = len(self.p)
        self.p += [tuple(e) for e in ecken]
        self.u += uvs
        self.n += [tuple(v / np.linalg.norm(v)) for v in normalen]
        self.i += [b, b + 1, b + 2, b, b + 2, b + 3]

    def daten(self):
        f = lambda a, t: base64.b64encode(np.array(a, dtype=t).ravel().tobytes()).decode()
        return {"p": f(self.p, np.float32), "n": f(self.n, np.float32), "u": f(self.u, np.float32), "i": f(self.i, np.uint16),
                "dreiecke": len(self.i) // 3}


def v(*a):
    return np.array(a, dtype=float)


def karte(netz, mitte, achse_u, achse_v, uv0=(0, 0), uv1=(1, 1), normal_mitte=None, weich=0.6):
    """Rechteckige Karte: mitte ± achse_u/2 ± achse_v/2. Normalen: Mischung aus Kartennormale und Richtung vom Mittelpunkt."""
    ecken = [mitte - achse_u / 2 - achse_v / 2, mitte + achse_u / 2 - achse_v / 2, mitte + achse_u / 2 + achse_v / 2, mitte - achse_u / 2 + achse_v / 2]
    kn = np.cross(achse_u, achse_v)
    kn = kn / (np.linalg.norm(kn) + 1e-9)
    if kn[1] < 0:
        kn = -kn
    nor = []
    for e in ecken:
        r = e - normal_mitte if normal_mitte is not None else kn
        r = r / (np.linalg.norm(r) + 1e-9)
        nor.append(kn * (1 - weich) + r * weich + v(0, 0.25, 0))
    uvs = [(uv0[0], uv0[1]), (uv1[0], uv0[1]), (uv1[0], uv1[1]), (uv0[0], uv1[1])]
    netz.quad(ecken, uvs, nor)


def drehung_y(a):
    return np.array([[math.cos(a), 0, math.sin(a)], [0, 1, 0], [-math.sin(a), 0, math.cos(a)]])


# ---------- Tanne ----------
def tanne():
    n = Netz()
    BEZUG = 3.4
    etagen = 11
    for L in range(etagen):
        t = L / (etagen - 1)
        y = 0.85 + t * 5.9
        r = 2.0 * (1 - t) ** 0.95 + 0.22
        anz = 7 if t < 0.6 else 5 if t < 0.85 else 4
        for k in range(anz):
            a = (k + R.uniform(-0.2, 0.2)) / anz * 2 * math.pi + L * 0.77
            d = v(math.cos(a), 0, math.sin(a))
            quer = v(-d[2], 0, d[0])
            laenge = r * R.uniform(0.88, 1.08)
            haengen = laenge * R.uniform(0.18, 0.3)
            # Zweig vom Stamm nach außen, Spitze hängt: Karte leicht geneigt, um die eigene Achse etwas gedreht
            achse_u = d * laenge - v(0, haengen, 0)
            roll = R.uniform(-0.35, 0.35)
            achse_v = (quer * math.cos(roll) + v(0, 1, 0) * math.sin(roll)) * laenge * 0.5
            mitte = v(0, y - BEZUG, 0) + d * 0.05 + achse_u / 2
            karte(n, mitte, achse_u, achse_v, normal_mitte=v(0, y - BEZUG - 0.6, 0), weich=0.55)
    # Spitze: zwei gekreuzte, aufrechte Karten
    for a in (0, math.pi / 2):
        d = v(math.cos(a), 0, math.sin(a))
        karte(n, v(0, 7.05 - BEZUG, 0), v(0, 1.0, 0), d * 0.5, normal_mitte=v(0, 6.3 - BEZUG, 0), weich=0.7)
    return n


def stamm(r0, r1, h, y0, seiten=7, ast=None):
    n = Netz()
    ringe = 6
    for j in range(ringe):
        for k in range(seiten):
            pts, uvs, nor = [], [], []
            for dj, dk in ((0, 0), (0, 1), (1, 1), (1, 0)):
                t = (j + dj) / ringe
                a = (k + dk) / seiten * 2 * math.pi
                r = r0 + (r1 - r0) * t
                pts.append(v(math.cos(a) * r, y0 + t * h, math.sin(a) * r))
                uvs.append(((k + dk) / seiten * 2, t * h / 1.2))
                nor.append(v(math.cos(a), 0.15, math.sin(a)))
            n.quad(pts, uvs, nor)
    return n


def ast_dazu(n, a, b, r0, r1, seiten=5):
    a, b = v(*a), v(*b)
    d = (b - a) / np.linalg.norm(b - a)
    q = np.cross(d, v(0, 1, 0)) if abs(d[1]) < 0.95 else np.cross(d, v(1, 0, 0))
    q /= np.linalg.norm(q)
    w = np.cross(d, q)
    L = np.linalg.norm(b - a)
    for k in range(seiten):
        pts, uvs, nor = [], [], []
        for dt, dk in ((0, 0), (0, 1), (1, 1), (1, 0)):
            ang = (k + dk) / seiten * 2 * math.pi
            r = r0 + (r1 - r0) * dt
            rad = q * math.cos(ang) + w * math.sin(ang)
            pts.append(a + (b - a) * dt + rad * r)
            uvs.append(((k + dk) / seiten, dt * L / 1.2))
            nor.append(rad)
        n.quad(pts, uvs, nor)


# ---------- Laubkrone und Busch ----------
def krone(kugeln, je, gross, mitte):
    n = Netz()
    m = v(*mitte)
    for cx, cy, cz, r in kugeln:
        c = v(cx, cy, cz)
        for _ in range(je):
            th = math.acos(1 - 2 * R.random() * 0.92)  # etwas weniger Karten an der Unterseite
            ph = R.uniform(0, 2 * math.pi)
            d = v(math.sin(th) * math.cos(ph), math.cos(th), math.sin(th) * math.sin(ph))
            p = c + d * r * R.uniform(0.55, 0.85)
            s = r * gross * R.uniform(0.85, 1.2)
            # Karte ungefähr senkrecht zur Richtung nach außen, zufällig gedreht
            t1 = np.cross(d, v(0, 1, 0)) if abs(d[1]) < 0.9 else np.cross(d, v(1, 0, 0))
            t1 /= np.linalg.norm(t1)
            t2 = np.cross(d, t1)
            rw = R.uniform(0, 2 * math.pi)
            au = (t1 * math.cos(rw) + t2 * math.sin(rw)) * s
            av = (-t1 * math.sin(rw) + t2 * math.cos(rw)) * s
            # etwas Richtung Kamera aufkippen, damit von der Seite nicht nur dünne Striche zu sehen sind
            av = av + d * s * R.uniform(-0.3, 0.3)
            karte(n, p, au, av, normal_mitte=m, weich=0.75)
    return n


def laubstamm():
    n = stamm(0.13, 0.08, 2.0, 0.0)
    for a, b in (((0, 1.5, 0), (0.55, 2.2, 0.2)), ((0, 1.6, 0), (-0.5, 2.3, -0.35)), ((0, 1.8, 0), (0.1, 2.9, -0.1)), ((0, 1.4, 0), (-0.2, 2.0, 0.55))):
        ast_dazu(n, a, b, 0.07, 0.03)
    return n


def blume():
    n = Netz()
    # Waagerechter Blütenkopf und ein leicht gekippter zweiter: von schräg oben rund, von der Seite nicht unsichtbar
    karte(n, v(0, 0, 0), v(0.09, 0, 0), v(0, 0.012, 0.09), weich=0.0)
    karte(n, v(0, 0.004, 0), v(0.075, 0.025, 0), v(0, 0.04, 0.065), weich=0.0)
    return n


# ---------- Grasbüschel (Gras-Atlas grass_medium_01, CC0): drei gekreuzte Karten je Büschel ----------
BUESCHEL = [(0.219, 0.760, 0.479, 0.893), (0.617, 0.764, 0.824, 0.857), (0.604, 0.893, 0.787, 1.0), (0.271, 0.893, 0.443, 1.0), (0.066, 0.902, 0.168, 1.0)]


def gras():
    n = Netz()
    gh = []
    for k in range(4):
        u0, y0, u1, y1 = BUESCHEL[k % len(BUESCHEL)]
        h = 0.55 * R.uniform(0.85, 1.1)
        w = h * (u1 - u0) / (y1 - y0)
        a = k * math.pi / 4 + R.uniform(-0.3, 0.3)
        d = v(math.cos(a), 0, math.sin(a))
        off = v(R.uniform(-0.18, 0.18), 0, R.uniform(-0.18, 0.18))
        karte(n, off + v(0, h / 2, 0), d * w, v(0, h, 0), uv0=(u0, 1 - y1), uv1=(u1, 1 - y0), normal_mitte=v(0, -0.6, 0), weich=0.8)
        gh += [0, 0, 1, 1]
    return n, gh


teile = {
    "nadel": tanne(),
    "stamm": stamm(0.17, 0.03, 7.2, -0.8),
    "laubK": krone([(0, 2.5, 0, 0.95), (0.6, 2.1, 0.2, 0.7), (-0.5, 2.2, -0.35, 0.68), (0.1, 3.1, -0.1, 0.6), (-0.2, 2.0, 0.6, 0.55)], 11, 1.25, (0, 2.4, 0)),
    "laubS": laubstamm(),
    "busch": krone([(0, 0.26, 0, 0.36), (0.28, 0.2, 0.1, 0.27), (-0.2, 0.18, -0.2, 0.24)], 8, 1.35, (0, 0.1, 0)),
    "blume": blume(),
}
g, gh = gras()
teile["gras"] = g
os.makedirs(AUS, exist_ok=True)
with open(os.path.join(AUS, "pflanzen.json"), "w") as f:
    d = {k: t.daten() for k, t in teile.items()}
    d["gras"]["gh"] = base64.b64encode(np.array(gh, dtype=np.float32).tobytes()).decode()
    json.dump(d, f)
print({k: t.daten()["dreiecke"] for k, t in teile.items()})
