// Darstellung der Bauwerke: je Modell und Kachel (64 × 64 Felder) ein MultiMesh, damit außerhalb des Bildes nichts gezeichnet wird.
// Bänder nach Form (gerade, Kurven, Schrägen) mit Rahmenfarbe je Bandstufe, Rohrleitungen aus Rohrteilen, Gleise, Baustellen wachsen.
// Drehende Teile (Bohrgestänge, Lüfter, Greifarme) und laufende Teile auf den Bändern werden jedes Bild nachgeführt.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Schichtwerk.Welt;

namespace Schichtwerk;

public partial class Bauwerke : Node3D
{
	Sim sim;
	int version = -1;
	readonly Dictionary<(string netz, int kachel), MultiMeshInstance3D> gruppen = new();
	readonly Dictionary<string, Modell> modelle = new();
	readonly Dictionary<string, ArrayMesh> festNetz = new(), drehNetz = new();
	readonly Dictionary<string, MultiMeshInstance3D> drehMM = new();
	static readonly Color C1 = new Color(0x2f5e94ff), C2 = new Color(0xe0a81fff), C3 = new Color(0xc23a2aff);
	// Laufende Teile
	readonly Dictionary<string, MultiMesh> teileMM = new();
	/// <summary>Netze der Teile-Formen (für die Symbole)</summary>
	public Dictionary<string, Mesh> Formen => teileMM.Where(q => q.Key != FERN).ToDictionary(q => q.Key, q => q.Value.Mesh);
	readonly Dictionary<string, float[]> teilePuffer = new();
	string[] form;
	Color[] itemFarbe;
	// Arbeiter
	MultiMesh arbMM;

	public void Starte(Sim s)
	{
		sim = s;
		form = Daten.ItemId.Select(IconArt).ToArray();
		ausschuss = Daten.Item["ausschuss"];
		itemFarbe = Daten.ItemFarbe.Select(h => new Color((h << 8) | 0xff).SrgbToLinear()).ToArray();
		TeileAnlegen();
		ArbeiterAnlegen();
	}

	/// <summary>Form der Teile auf dem Band, wie die Symbole der Oberfläche (iconArt in src/ui/36-bedienung.js)</summary>
	public static string IconArt(string k)
	{
		string t = Daten.ItemForm[Daten.Item[k]];
		bool R(string muster) => System.Text.RegularExpressions.Regex.IsMatch(k, muster);
		if (t == "lump") return "brocken";
		if (R("draht|kabel")) return "spule";
		if (R("schaltkreis|logik|prozessor|computer|sensor|steuerung|solarzelle")) return "chip";
		if (R("^f\\d$")) return "kolben";
		if (R("rohoel|schmierstoff|treibstoff|saeure|gummi|kunststoff|zement")) return "fass";
		if (R("zahnrad|getriebe|lager|rotor|stator|motor|antrieb|turbine|triebwerk")) return "rad";
		if (R("stange|rohr|schraube|brennstab|pellet")) return "stab";
		if (R("batterie|akku")) return "akku";
		if (R("roboter|rakete")) return "figur";
		return t == "plate" ? "platte" : "kiste";
	}

	Modell M(string name)
	{
		if (!modelle.TryGetValue(name, out var m))
		{
			m = Modelle.Vorhanden(name) ? Modelle.Lade(name) : null;
			modelle[name] = m;
			if (m != null)
			{
				// Feste und drehende Flächen trennen: die drehenden bekommen eigene Instanzen, die jedes Bild gedreht werden
				var fest = new ArrayMesh(); var dreh = new ArrayMesh();
				var drehSet = m.Drehteile.Select(d => d.flaeche).ToHashSet();
				for (int i = 0; i < m.Netz.GetSurfaceCount(); i++)
				{
					var ziel = drehSet.Contains(i) ? dreh : fest;
					ziel.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, m.Netz.SurfaceGetArrays(i));
					ziel.SurfaceSetMaterial(ziel.GetSurfaceCount() - 1, m.Netz.SurfaceGetMaterial(i));
				}
				festNetz[name] = MitLod(fest);
				if (dreh.GetSurfaceCount() > 0) drehNetz[name] = dreh;
			}
		}
		return m;
	}

	/// <summary>Vereinfachte Stufen (LOD) erzeugen: Aus der Ferne zeichnet die Grafikkarte automatisch weniger Dreiecke</summary>
	static ArrayMesh MitLod(ArrayMesh netz)
	{
		var im = new ImporterMesh();
		for (int i = 0; i < netz.GetSurfaceCount(); i++)
			im.AddSurface(Mesh.PrimitiveType.Triangles, netz.SurfaceGetArrays(i), null, null, netz.SurfaceGetMaterial(i));
		im.GenerateLods(25, 60, new Godot.Collections.Array());
		return im.GetMesh();
	}

	/// <summary>Netz eines Bauwerks ohne drehende Teile (für die Vorschau beim Bauen)</summary>
	public Mesh Netz(string name) => M(name) != null ? festNetz[name] : null;

	static int Kachel(int x, int y) => (y / Gelaende.KACHEL) * (N / Gelaende.KACHEL) + x / Gelaende.KACHEL;

	/// <summary>Kacheln neu aufbauen, in denen sich Bauwerke geändert haben (beim Laden oder Weltwechsel alle)</summary>
	public void Aktualisieren(bool alles = false)
	{
		const int NK = N / Gelaende.KACHEL;
		if (alles || version < 0) { for (int i = 0; i < NK * NK; i++) sim.Kacheln.Add(i); version = 0; }
		if (sim.Kacheln.Count == 0) return;
		var todo = sim.Kacheln.ToList(); sim.Kacheln.Clear();
		foreach (int k in todo) KachelBauen(k % NK, k / NK);
	}

	void KachelBauen(int kx, int ky)
	{
		int k = ky * (N / Gelaende.KACHEL) + kx, x0 = kx * Gelaende.KACHEL, y0 = ky * Gelaende.KACHEL;
		var listen = new Dictionary<string, List<(Transform3D t, Color c)>>();
		var bandEnts = new Dictionary<string, List<Ent>>();
		Ent aktuell = null;
		void Setze(string netz, Transform3D t, Color c = default)
		{
			if (!listen.TryGetValue(netz, out var l)) listen[netz] = l = new();
			l.Add((t, c));
			if (netz.StartsWith("band_")) { if (!bandEnts.TryGetValue(netz, out var be)) bandEnts[netz] = be = new(); be.Add(aktuell); }
		}
		// Alle Bauwerke, deren Ursprungsfeld in dieser Kachel liegt
		var gesehen = new HashSet<int>();
		for (int y = y0; y < y0 + Gelaende.KACHEL; y++)
			for (int x = x0; x < x0 + Gelaende.KACHEL; x++)
			{
				int id = sim.grid[y * N + x];
				if (id == 0 || !gesehen.Add(id)) continue;
				var e = sim.E.GetValueOrDefault(id);
				if (e == null || e.x / Gelaende.KACHEL != kx || e.y / Gelaende.KACHEL != ky) continue;
				aktuell = e;
				Eintragen(e, Setze);
			}
		foreach (var key in gruppen.Keys.Where(q => q.kachel == k && !listen.ContainsKey(q.netz)).ToList()) { gruppen[key].QueueFree(); gruppen.Remove(key); bandGruppen.Remove(key); }
		foreach (var (netz, l) in listen)
		{
			var key = (netz, k);
			if (!gruppen.TryGetValue(key, out var mi)) { mi = new MultiMeshInstance3D(); AddChild(mi); gruppen[key] = mi; }
			var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = festNetz[netz], InstanceCount = l.Count };
			for (int i = 0; i < l.Count; i++) { mm.SetInstanceTransform(i, l[i].t); mm.SetInstanceColor(i, l[i].c == default ? Colors.White : l[i].c); }
			mi.Multimesh = mm;
			if (bandEnts.TryGetValue(netz, out var ents)) bandGruppen[key] = (mm, ents, l.ConvertAll(q => q.c == default ? Colors.White : q.c)); else bandGruppen.Remove(key);
		}
	}

	// ---------- Laufende Ladung auf den Bändern aus der Ferne ----------
	readonly Dictionary<(string netz, int kachel), (MultiMesh mm, List<Ent> ents, List<Color> farben)> bandGruppen = new();
	readonly List<(string, int)> belegungReihe = new();
	int belegungPos;
	/// <summary>Belegung der Bänder in die Instanzfarbe (Alpha) schreiben, für die UV-Scroll-Ladung aus der Ferne. Verteilt über mehrere Bilder.</summary>
	public void Belegung(float fernAb)
	{
		RenderingServer.GlobalShaderParameterSet("band_fern_ab", fernAb);
		if (fernAb > 1e5f) return;
		if (belegungPos >= belegungReihe.Count) { belegungReihe.Clear(); belegungReihe.AddRange(bandGruppen.Keys); belegungPos = 0; }
		int budget = 2500;
		while (budget > 0 && belegungPos < belegungReihe.Count)
		{
			if (bandGruppen.TryGetValue(belegungReihe[belegungPos++], out var g))
			{
				for (int i = 0; i < g.ents.Count; i++) { var c = g.farben[i]; c.A = Math.Min(1f, g.ents[i].it.Count / 3.5f); g.mm.SetInstanceColor(i, c); }
				budget -= g.ents.Count;
			}
		}
	}

	void Eintragen(Ent e, Action<string, Transform3D, Color> Setze)
	{
		float y = YL(e.z);
		if (e.k == "leitung")
		{
			// Rohr: Arm in Laufrichtung und zu jedem einspeisenden Nachbarn, Knoten in der Mitte, Stütze darunter
			var p = new Vector3(e.x + .5f, y + .3f, e.y + .5f);
			void Arm(int d) { var t = new Transform3D(new Basis(Vector3.Up, -d * Mathf.Pi / 2), p); M("rohr_halb"); M("rohr_flansch"); Setze("rohr_halb", t, default); Setze("rohr_flansch", t, default); }
			Arm(e.r); int ein = 0;
			for (int d = 0; d < 4; d++) { if (d == e.r) continue; var q = sim.At(e.x + DX[d], e.y + DY[d]); if (q != null && sim.Feeds(q, e.x, e.y, (d + 2) % 4)) { Arm(d); ein++; } }
			if (ein == 0) Arm((e.r + 2) % 4);
			M("rohr_knoten"); M("rohr_stuetze");
			Setze("rohr_knoten", new Transform3D(Basis.Identity, p), default);
			Setze("rohr_stuetze", new Transform3D(Basis.Identity, p - new Vector3(0, .2f, 0)), default);
			return;
		}
		string name = e.k;
		if (e.def.Band) name = e.sl > 0 ? "band_u" : e.sl < 0 ? "band_d" : e.cv == 1 ? "band_l" : e.cv == -1 ? "band_r" : "band_s";
		if (M(name) == null) return;
		float s = e.def.S;
		var basis = new Basis(Vector3.Up, -e.r * Mathf.Pi / 2);
		// Baustelle: das Gebäude wächst mit dem Baufortschritt aus dem Boden
		if (e.bau > 0 && e.bau0 > 0) basis = basis.Scaled(new Vector3(1, .12f + .88f * (float)(1 - e.bau / e.bau0), 1));
		var tr = new Transform3D(basis, new Vector3(e.x + s / 2, y, e.y + s / 2));
		Color c = e.k == "schnellband" ? C2 : e.k == "expressband" ? C3 : C1;
		Setze(name, tr, c);
	}

	// ---------- Stromleitungen zwischen Masten ----------
	MeshInstance3D leitungen;
	int leitVersion = -1;
	static float MastHoehe(Ent n) => n.k == "grossmast" ? 5.3f : n.k == "zentrale" ? 2.6f : 3.4f;

	public void Leitungen()
	{
		if (leitVersion == sim.Version) return;
		leitVersion = sim.Version;
		var im = new ImmediateMesh();
		if (sim.links.Count > 0)
		{
			im.SurfaceBegin(Mesh.PrimitiveType.Lines, new StandardMaterial3D { AlbedoColor = new Color(.05f, .05f, .06f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded });
			foreach (var (a, b) in sim.links)
			{
				var pa = new Vector3(a.x + a.def.S / 2f, YL(a.z) + MastHoehe(a), a.y + a.def.S / 2f);
				var pb = new Vector3(b.x + b.def.S / 2f, YL(b.z) + MastHoehe(b), b.y + b.def.S / 2f);
				// Leicht durchhängend, aus acht Stücken
				float durch = pa.DistanceTo(pb) * .035f;
				for (int i = 0; i < 8; i++)
				{
					float t0 = i / 8f, t1 = (i + 1) / 8f;
					im.SurfaceAddVertex(pa.Lerp(pb, t0) - new Vector3(0, durch * 4 * t0 * (1 - t0), 0));
					im.SurfaceAddVertex(pa.Lerp(pb, t1) - new Vector3(0, durch * 4 * t1 * (1 - t1), 0));
				}
			}
			im.SurfaceEnd();
		}
		if (leitungen == null) { leitungen = new MeshInstance3D { CastShadow = GeometryInstance3D.ShadowCastingSetting.Off }; AddChild(leitungen); }
		leitungen.Mesh = im;
	}

	/// <summary>Drehende Teile: nur in Kameranähe, jedes Bild neu</summary>
	// Drehende Teile: im Umkreis von DREH_NAH um die Kamera jedes Bild bewegt, weiter weg stehend
	// (die ferne Gruppe wird nur alle 30 Bilder oder bei Änderungen am Werk neu gesetzt)
	public const float DREH_NAH = 80;
	readonly Dictionary<string, MultiMeshInstance3D> drehFern = new();
	readonly Dictionary<string, List<Transform3D>> drehListeNah = new(), drehListeFern = new();
	int drehBild, drehVersion = -1;

	public void Drehen(double zeit, Vector3 auge)
	{
		bool fernNeu = drehBild++ % 30 == 0 || drehVersion != sim.Version;
		drehVersion = sim.Version;
		foreach (var (name, _) in drehNetz)
		{
			if (!drehListeNah.TryGetValue(name, out var nah)) { drehListeNah[name] = nah = new(); drehListeFern[name] = new(); }
			var fern = drehListeFern[name];
			nah.Clear(); if (fernNeu) fern.Clear();
			var m = modelle[name]; var piv = m.Drehteile[0].drehpunkt;
			foreach (var e in sim.Art(name))
			{
				float s = e.def.S, cx = e.x + s / 2, cz = e.y + s / 2, cy = YL(e.z);
				float dx = cx - auge.X, dy = cy - auge.Y, dz = cz - auge.Z;
				bool istNah = dx * dx + dy * dy + dz * dz < DREH_NAH * DREH_NAH;
				if (!istNah && !fernNeu) continue;
				float w;
				if (!istNah) w = e.id % 7;
				else if (name is "greifer" or "langgreifer") w = (e.h >= 0 ? Mathf.Pi : 0) + Mathf.Pi * (float)Math.Min(1, e.t / .55);
				else if (e.st != "ok") w = e.id % 7;
				else
				{
					// abgenutzt: läuft stotternd (ruckt, bleibt kurz hängen) – je schlechter der Zustand, desto stärker
					float t = (float)(zeit * 3 + e.id), sch = e.hp < .5 ? (float)(1 - e.hp * 2) : 0;
					w = sch > 0 ? t - sch * (.9f * MathF.Sin(t * 2.3f) + .5f * MathF.Max(0, MathF.Sin(t * 5.1f + e.id))) : t;
				}
				var ort = new Transform3D(new Basis(Vector3.Up, -e.r * Mathf.Pi / 2), new Vector3(cx, cy, cz));
				var dreh = new Transform3D(Basis.Identity, piv) * new Transform3D(new Basis(Vector3.Up, w), Vector3.Zero) * new Transform3D(Basis.Identity, -piv);
				(istNah ? nah : fern).Add(ort * dreh);
			}
			Setzen(drehMM, name, nah);
			if (fernNeu) Setzen(drehFern, name, fern);
		}
	}

	void Setzen(Dictionary<string, MultiMeshInstance3D> gruppe, string name, List<Transform3D> liste)
	{
		if (!gruppe.TryGetValue(name, out var mi)) { mi = new MultiMeshInstance3D { Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = drehNetz[name] } }; AddChild(mi); gruppe[name] = mi; }
		var mm = mi.Multimesh;
		if (mm.InstanceCount < liste.Count) mm.InstanceCount = liste.Count + 64;
		mm.VisibleInstanceCount = liste.Count;
		for (int i = 0; i < liste.Count; i++) mm.SetInstanceTransform(i, liste[i]);
	}

	// ---------- Laufende Teile ----------
	void TeileAnlegen()
	{
		var d = Json.ParseString(FileAccess.GetFileAsString("res://modelle/teile.json")).AsGodotDictionary();
		var shader = new Shader
		{
			Code = @"shader_type spatial;
varying vec4 tint;
void vertex() {
	tint = INSTANCE_CUSTOM;
	// Ausschuss (Kennung 2): verbogen und eingedrückt
	if (tint.a > 1.5) { VERTEX.y += sin(VERTEX.x * 26.0 + VERTEX.z * 9.0) * 0.025; VERTEX.x *= 1.0 + 0.28 * sin(VERTEX.z * 31.0); VERTEX.z *= 0.85; }
}
void fragment() {
	ALBEDO = COLOR.rgb * mix(vec3(1.0), tint.rgb, COLOR.a);
	ROUGHNESS = 0.5;
	METALLIC = 0.2;
	if (tint.a > 1.5) {
		// rußig-schwarz mit rot pulsierender Warnkante: auf jedem Band sofort zu erkennen
		ALBEDO = mix(ALBEDO * 0.2, vec3(0.1, 0.08, 0.06), 0.6);
		ROUGHNESS = 0.95; METALLIC = 0.5;
		EMISSION = vec3(1.0, 0.12, 0.03) * (0.9 + 0.6 * sin(TIME * 6.0));
	}
}"
		};
		var mat = new ShaderMaterial { Shader = shader };
		foreach (var key in d.Keys)
		{
			var q = d[key].AsGodotDictionary();
			float[] F(string n) { var raw = Convert.FromBase64String((string)q[n]); var f = new float[raw.Length / 4]; Buffer.BlockCopy(raw, 0, f, 0, raw.Length); return f; }
			var p = F("p"); var n = F("n"); var c = F("c"); var av = F("aV");
			int ecken = p.Length / 3;
			var vs = new Vector3[ecken]; var ns = new Vector3[ecken]; var cs = new Color[ecken];
			for (int k = 0; k < ecken; k += 3)
				for (int j = 0; j < 3; j++)
				{
					int src = k + (j == 0 ? 0 : j == 1 ? 2 : 1), dst = k + j; // Umlaufsinn umdrehen
					vs[dst] = new Vector3(p[src * 3], p[src * 3 + 1], p[src * 3 + 2]);
					ns[dst] = new Vector3(n[src * 3], n[src * 3 + 1], n[src * 3 + 2]);
					cs[dst] = new Color(c[src * 3], c[src * 3 + 1], c[src * 3 + 2], av[src]);
				}
			var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max);
			arr[(int)Mesh.ArrayType.Vertex] = vs; arr[(int)Mesh.ArrayType.Normal] = ns; arr[(int)Mesh.ArrayType.Color] = cs;
			var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr); mesh.SurfaceSetMaterial(0, mat);
			var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = mesh, InstanceCount = 4096 };
			mm.VisibleInstanceCount = 0;
			var mi = new MultiMeshInstance3D { Multimesh = mm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new Vector3(-1, -1, -1), new Vector3(N + 2, 20, N + 2)) };
			AddChild(mi);
			teileMM[(string)key] = mm; teilePuffer[(string)key] = new float[mm.InstanceCount * 16];
		}
		// Fernform: ein schlichtes Klötzchen in Materialfarbe (12 statt etwa 250 Dreiecke je Teil)
		var box = new BoxMesh { Size = new Vector3(.24f, .16f, .24f) }.GetMeshArrays();
		var bv = (Vector3[])box[(int)Mesh.ArrayType.Vertex]; for (int i = 0; i < bv.Length; i++) bv[i].Y += .08f; box[(int)Mesh.ArrayType.Vertex] = bv;
		var fernNetz = new ArrayMesh(); fernNetz.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, box); fernNetz.SurfaceSetMaterial(0, mat);
		var fmm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = fernNetz, InstanceCount = 4096 };
		fmm.VisibleInstanceCount = 0;
		AddChild(new MultiMeshInstance3D { Multimesh = fmm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, CustomAabb = new Aabb(new Vector3(-1, -1, -1), new Vector3(N + 2, 20, N + 2)) });
		teileMM[FERN] = fmm; teilePuffer[FERN] = new float[fmm.InstanceCount * 16];
	}
	const string FERN = "_fern";
	int ausschuss = -1;
	public bool TeileAlleFern; // Draufsicht von weit oben: alle Teile als Klötzchen
	/// <summary>Teile ganz ausblenden (Draufsicht ab TeileAusAb, wenn keine Klötzchen gewünscht): das Band zeigt dann nur seine laufenden Pfeile</summary>
	public void TeileAus() { foreach (var mm in teileMM.Values) mm.VisibleInstanceCount = 0; }
	Vector3 teileAuge; const float TEILE_NAH2 = 40 * 40;

	const float IY = .405f;

	// Teile auf den Bändern: auf mehrere Kerne verteilt. Jeder Abschnitt der Bandliste schreibt in eigene Puffer,
	// danach werden die Puffer je Form hintereinander kopiert und in einem Stück an die Grafik gegeben.
	sealed class TeileStueck { public float[][] buf; public int[] n; }
	TeileStueck[] stuecke;
	int[] formNr; string[] formName; int fernNr;

	public void TeileZeichnen(Vector3 mitte, float weite, double vorlauf, Vector3 auge)
	{
		teileAuge = auge;
		if (formNr == null)
		{
			formName = teileMM.Keys.ToArray();
			formNr = form.Select(f => Array.IndexOf(formName, f)).ToArray();
			fernNr = Array.IndexOf(formName, FERN);
			int P = Math.Clamp(System.Environment.ProcessorCount, 1, 16);
			stuecke = new TeileStueck[P];
			for (int i = 0; i < P; i++) stuecke[i] = new TeileStueck { buf = formName.Select(_ => new float[1024 * 16]).ToArray(), n = new int[formName.Length] };
		}
		int F = formName.Length;
		float gr = weite > 200 ? Math.Min(2.8f, weite / 200f) : 1;
		float x0 = mitte.X - weite, x1 = mitte.X + weite, z0 = mitte.Z - weite, z1 = mitte.Z + weite;
		var belts = sim.belts; int B = belts.Count, PS = stuecke.Length;
		// Nur was im Bild liegt: Sichtpyramide der Kamera (Normalen zeigen nach außen)
		var cam = GetViewport().GetCamera3D();
		var ebenen = cam != null ? cam.GetFrustum().ToArray() : Array.Empty<Plane>();
		const float rand = 1.5f;
		bool ImBild(float px, float py, float pz) { foreach (var e in ebenen) if (e.DistanceTo(new Vector3(px, py, pz)) > rand) return false; return true; }
		System.Threading.Tasks.Parallel.For(0, PS, p =>
		{
			var st = stuecke[p]; Array.Clear(st.n);
			int von = (int)((long)B * p / PS), bis = (int)((long)B * (p + 1) / PS);
			for (int bi = von; bi < bis; bi++)
			{
				var b = belts[bi];
				if (b.it.Count == 0 || b.x < x0 || b.x > x1 || b.y < z0 || b.y > z1 || b.k == "leitung" || !ImBild(b.x + .5f, YL(b.z), b.y + .5f)) continue;
				double ex = b.def.V * vorlauf, pv = 2;
				int d = b.r; float dx = DX[d], dy = DY[d], y0 = YL(b.z);
				foreach (var q in b.it)
				{
					double qt = Math.Max(q.t, Math.Min(q.t + ex, Math.Min(pv - Daten.Gap, 1))); pv = qt;
					float lx, lz = 0, yy = 0, t = (float)qt;
					if (b.cv == 0) { lx = -.5f + t; if (b.sl != 0) { float u = t * t * (3 - 2 * t); yy = b.sl > 0 ? u : 1 - u; } }
					else { float f = t * Mathf.Pi / 2; lx = .5f - .5f * Mathf.Cos(f); lz = b.cv * (.5f - .5f * Mathf.Sin(f)); }
					Setze(st, q.k, b.x + .5f + lx * dx - lz * dy, IY + y0 + yy, b.y + .5f + lx * dy + lz * dx, gr);
				}
			}
			if (p == 0)
				foreach (var e in sim.Art("kreuzung"))
				{
					if (e.x < x0 || e.x > x1 || e.y < z0 || e.y > z1) continue;
					foreach (var l in e.lanes) foreach (var q in l)
						{
							bool up = q.d % 2 == e.r % 2; float lx = -.5f + (float)q.t;
							Setze(st, q.k, e.x + .5f + lx * DX[q.d], IY + YL(e.z) + (up ? .44f * Mathf.Sin(Mathf.Pi * (float)q.t) : 0), e.y + .5f + lx * DY[q.d], gr);
						}
				}
		});
		for (int f = 0; f < F; f++)
		{
			int n = 0; foreach (var st in stuecke) n += st.n[f];
			var mm = teileMM[formName[f]];
			mm.VisibleInstanceCount = 0;
			if (n == 0) continue;
			// Größe in Zweierpotenzen; schrumpft wieder, damit nah nicht der große Puffer der Fernansicht hochgeladen wird
			int soll = Math.Max(1024, (int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)n));
			if (n > mm.InstanceCount || mm.InstanceCount > soll * 4)
			{
				mm.InstanceCount = soll; teilePuffer[formName[f]] = new float[soll * 16];
			}
			var buf = teilePuffer[formName[f]]; int o = 0;
			foreach (var st in stuecke) { int c = st.n[f] * 16; if (c > 0) Array.Copy(st.buf[f], 0, buf, o, c); o += c; }
			RenderingServer.MultimeshSetBuffer(mm.GetRid(), buf);
			mm.VisibleInstanceCount = n;
		}
	}

	void Setze(TeileStueck st, int k, float x, float y, float z, float gr)
	{
		int f = formNr[k]; if (f < 0) return;
		if (TeileAlleFern) f = fernNr;
		else { float ax = x - teileAuge.X, ay = y - teileAuge.Y, az = z - teileAuge.Z; if (ax * ax + ay * ay + az * az > TEILE_NAH2) f = fernNr; }
		int n = st.n[f];
		var buf = st.buf[f];
		if ((n + 1) * 16 > buf.Length) { Array.Resize(ref buf, buf.Length * 2); st.buf[f] = buf; }
		int o = n * 16; var c = itemFarbe[k];
		// Puffer je Instanz: 3 × 4 Werte Transform (zeilenweise), dann 4 Werte eigene Daten (Einfärbung)
		buf[o] = gr; buf[o + 1] = 0; buf[o + 2] = 0; buf[o + 3] = x;
		buf[o + 4] = 0; buf[o + 5] = gr; buf[o + 6] = 0; buf[o + 7] = y;
		buf[o + 8] = 0; buf[o + 9] = 0; buf[o + 10] = gr; buf[o + 11] = z;
		buf[o + 12] = c.R; buf[o + 13] = c.G; buf[o + 14] = c.B; buf[o + 15] = k == ausschuss ? 2 : 1;
		st.n[f] = n + 1;
	}

	// ---------- Arbeiter ----------
	void ArbeiterAnlegen()
	{
		var d = Json.ParseString(FileAccess.GetFileAsString("res://modelle/arbeiter.json")).AsGodotDictionary();
		float[] F(string n) { var raw = Convert.FromBase64String((string)d[n]); var f = new float[raw.Length / 4]; Buffer.BlockCopy(raw, 0, f, 0, raw.Length); return f; }
		var p = F("p"); var n = F("n"); var c = F("c"); var at = F("aT"); var av = F("aV");
		int ecken = p.Length / 3;
		var vs = new Vector3[ecken]; var ns = new Vector3[ecken]; var cs = new Color[ecken]; var uv = new Vector2[ecken];
		for (int k = 0; k < ecken; k += 3)
			for (int j = 0; j < 3; j++)
			{
				int src = k + (j == 0 ? 0 : j == 1 ? 2 : 1), dst = k + j;
				vs[dst] = new Vector3(p[src * 3], p[src * 3 + 1], p[src * 3 + 2]);
				ns[dst] = new Vector3(n[src * 3], n[src * 3 + 1], n[src * 3 + 2]);
				cs[dst] = new Color(c[src * 3], c[src * 3 + 1], c[src * 3 + 2], 1);
				uv[dst] = new Vector2(at[src], av[src]); // Gelenk (aT) und Westenanteil (aV) in den Texturkoordinaten
			}
		var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max);
		arr[(int)Mesh.ArrayType.Vertex] = vs; arr[(int)Mesh.ArrayType.Normal] = ns; arr[(int)Mesh.ArrayType.Color] = cs; arr[(int)Mesh.ArrayType.TexUV] = uv;
		var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
		// Laufbewegung wie in src/render/44-bessere-figuren.js: Beine um die Hüfte, Arme um die Schulter
		var shader = new Shader
		{
			Code = @"shader_type spatial;
varying vec3 weste;
void vertex() {
	float aT = UV.x;
	vec4 cu = INSTANCE_CUSTOM;
	weste = cu.rgb;
	float geht = cu.a;
	if (aT > 0.5 && geht > 0.0) {
		float bein = step(aT, 2.5), sg = (aT < 1.5 || aT > 3.5) ? 1.0 : -1.0;
		float w = sg * sin(TIME * 9.0 + float(INSTANCE_ID) * 1.7) * (bein > 0.5 ? 0.65 : 0.8);
		float p = bein > 0.5 ? 0.2 : 0.345, c = cos(w), s = sin(w);
		vec2 d = VERTEX.xy - vec2(0.0, p);
		VERTEX.xy = vec2(d.x * c - d.y * s, p + d.x * s + d.y * c);
	}
}
void fragment() {
	ALBEDO = COLOR.rgb * mix(vec3(1.0), weste, UV.y);
	ROUGHNESS = 0.7;
}"
		};
		mesh.SurfaceSetMaterial(0, new ShaderMaterial { Shader = shader });
		arbMM = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseCustomData = true, Mesh = mesh, InstanceCount = 64 };
		arbMM.VisibleInstanceCount = 0;
		AddChild(new MultiMeshInstance3D { Multimesh = arbMM, CustomAabb = new Aabb(new Vector3(-1, -1, -1), new Vector3(N + 2, 20, N + 2)) });
	}

	static readonly Color[] WESTE = { new Color(0xf26a1bff).SrgbToLinear(), new Color(0xe8d21fff).SrgbToLinear(), new Color(0xd8342aff).SrgbToLinear() };

	public void ArbeiterZeichnen(float gross)
	{
		var W = sim.Arb;
		if (arbMM.InstanceCount < W.Count) arbMM.InstanceCount = W.Count + 16;
		arbMM.VisibleInstanceCount = W.Count;
		for (int i = 0; i < W.Count; i++)
		{
			var w = W[i]; int tx = (int)Math.Floor(w.x), ty = (int)Math.Floor(w.y);
			var t = new Transform3D(new Basis(Vector3.Up, (float)w.r).Scaled(new Vector3(gross, gross, gross)), new Vector3((float)w.x, YL(sim.W.Lv(tx, ty)), (float)w.y));
			arbMM.SetInstanceTransform(i, t);
			var c = WESTE[w.typ == "rep" && w.job != 0 ? 2 : w.typ == "bau" && w.job != 0 ? 1 : 0];
			arbMM.SetInstanceCustomData(i, new Color(c.R, c.G, c.B, w.path != null ? 1 : 0));
		}
	}
}
