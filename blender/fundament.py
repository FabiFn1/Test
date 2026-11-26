"""Fundament (1 x 1, ein Höhenstufe): Betonblock mit Fase, oben Bodenplatte mit Fugen an den Rändern (alle 2 m, wie echte Hallenböden)."""
import os
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gemeinsam import *  # noqa: E402,F403

leeren()
S = Satz()
T = [quader("Block", S.beton, (1.0, 1.0, 0.96), (0, 0, -0.52), 0.0),
     quader("Platte", S.beton_h, (0.995, 0.995, 0.04), (0, 0, -0.02), 0.006)]
ausgeben("fundament", T, groesse=512)
