// Erzeugt die Spieldaten für die Godot-Fassung aus der bestehenden Simulation (build/sim.js):
// Bauwerke, Materialien, Rezepte, Meilensteine, Werte – so bleiben Balance und Texte in beiden Fassungen gleich.
// Zusätzlich Prüfwerte (Karte, Ablauf der ersten Minute), mit denen der Godot-Test die übertragene Simulation vergleicht.
// Aufruf nach "npx vite build": node scripts/godot-daten.js
const fs = require('fs');
const path = require('path');
const vm = require('vm');
const root = path.join(__dirname, '..');
const ctx = vm.createContext({ console, performance, Math, Date, JSON, Object, Array, Map, Set, WeakMap, Uint8Array, Uint16Array, Int16Array, Int32Array, Uint32Array, Float32Array, Float64Array, Int8Array, setTimeout, clearTimeout });
ctx.globalThis = ctx;
vm.runInContext(fs.readFileSync(path.join(root, 'build', 'sim.js'), 'utf8'), ctx, { filename: 'sim.js' });
const run = (code) => vm.runInContext(`(()=>{${code}})()`, ctx);
const daten = run(`return {
  N, H, GAP, SILO, LIFE, START_STOCK, TOOLS, ORES, K, REZ, VAL,
  ITEMS: {...ITEMS, ...TREE.items},
  MS: MS.map(m => ({n: m.n, need: m.need, un: m.un, h: m.h, hint: m.hint})),
  TIER, TIERCOST, TIERCR, SCR, NOWEAR: [...NOWEAR], FX,
  ARB: {lohn: ARB.lohn, preis: ARB.preis, max: ARB.max},
}`);
fs.writeFileSync(path.join(root, 'godot', 'daten', 'spiel.json'), JSON.stringify(daten, null, 1));
// Prüfwerte: Karte des Standardspiels und eine Minute Spielzeit ab Neustart
const pruef = run(`fresh();
  const summe = a => { let s = 0; for (let i = 0; i < a.length; i++) s = (s + a[i] * ((i % 9973) + 1)) % 2147483647; return s };
  const karte = { ter: summe(TER), ore: summe(ORE), amt: summe(AMT), pur: summe(PUR), felder: PATCHES.length, erste: PATCHES.slice(0, 3) };
  const ents = [...E.values()].map(e => [e.k, e.x, e.y, e.r]);
  for (let i = 0; i < 60 * 60; i++) simTakt(1 / 60);
  return { karte, ents, nachMinute: { total: G.total, stock: G.stock, schritte: SIM.schritte } }`);
fs.writeFileSync(path.join(root, 'godot', 'daten', 'pruefwerte.json'), JSON.stringify(pruef, null, 1));
console.log('Spieldaten:', Object.keys(daten.K).length, 'Bauwerke,', Object.keys(daten.ITEMS).length, 'Materialien,', Object.keys(daten.REZ).length, 'Rezepte,', daten.MS.length, 'Meilensteine');
console.log('Prüfwerte:', JSON.stringify(pruef.karte), JSON.stringify(pruef.nachMinute.total));
