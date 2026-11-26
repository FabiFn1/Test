"""Straße (1 x 1): Asphaltdecke (Foto-Textur asphalt_02, CC0) auf dünnem Unterbau."""
import os
import sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from gemeinsam import *  # noqa: E402,F403

leeren()
asphalt = foto("Asphalt", "asphalt", skala=2.2, relief=0.5, schmutz=0.4)
T = [quader("Decke", asphalt, (1.0, 1.0, 0.05), (0, 0, 0.025), 0.0)]
ausgeben("strasse", T, groesse=512)
