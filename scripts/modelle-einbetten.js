// Bettet die in Blender gebauten Modelle (blender/ausgabe/*.json und *_farbe.jpg, *_orm.jpg) als src/assets/16-blender-modelle.js ein.
// Aufruf nach den Blender-Skripten (blender/*.py): node scripts/modelle-einbetten.js
const fs = require('fs');
const path = require('path');
const root = path.join(__dirname, '..');
const ein = path.join(root, 'blender', 'ausgabe');
const daten = {};
for (const f of fs.readdirSync(ein).filter((f) => f.endsWith('.json')).sort()) {
  const m = JSON.parse(fs.readFileSync(path.join(ein, f), 'utf8'));
  const bild = (n) => 'data:image/jpeg;base64,' + fs.readFileSync(path.join(ein, `${m.name}_${n}.jpg`)).toString('base64');
  daten[m.name] = { teile: m.teile.map(({ p, n, u, i, m: mat, spin, piv }) => ({ p, n, u, i, m: mat, ...(spin ? { spin, piv } : {}) })), punkte: m.punkte || {}, farbe: bild('farbe'), orm: bild('orm'), normal: bild('normal') };
}
// Foto-Texturen für Boden und Gestein (CC0, Poly Haven; Quellen in blender/texturen/quellen.json)
const tex = path.join(root, 'blender', 'texturen');
const foto = {};
for (const [name, arten] of Object.entries({ fels: ['farbe', 'normal'], waldboden: ['farbe'], geroell: ['farbe'], rinde: ['farbe', 'normal'] })) {
  foto[name] = {};
  for (const a of arten) foto[name][a] = 'data:image/jpeg;base64,' + fs.readFileSync(path.join(tex, `${name}_${a}.jpg`)).toString('base64');
}
// Pflanzen: Karten-Texturen (blender/umwelt_karten.py) und Geometrie (blender/pflanzen.py)
const um = path.join(ein, 'umwelt');
if (fs.existsSync(path.join(um, 'pflanzen.json'))) {
  foto.pflanzen = { geo: JSON.parse(fs.readFileSync(path.join(um, 'pflanzen.json'), 'utf8')), tex: {} };
  for (const n of ['nadel', 'laub', 'bluete', 'gras']) foto.pflanzen.tex[n] = { farbe: 'data:image/jpeg;base64,' + fs.readFileSync(path.join(um, `${n}_farbe.jpg`)).toString('base64'), alpha: 'data:image/jpeg;base64,' + fs.readFileSync(path.join(um, `${n}_alpha.jpg`)).toString('base64') };
}
// Arbeiter (blender/arbeiter.py): Geometrie mit Farben und Gelenk-Kennungen
const fig = path.join(ein, 'figuren', 'arbeiter.json');
if (fs.existsSync(fig)) foto.arbeiter = JSON.parse(fs.readFileSync(fig, 'utf8'));
const tl = path.join(ein, 'figuren', 'teile.json');
if (fs.existsSync(tl)) foto.teile = JSON.parse(fs.readFileSync(tl, 'utf8'));
const js = '/* ====== In Blender gebaute Modelle (erzeugt von scripts/modelle-einbetten.js, nicht von Hand ändern) ====== */\nconst BLENDER=' + JSON.stringify(daten) + ';\nconst FOTO=' + JSON.stringify(foto) + ';\n';
fs.writeFileSync(path.join(root, 'src', 'assets', '16-blender-modelle.js'), js);
console.log(`${Object.keys(daten).length} Modelle eingebettet (${(js.length / 1e6).toFixed(2)} MB): ${Object.keys(daten).join(', ')}`);
