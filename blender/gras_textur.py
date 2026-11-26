"""Gras-Atlas (grass_medium_01, CC0) für das Spiel vorbereiten: Halmfarbe in die durchsichtigen Bereiche ausdehnen,
damit beim Ausblenden der Ränder kein schwarzer Saum entsteht. Ausgabe: blender/ausgabe/umwelt/gras_farbe.jpg, gras_alpha.jpg"""
import os
import numpy as np
from PIL import Image, ImageFilter

HIER = os.path.dirname(os.path.abspath(__file__))
ein = os.path.join(HIER, "texturen", "pflanzen")
aus = os.path.join(HIER, "ausgabe", "umwelt")
f = np.asarray(Image.open(os.path.join(ein, "gras_farbe.jpg")).convert("RGB")).astype(np.float32) / 255
a = np.asarray(Image.open(os.path.join(ein, "gras_alpha.jpg")).convert("L")).astype(np.float32) / 255
w = (a > 0.6).astype(np.float32)[..., None]
acc = f * w
for _ in range(20):
    s = np.asarray(Image.fromarray((np.clip(acc / np.maximum(w, 1e-4), 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.BoxBlur(3))).astype(np.float32) / 255
    m = np.asarray(Image.fromarray((w[..., 0] > 0).astype(np.uint8) * 255).filter(ImageFilter.MaxFilter(7)))[..., None] > 0
    neu = m & (w == 0)
    acc = np.where(neu, s, acc)
    w = np.where(neu, 1.0, w)
voll = np.where(w > 0, np.clip(acc / np.maximum(w, 1e-4), 0, 1), 0.3)
Image.fromarray((voll * 255).astype(np.uint8)).save(os.path.join(aus, "gras_farbe.jpg"), quality=90)
Image.fromarray((a * 255).astype(np.uint8)).save(os.path.join(aus, "gras_alpha.jpg"), quality=92)
