# Recycler-Atlas umfärben: rotbraune Holz-/Blechwände -> sattes Industriegrün, dunkles Grau -> helleres Stahlgrau, Gelb kräftiger
from PIL import Image; import numpy as np, sys
im = Image.open(sys.argv[1]).convert("RGB")
h, s, v = [c.astype(float) / 255 for c in np.asarray(im.convert("HSV")).transpose(2, 0, 1)]
rot = ((h < 25/360) | (h > 340/360)) & (s > .22)
gelb = (h > 35/360) & (h < 65/360) & (s > .3)
grau = (s < .18) & ~rot & ~gelb
leer = v < .03
h2, s2, v2 = h.copy(), s.copy(), v.copy()
h2[rot] = 142/360; s2[rot] = np.clip(.42 + (s[rot] - .4) * .25, .34, .5); v2[rot] = np.clip(v[rot] * 1.5 + .12, 0, .62)
v2[grau] = np.clip(v[grau] * 1.35 + .1, 0, .85)
h2[gelb] = 48/360; v2[gelb] = np.clip(v[gelb] * 1.45 + .08, 0, .95); s2[gelb] = np.clip(s[gelb] * 1.25, 0, .9)
v2[leer] = v[leer]
out = Image.fromarray((np.stack([h2, s2, v2], 2) * 255).round().astype(np.uint8), "HSV").convert("RGB")
out.save(sys.argv[2], quality=92)
a = np.asarray(out).astype(float); print("Mittel neu", a.mean((0, 1)))
