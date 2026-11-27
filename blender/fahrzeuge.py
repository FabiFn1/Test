"""Fahrzeuge und Flugkörper (Maße wie die bisherigen Spielmodelle, Blick/Fahrt nach +X):
   lok      – Rangierlok (Diesel): Rahmen, Vorbau mit Lüftergittern, Führerhaus mit Fenstern, Auspuff, Drehgestelle, Puffer, Geländer
   wagen    – offener Schüttgutwagen: Kasten mit Rungen, Drehgestelle, Puffer, Kupplung
   stapler  – Gabelstapler: Fahrgestell, Gegengewicht, Schutzdach, Hubmast mit Gabel, Sitz, Lenkrad, Räder, Kiste auf der Gabel
   drohne   – Lieferdrohne: Rumpf, vier Ausleger mit Motoren und Rotoren, Kufen, Paket
   rakete   – Rakete: Rumpf mit Stufentrennung, Spitze, Flossen, Triebwerke, Beschriftungsband (Mitte bei x = 0,26 wie bisher)"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gemeinsam import *  # noqa: E402,F403


def rad(S, x, y, z, r, b=0.05):
    return [zylinder("Rad", S.stahl_d, r, b, (x, y, z), ecken=16, fase=0.006, drehung=(math.pi / 2, 0, 0)),
            zylinder("Nabe", S.grau, r * 0.45, b + 0.01, (x, y, z), ecken=10, fase=0.0, drehung=(math.pi / 2, 0, 0))]


def lok():
    leeren()
    S = Satz()
    T = [quader("Rahmen", S.stahl_d, (1.0, 0.46, 0.07), (0.02, 0, 0.2), 0.008),
         quader("Umlauf", S.rost_g, (0.98, 0.5, 0.015), (0.02, 0, 0.245), 0.0),
         quader("Vorbau", S.rot, (0.56, 0.32, 0.3), (0.2, 0, 0.405), 0.03),
         quader("Fuehrerhaus", S.rot, (0.32, 0.46, 0.44), (-0.28, 0, 0.475), 0.02),
         quader("Dach", S.grau, (0.36, 0.5, 0.04), (-0.28, 0, 0.71), 0.015),
         zylinder("Auspuff", S.stahl_d, 0.03, 0.14, (0.33, 0, 0.6), ecken=10)]
    for x in (0.0, 0.14, 0.28, 0.42):
        for y in (-0.161, 0.161):
            T.append(quader("Luefter", S.stahl_d, (0.08, 0.005, 0.18), (x, y, 0.41), 0.0))
    for y in (-0.231, 0.231):
        T += fenster("Fenster", S.glas, S.rahmen, (-0.28, y, 0.56), 0.18, 0.14, "y", 1 if y > 0 else -1, (2, 1))
    T += fenster("Front", S.glas, S.rahmen, (-0.119, 0, 0.6), 0.26, 0.12, "x", 1, (2, 1))
    for x in (-0.22, 0.26):  # Drehgestelle
        T.append(quader("Drehgestell", S.stahl_d, (0.3, 0.42, 0.06), (x, 0, 0.13), 0.006))
        for dx in (-0.08, 0.08):
            for y in (-0.2, 0.2):
                T += rad(S, x + dx, y, 0.09, 0.07)
    for x in (-0.49, 0.53):
        T.append(quader("Pufferbohle", S.gelb, (0.03, 0.48, 0.08), (x, 0, 0.2), 0.004))
        for y in (-0.15, 0.15):
            T.append(zylinder("Puffer", S.stahl, 0.03, 0.06, (x + (0.03 if x > 0 else -0.03), y, 0.2), ecken=10, drehung=(0, math.pi / 2, 0)))
    T += gelaender("Gelaender", S.gelb, [(-0.1, 0.235, 0.25), (0.52, 0.235, 0.25)], hoehe=0.16, r=0.008, pfosten=0.16)
    T += gelaender("Gelaender", S.gelb, [(-0.1, -0.235, 0.25), (0.52, -0.235, 0.25)], hoehe=0.16, r=0.008, pfosten=0.16)
    ausgeben("lok", T, groesse=1024)


def wagen():
    leeren()
    S = Satz()
    T = [quader("Rahmen", S.stahl_d, (0.84, 0.4, 0.06), (0, 0, 0.18), 0.006),
         quader("Kasten", S.rost, (0.8, 0.44, 0.24), (0, 0, 0.33), 0.012),
         quader("Ladung", S.stahl_d, (0.74, 0.38, 0.02), (0, 0, 0.43), 0.0)]
    for x in (-0.36, -0.18, 0.0, 0.18, 0.36):
        for y in (-0.225, 0.225):
            T.append(quader("Runge", S.stahl_d, (0.025, 0.012, 0.26), (x, y, 0.33), 0.0))
    for x in (-0.24, 0.24):
        T.append(quader("Drehgestell", S.stahl_d, (0.26, 0.38, 0.05), (x, 0, 0.12), 0.006))
        for dx in (-0.07, 0.07):
            for y in (-0.19, 0.19):
                T += rad(S, x + dx, y, 0.08, 0.065)
    for x in (-0.42, 0.42):
        T.append(quader("Pufferbohle", S.stahl_d, (0.02, 0.42, 0.06), (x, 0, 0.18), 0.003))
        for y in (-0.14, 0.14):
            T.append(zylinder("Puffer", S.stahl, 0.026, 0.05, (x + (0.025 if x > 0 else -0.025), y, 0.18), ecken=10, drehung=(0, math.pi / 2, 0)))
    ausgeben("wagen", T, groesse=1024)


def stapler():
    leeren()
    S = Satz()
    T = [quader("Fahrgestell", S.gelb, (0.42, 0.28, 0.14), (-0.04, 0, 0.17), 0.025),
         quader("Gegengewicht", S.stahl_d, (0.12, 0.28, 0.2), (-0.21, 0, 0.23), 0.03),
         quader("Motorhaube", S.gelb, (0.18, 0.26, 0.06), (-0.12, 0, 0.27), 0.02),
         quader("Sitz", S.stahl_d, (0.08, 0.12, 0.03), (-0.06, 0, 0.3), 0.01),
         quader("Lehne", S.stahl_d, (0.02, 0.12, 0.09), (-0.1, 0, 0.35), 0.008),
         zwischen("Lenksaeule", S.stahl_d, (0.07, 0, 0.25), (0.04, 0, 0.36), 0.008, ecken=6),
         ring("Lenkrad", S.stahl_d, 0.04, 0.008, (0.04, 0, 0.365), ecken=16),
         quader("Schutzdach", S.stahl_d, (0.3, 0.28, 0.015), (-0.03, 0, 0.53), 0.0)]
    for x, y in ((0.1, -0.13), (0.1, 0.13), (-0.16, -0.13), (-0.16, 0.13)):
        T.append(zwischen("Dachstrebe", S.stahl_d, (x, y, 0.22), (x * 0.9 - 0.01, y, 0.53), 0.012, ecken=6))
    for y in (-0.1, 0.1):
        T.append(quader("Mast", S.stahl_d, (0.03, 0.03, 0.52), (0.16, y, 0.35), 0.004))
        T.append(quader("Gabel", S.stahl, (0.26, 0.04, 0.015), (0.31, y * 0.8, 0.12), 0.003))
        T.append(quader("Gabelruecken", S.stahl, (0.015, 0.04, 0.12), (0.18, y * 0.8, 0.18), 0.003))
    T.append(quader("Hubschlitten", S.stahl_d, (0.02, 0.24, 0.08), (0.18, 0, 0.2), 0.004))
    T.append(quader("Warnleuchte", S.gelb, (0.03, 0.03, 0.03), (-0.15, 0, 0.555), 0.006))
    holz = beton("Holz", 0.45)
    T.append(quader("Palette", holz, (0.22, 0.2, 0.03), (0.32, 0, 0.145), 0.003))
    T.append(quader("Kiste", holz, (0.2, 0.18, 0.14), (0.32, 0, 0.235), 0.01))
    for x, y, r in ((0.1, -0.15, 0.065), (0.1, 0.15, 0.065), (-0.2, -0.14, 0.055), (-0.2, 0.14, 0.055)):
        T += rad(S, x, y, r, r, 0.05)
    ausgeben("stapler", T, groesse=512)


def drohne():
    leeren()
    S = Satz()
    T = [quader("Rumpf", S.weiss, (0.34, 0.26, 0.1), (0, 0, 0.03), 0.04),
         quader("Deckel", S.grau, (0.22, 0.18, 0.04), (0, 0, 0.09), 0.015),
         zylinder("Kamera", S.stahl_d, 0.035, 0.04, (0.17, 0, -0.02), ecken=12, drehung=(0, math.pi / 2, 0)),
         quader("Paket", beton("Karton", 0.5), (0.2, 0.18, 0.12), (0, 0, -0.12), 0.01)]
    for a in (45, 135, 225, 315):
        w = math.radians(a)
        x, y = 0.5 * math.cos(w), 0.5 * math.sin(w)
        T.append(zwischen("Ausleger", S.stahl_d, (0.12 * math.cos(w), 0.1 * math.sin(w), 0.04), (x, y, 0.06), 0.018, ecken=8))
        T.append(zylinder("Motor", S.stahl_d, 0.04, 0.06, (x, y, 0.08), ecken=12))
        T.append(zylinder("Rotor", S.grau, 0.16, 0.006, (x, y, 0.115), ecken=24, fase=0.0))
        T.append(ring("Rotorschutz", S.gelb, 0.17, 0.008, (x, y, 0.1), ecken=24))
    for y in (-0.12, 0.12):
        T.append(zwischen("Kufe", S.stahl_d, (-0.15, y, -0.19), (0.15, y, -0.19), 0.01, ecken=6))
        for x in (-0.1, 0.1):
            T.append(zwischen("Kufenbein", S.stahl_d, (x, y, -0.19), (x, y * 0.7, 0.0), 0.008, ecken=6))
    ausgeben("drohne", T, groesse=512)


def rakete():
    leeren()
    S = Satz()
    cx = 0.26
    T = [zylinder("Unterstufe", S.weiss, 0.42, 4.2, (cx, 0, 0.44 + 2.1), ecken=32),
         zylinder("Zwischenstufe", S.stahl_d, 0.425, 0.25, (cx, 0, 4.77), ecken=32, fase=0.0),
         zylinder("Oberstufe", S.weiss, 0.38, 1.8, (cx, 0, 5.8), ecken=32),
         zylinder("Spitze", S.weiss, 0.38, 1.1, (cx, 0, 7.25), ecken=32, r_oben=0.02),
         zylinder("Spitzenring", S.rot, 0.385, 0.08, (cx, 0, 6.72), ecken=32, fase=0.0)]
    for z in (1.4, 3.6):
        T.append(zylinder("Band", S.rot, 0.425, 0.18, (cx, 0, z), ecken=32, fase=0.0))
    T.append(zylinder("Band", S.stahl_d, 0.385, 0.12, (cx, 0, 5.3), ecken=32, fase=0.0))
    for a in (0, 90, 180, 270):
        w = math.radians(a)
        T.append(flaeche("Flosse", S.rot, [(cx + 0.4 * math.cos(w), 0.4 * math.sin(w), 0.5), (cx + 0.9 * math.cos(w), 0.9 * math.sin(w), 0.45),
                                            (cx + 0.9 * math.cos(w), 0.9 * math.sin(w), 0.85), (cx + 0.4 * math.cos(w), 0.4 * math.sin(w), 1.6)], 0.04))
    for dx, dy in ((0.18, 0.18), (-0.18, 0.18), (0.18, -0.18), (-0.18, -0.18), (0, 0)):
        T.append(zylinder("Duese", S.stahl_d, 0.09, 0.28, (cx + dx, dy, 0.32), ecken=16, r_oben=0.05))
    ausgeben("rakete", T, groesse=1024)


for n in sys.argv[1:] or ["lok", "wagen", "stapler", "drohne", "rakete"]:
    globals()[n]()
