// Simulation: Zustand, Bauwerke, Strom, Transport und Maschinen – übertragen aus src/sim/12-zustand.js und 52-takt.js.
// Materialien sind Nummern (Daten.Item), sonst folgen Namen und Abläufe der JavaScript-Fassung, damit beide gleich spielen.
using System;
using System.Collections.Generic;
using System.Linq;
using static Schichtwerk.Welt;

namespace Schichtwerk;

/// <summary>SplitMix64: klein, schnell und auf jedem Rechner bitgleich (anders als System.Random ohne Saat)</summary>
public sealed class SimZufall
{
	public ulong S;
	public void Saat(long s) => S = unchecked((ulong)s * 0x9E3779B97F4A7C15UL + 0x632BE59BD9B4E019UL);
	ulong Naechste() { ulong z = S = unchecked(S + 0x9E3779B97F4A7C15UL); z = unchecked((z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL); z = unchecked((z ^ (z >> 27)) * 0x94D049BB133111EBUL); return z ^ (z >> 31); }
	public double NextDouble() => (Naechste() >> 11) * (1.0 / (1UL << 53));
	public int Next(int n) => (int)((Naechste() >> 33) % (ulong)n);
}

/// <summary>Teil auf einem Band: als Struktur, damit die Teile eines Bandes dicht hintereinander im Speicher liegen (schneller als einzelne Objekte)</summary>
public struct Teil { public double t; public int k; public Teil(double t, int k) { this.t = t; this.k = k; } }
public sealed class Weiche { public int k, d; public double t, v; }
public sealed class Netz { public double gen, dem, sat = 1; }
public sealed class Kennzahl { public double r, w, d, g, b; }
public sealed class Flug { public double t, dur; public List<int> l; public bool rein; }
public sealed class Zugfahrt { public double t; public string s; public List<int> l; }
public sealed class Wartungsjob { public int id; public double t, dur; }

public sealed class Ent
{
	public int id, x, y, r, z;
	public string k;
	public Bauwerk def;
	/// <summary>Art als Zahl (schneller als Text vergleichen): siehe Sim.A_*</summary>
	public byte art;
	// Zweiphasiger Schritt (siehe Sim.Step): 1 = Teile schon vorab bewegt, alter Stand in altT; pBew/pAkt = vorab bewegt
	public int pz, pN0, pN1, bi, pFl;
	public bool pBew, pFlGesetzt;
	public double[] altT;
	// Band
	public List<Teil> it;
	public int cv, sl, sch, fl;
	// Verteiler, Sortierer, Kreuzung
	public List<Weiche> buf;
	public List<Weiche>[] lanes;
	public int nx, f = -1;
	public bool zuG, zuR, zuL;
	public string prio;
	// Greifarm
	public double t, gt = 1;
	public int h = -1;
	// Maschine
	public int[] inv;
	public List<int> outq;
	public double prog, burn, oc = 1, hp = 1, lm = 1, idle, scan;
	public string st = "wait", rez;
	public int ore = -1, oreN, mi, tier, rej, link;
	public double pur = 1;
	public bool kaputt, off, repW, auto;
	public int job;            // Reparatur zugeteilt: −1 Mitarbeiter, >0 Wartungsstation
	public Kennzahl s;
	public Netz net;
	public double bau, bau0, unr;
	public double? launch;
	public Flug fly;
	public Zugfahrt zug;
	public List<Wartungsjob> jobs;
	public object pfadCache; public int pfadV = -1;

	public bool Maschine => inv != null;
	public int Gesamt() { int n = 0; if (inv != null) foreach (var q in inv) n += q; return n; }
}

/// <summary>Spielstand (G in der JavaScript-Fassung)</summary>
public sealed class Stand
{
	public double[] stock, total, del, entn;
	public int ms, arb = 3, rockets, seed, tut = -2;
	public double cr = 500, speed = 1, t, lost, ausf;
	public bool frei, won2;
	public string schw;
	public List<int> carve = new();
	public double getragen, versand, geliefert, zuege;

	public Stand(int n) { stock = new double[n]; total = new double[n]; del = new double[n]; entn = new double[n]; }
}

public sealed partial class Sim
{
	public readonly Welt W = new();
	public Stand G;
	public int nextId = 1;
	public readonly Dictionary<int, Ent> E = new();
	public readonly int[] grid = new int[N * N];
	/// <summary>Dasselbe Raster direkt mit den Bauwerken (spart die Suche im Verzeichnis)</summary>
	public readonly Ent[] gridE = new Ent[N * N];
	public const byte A_SONST = 0, A_BAND = 1, A_LEITUNG = 2, A_VERTEILER = 3, A_KREUZUNG = 4, A_GREIFER = 5, A_LANGGREIFER = 6, A_ZENTRALE = 7;
	static byte ArtVon(string k, Bauwerk d) => d.Band ? (k == "leitung" ? A_LEITUNG : A_BAND) : k switch
	{
		"verteiler" or "sortierer" => A_VERTEILER, "kreuzung" => A_KREUZUNG, "greifer" => A_GREIFER,
		"langgreifer" => A_LANGGREIFER, "zentrale" => A_ZENTRALE, _ => A_SONST
	};
	public List<Ent> belts = new(), machines = new(), splits = new(), nodes = new();
	public Dictionary<string, List<Ent>> byKind = new();
	public bool dirtyB = true, dirtyK = true, dirtyP = true, dirtyF = true;
	public List<Netz> nets = new();
	public List<(Ent a, Ent b)> links = new();
	public readonly double[] rate;
	public double[] rateShow;
	public int schritte;
	/// <summary>Zufall der Simulation: fester Startwert aus der Kartensaat, Zustand wird mitgespeichert – gleiche Eingabe, gleicher Verlauf</summary>
	public readonly SimZufall Zufall = new();
	/// <summary>Meldungen an die Oberfläche (Hinweise, Geräusche)</summary>
	public readonly List<(string art, string text)> Meldungen = new();
	public int Version; // steigt bei jeder Änderung der Bauwerksliste (für Darstellung und Wegsuche)
	/// <summary>Darstellungs-Kacheln (64 × 64 Felder), in denen sich etwas geändert hat</summary>
	public readonly HashSet<int> Kacheln = new();
	/// <summary>Dieselben Kacheln für die Natur (Bäume verschwinden unter neuen Bauwerken)</summary>
	public readonly HashSet<int> KachelnNatur = new();
	public void KachelMerken(int x0, int y0, int x1, int y1)
	{
		const int K = 64, NK = N / K;
		for (int y = Math.Max(0, y0) / K; y <= Math.Min(N - 1, y1) / K; y++)
			for (int x = Math.Max(0, x0) / K; x <= Math.Min(N - 1, x1) / K; x++) Kacheln.Add(y * NK + x);
		// Natur hält 4 Felder Abstand zu Bauwerken: auch Nachbarkacheln im Umkreis neu verteilen
		for (int y = Math.Max(0, y0 - 4) / K; y <= Math.Min(N - 1, y1 + 4) / K; y++)
			for (int x = Math.Max(0, x0 - 4) / K; x <= Math.Min(N - 1, x1 + 4) / K; x++) KachelnNatur.Add(y * NK + x);
	}

	readonly int nItems;
	readonly double GAP;
	/// <summary>Schwierigkeit: leicht halbiert, schwer erhöht die Mengen der Meilensteine</summary>
	public double MsFaktor = 1;

	public Sim()
	{
		nItems = Daten.ItemId.Length;
		GAP = Daten.Gap;
		rate = new double[nItems];
		rateShow = new double[nItems];
	}

	public void Toast(string s) => Meldungen.Add(("toast", s));
	public void Sfx(string s) => Meldungen.Add(("sfx", s));
	static int I(string name) => Daten.Item[name];

	// ---------- Bauwerke ----------
	public IEnumerable<(int x, int y)> Foot(string k, int x, int y)
	{
		int s = Daten.K[k].S;
		for (int j = 0; j < s; j++) for (int i = 0; i < s; i++) yield return (x + i, y + j);
	}

	public Ent At(int x, int y) => (uint)x >= N || (uint)y >= N ? null : gridE[y * N + x];
	public static bool IsBelt(Ent e) => e != null && e.def.Band;

	public Ent Add(string k, int x, int y, int r, int id = 0)
	{
		var d = Daten.K[k];
		var e = new Ent { id = id > 0 ? id : nextId++, k = k, def = d, art = ArtVon(k, d), x = x, y = y, r = r, z = W.Lv(x, y) };
		if (d.Band) { e.it = new(); e.cv = 0; }
		else if (k == "verteiler" || k == "sortierer") e.buf = new();
		else if (k == "greifer" || k == "langgreifer") e.t = 0;
		else if (k == "kreuzung") e.lanes = new[] { new List<Weiche>(), new List<Weiche>() };
		else if (d.S > 1 && k != "zentrale") { e.inv = new int[nItems]; e.outq = new(); e.st = "wait"; }
		foreach (var (a, b) in Foot(k, x, y)) { grid[b * N + a] = e.id; gridE[b * N + a] = e; }
		E[e.id] = e;
		KachelMerken(x - 1, y - 1, x + d.S, y + d.S);
		dirtyB = dirtyK = dirtyP = true;
		if (k == "bohrer" || k == "schnellbohrer" || k == "oelpumpe") OreInfo(e);
		return e;
	}

	public void Del(Ent e)
	{
		foreach (var (a, b) in Foot(e.k, e.x, e.y)) { grid[b * N + a] = 0; gridE[b * N + a] = null; }
		E.Remove(e.id);
		KachelMerken(e.x - 1, e.y - 1, e.x + e.def.S, e.y + e.def.S);
		dirtyB = dirtyK = dirtyP = true;
	}

	public void Relist()
	{
		belts = new(); machines = new(); splits = new(); nodes = new(); byKind = new();
		foreach (var e in E.Values)
		{
			if (!byKind.TryGetValue(e.k, out var l)) byKind[e.k] = l = new();
			l.Add(e);
			if (e.def.Band) belts.Add(e);
			else if (e.k is "verteiler" or "kreuzung" or "sortierer" or "greifer" or "langgreifer") splits.Add(e);
			else if (e.k is "mast" or "grossmast" or "zentrale") nodes.Add(e);
			if (e.inv != null) machines.Add(e);
		}
		for (int i = 0; i < belts.Count; i++) { belts[i].bi = i; belts[i].pz = 0; }
		for (int i = 0; i < splits.Count; i++) { splits[i].bi = i; splits[i].pz = 0; }
		Shapes();
		Wire();
		Version++;
	}

	public List<Ent> Art(string k) => byKind.TryGetValue(k, out var l) ? l : new List<Ent>();
	public Ent Zentrale => nodes.FirstOrDefault(n => n.k == "zentrale");

	public (int x, int y, int d) OutTile(Ent e) => OutTile(e.k, e.x, e.y, e.r);
	public static (int x, int y, int d) OutTile(string k, int x, int y, int r)
	{
		int s = Daten.K[k].S, m = (s - 1) >> 1;
		return r == 0 ? (x + s, y + m, 0) : r == 1 ? (x + s - 1 - m, y + s, 1) : r == 2 ? (x - 1, y + s - 1 - m, 2) : (x + m, y - 1, 3);
	}

	public bool Feeds(Ent e, int x, int y, int d)
	{
		if (e == null) return false;
		if (IsBelt(e)) return e.r == d && e.x + DX[d] == x && e.y + DY[d] == y;
		if (e.k is "verteiler" or "kreuzung" or "sortierer") return true;
		if (e.outq != null && e.def.Gen == 0) { var o = OutTile(e); return o.x == x && o.y == y && o.d == d; }
		return false;
	}

	void Shapes()
	{
		foreach (var b in belts)
		{
			int d = b.r, back = (d + 2) % 4;
			int lf = W.Lv(b.x + DX[d], b.y + DY[d]), lb = W.Lv(b.x + DX[back], b.y + DY[back]);
			b.sl = lf == b.z + 1 ? 1 : lb == b.z + 1 ? -1 : 0;
			if (b.sl != 0) { b.cv = 0; continue; }
			bool bk = Feeds(At(b.x + DX[back], b.y + DY[back]), b.x, b.y, d);
			int l = (d + 1) % 4, rr = (d + 3) % 4;
			bool fl = Feeds(At(b.x + DX[l], b.y + DY[l]), b.x, b.y, (l + 2) % 4), fr = Feeds(At(b.x + DX[rr], b.y + DY[rr]), b.x, b.y, (rr + 2) % 4);
			b.cv = bk ? 0 : (fl && !fr ? 1 : fr && !fl ? -1 : 0);
		}
	}

	// ---------- Bohrer ----------
	public List<(int x, int y)> ErzFeld(string k, int x, int y)
	{
		if (k == "oelpumpe") return Foot(k, x, y).ToList();
		int s = Daten.K[k].S; var r = new List<(int, int)>();
		for (int j = -1; j <= s; j++) for (int i = -1; i <= s; i++) { int a = x + i, b = y + j; if (a >= 0 && b >= 0 && a < N && b < N) r.Add((a, b)); }
		return r;
	}

	public void OreInfo(Ent e)
	{
		bool pump = e.k == "oelpumpe";
		var c = new Dictionary<int, int>(); double pu = 0;
		foreach (var (a, b) in ErzFeld(e.k, e.x, e.y))
		{
			int i = b * N + a, o = W.Ore[i];
			if (o != 0 && W.Amt[i] > 0 && (o == 7) == pump && W.F[i] == 0) { c[o] = c.GetValueOrDefault(o) + 1; pu += W.Pur[i]; }
		}
		int best = 0, n = 0;
		foreach (var (o, z) in c.OrderBy(q => q.Key)) if (z > n) { n = z; best = o; }
		e.ore = best;
		e.oreN = pump && n > 0 ? 4 : Math.Min(4, n);
		e.pur = n > 0 ? (pu / (c.ContainsKey(best) ? c.Values.Sum() : 1)) / 2 : 1;
	}

	// ---------- Strom ----------
	bool RangeOK(Ent e, Ent n)
	{
		int r = n.k == "zentrale" ? 6 : n.k == "grossmast" ? 2 : 5, s = e.def.S, ns = n.def.S;
		return e.x < n.x + ns + r && e.x + s > n.x - r && e.y < n.y + ns + r && e.y + s > n.y - r;
	}

	void Wire()
	{
		links.Clear();
		var par = new Dictionary<int, int>();
		foreach (var n in nodes) par[n.id] = n.id;
		int Find(int a) { while (par[a] != a) a = par[a]; return a; }
		for (int i = 0; i < nodes.Count; i++)
			for (int j = i + 1; j < nodes.Count; j++)
			{
				var A = nodes[i]; var B = nodes[j];
				double ax = A.x + A.def.S / 2.0, ay = A.y + A.def.S / 2.0, bx = B.x + B.def.S / 2.0, by = B.y + B.def.S / 2.0;
				bool gm = A.k == "grossmast" && B.k == "grossmast";
				double rn = gm ? 24 : A.k == "zentrale" || B.k == "zentrale" ? 12 : 9.5;
				// Nur Verbindungen zeichnen, die zwei bisher getrennte Netzteile zusammenschließen (sonst entsteht ein Spinnennetz)
				if (Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by)) <= rn) { int fa = Find(A.id), fb = Find(B.id); if (fa != fb) { par[fa] = fb; links.Add((A, B)); } }
			}
		var m = new Dictionary<int, Netz>();
		foreach (var n in nodes) { int r = Find(n.id); if (!m.ContainsKey(r)) m[r] = new Netz(); n.net = m[r]; }
		nets = m.Values.ToList();
		foreach (var e in machines) { e.net = null; foreach (var n in nodes) if (RangeOK(e, n)) { e.net = n.net; break; } }
		dirtyP = false;
	}

	void Power()
	{
		foreach (var n in nets) { n.gen = 0; n.dem = 0; }
		foreach (var n in nodes) if (n.k == "zentrale") n.net.gen += Daten.K["zentrale"].Gen;
		foreach (var e in machines)
		{
			if (e.net == null || e.bau > 0) continue;
			var k = e.def;
			if (k.Burn > 0) { if (e.burn > 0) e.net.gen += k.Gen; }
			else if (e.k == "solar") e.net.gen += k.Gen;
			else if (e.st != "wait" && e.st != "blocked") e.net.dem += k.P * e.oc * e.oc * Daten.Tier[e.tier].pw;
		}
		foreach (var n in nets) n.sat = n.dem > 0 ? Math.Min(1, n.gen / n.dem) : 1;
	}

	// ---------- Transport ----------
	bool Ins(Ent b, int fromDir, int k)
	{
		if ((b.art == A_LEITUNG) != Daten.Fluessig[k]) return false;
		var it = b.it;
		if (fromDir == b.r || b.cv != 0)
		{
			// Hinten anhängen: bei einem vorab bewegten Band zählt der Stand vor der Bewegung (letztes altes Teil);
			// das neue Teil wird zu seiner Zeit nachbewegt
			bool vor = BandVorDran(b);
			if (vor && b.pz == 1 && it.Count == b.pN0) { if (b.altT[b.pN0 - 1] < GAP) return false; }
			else if (it.Count > 0 && it[^1].t < GAP) return false;
			it.Add(new Teil(0, k)); b.sch = 0;
			if (vor) bMerk[b.bi] = 3;
			return true;
		}
		if (BandVorDran(b)) { if (b.pz == 1) Zurueck(b); bMerk[b.bi] = 3; } // seitlich einsortieren: alter Stand komplett zurück
		foreach (var q in it) if (Math.Abs(q.t - .5) < GAP) return false;
		int i = 0; while (i < it.Count && it[i].t > .5) i++;
		it.Insert(i, new Teil(.5, k)); b.sch = 0; return true;
	}

	double GV;
	public bool Give(int x, int y, int d, int k, int h = int.MinValue)
	{
		var e = At(x, y);
		if (e == null) return false;
		if (IsBelt(e))
		{
			if (e.r == (d + 2) % 4) return false;
			if (e.sl != 0 && d != e.r) return false;
			if (h != int.MinValue && h != e.z + (e.sl < 0 && d == e.r ? 1 : 0)) return false;
			return Ins(e, d, k);
		}
		if (h != int.MinValue && h != e.z) return false;
		if (e.art == A_VERTEILER)
		{
			var l = e.buf; bool vor = WeicheVorDran(e);
			double letzt = vor && e.pz == 1 && l.Count == e.pN0 ? e.altT[e.pN0 - 1] : l.Count > 0 ? l[^1].t : 1;
			if (l.Count >= 4 || (l.Count > 0 && letzt < GAP)) return false;
			l.Add(new Weiche { k = k, d = d, t = 0, v = GV > 0 ? GV : 1.6 }); e.sch = 0;
			if (vor) sMerk[e.bi] = 3;
			return true;
		}
		if (e.art == A_KREUZUNG)
		{
			var l = e.lanes[d % 2]; int vorN = d % 2 == 0 ? e.pN0 : e.pN1; bool vor = WeicheVorDran(e);
			double letzt = vor && e.pz == 1 && l.Count == vorN && vorN > 0 ? e.altT[(d % 2 == 0 ? 0 : e.pN0) + vorN - 1] : l.Count > 0 ? l[^1].t : 1;
			if (l.Count > 0 && letzt < GAP) return false;
			l.Add(new Weiche { k = k, d = d, t = 0, v = GV }); e.sch = 0;
			if (vor) sMerk[e.bi] = 3;
			return true;
		}
		if (e.art == A_ZENTRALE) { Deliver(k); return true; }
		if (e.inv != null) return Accept(e, k);
		return false;
	}

	void Mine(Ent e)
	{
		int k = Daten.Item[ORES[e.ore]];
		if (e.k == "oelpumpe") { e.outq.Add(k); return; }
		var f = ErzFeld(e.k, e.x, e.y);
		for (int q = 0; q < f.Count; q++)
		{
			e.mi = (e.mi + 1) % f.Count;
			int i = f[e.mi].y * N + f[e.mi].x;
			if (W.Ore[i] == e.ore && W.Amt[i] > 0 && W.F[i] == 0)
			{
				W.Amt[i]--; AmtGeaendert?.Invoke(i); W.PT[W.Pid[i]] = W.PT.GetValueOrDefault(W.Pid[i]) - 1;
				e.outq.Add(k); Stats(e).g++;
				if (W.Amt[i] == 0) { OreInfo(e); dirtyK = true; }
				return;
			}
		}
		OreInfo(e);
	}
	public Action<int> AmtGeaendert;

	bool Accept(Ent e, int k)
	{
		if (e.bau > 0) return false;
		switch (e.k)
		{
			case "lagerkiste": if (e.Gesamt() >= 200) return false; e.inv[k]++; return true;
			case "traeger": if (e.Gesamt() >= 40) return false; e.inv[k]++; return true;
			case "versand": if (e.f >= 0 || e.Gesamt() >= 60) return false; e.inv[k]++; return true;
			case "bahnhof": if (e.link == 0 || e.Gesamt() >= 200) return false; e.inv[k]++; return true;
			case "drohnenhafen": if (e.link == 0 || e.Gesamt() >= 40) return false; e.inv[k]++; return true;
			case "raketensilo":
				int rt = I("raketenteil");
				if (k != rt || e.inv[rt] >= Daten.Silo || e.launch != null) return false;
				e.inv[rt]++; return true;
		}
		if (e.def.Burn > 0)
		{
			int fu = I(e.def.Fuel ?? "kohle");
			if (k != fu || e.inv[fu] >= 4) return false;
			e.inv[fu]++; return true;
		}
		string bas = Daten.Basis(e.k);
		if (!Daten.RezeptBauwerke.Contains(bas)) return false;
		if (e.rez == null)
		{
			var c = Daten.Rez.Values.FirstOrDefault(r => r.B == bas && r.InMenge(k) > 0);
			if (c == null) return false;
			e.rez = c.Id;
		}
		var rz = Daten.Rez[e.rez];
		int n = rz.InMenge(k);
		if (n == 0) return false;
		int cap = Math.Max(n * 3, 4);
		if (e.inv[k] >= cap) return false;
		e.inv[k]++; return true;
	}

	public void Deliver(int k)
	{
		if (k == I("ausschuss")) { G.cr += 1; return; }
		if (G.entn[k] > 0) { G.entn[k]--; G.stock[k]++; return; }
		G.cr += (Daten.Val[k] > 0 ? Daten.Val[k] : .5) * .1;
		G.stock[k]++; G.total[k]++; rate[k]++;
		if (G.ms < Daten.MS.Length && Daten.MS[G.ms].Need.Any(q => q.item == k)) G.del[k]++;
		CheckMS();
	}

	public int Need(int ms, int item)
	{
		foreach (var q in Daten.MS[ms].Need) if (q.item == item) return Math.Max(1, (int)JsRound(q.n * MsFaktor));
		return 0;
	}

	void CheckMS()
	{
		if (G.ms >= Daten.MS.Length) return;
		var m = Daten.MS[G.ms];
		foreach (var q in m.Need) if (G.del[q.item] < Need(G.ms, q.item)) return;
		G.ms++; Array.Clear(G.del);
		double pr = 150 + 50 * G.ms; G.cr += pr;
		Toast("Meilenstein geschafft: " + m.Name + " · Prämie " + pr + " Cr" + (m.Neu.Length > 0 ? " · Neu: " + string.Join(", ", m.Neu.Select(u => Daten.K[u].Name)) : ""));
		Meldungen.Add(("meilenstein", m.Name)); Sfx("kasse");
		if (G.ms >= Daten.MS.Length && !G.won2) { G.won2 = true; Meldungen.Add(("ende", "")); }
	}

	public Kennzahl Stats(Ent e) => e.s ??= new Kennzahl();

	// ---------- Takt ----------
	double rest, pwT, trick, rateT;
	public double Rest => rest;
	readonly List<double[]> rateH = new();
	public const double Hz = 30, Schritt = 1 / Hz;

	public void Takt(double dt)
	{
		double sdt = dt * G.speed;
		if (sdt > 0)
		{
			rest += sdt; int n = 0;
			while (rest >= Schritt && n < 3) { Step(Schritt); rest -= Schritt; n++; }
			if (n == 3 && rest >= Schritt) rest = 0;
			schritte += n;
		}
		pwT += dt; if (pwT > .25) { pwT = 0; Power(); }
		// Notreserve: Ohne Eisenplatten kommt alle 3 Sekunden eine dazu, bis 30 im Lager liegen
		trick += dt * G.speed; if (trick > 3) { trick = 0; int ep = I("eisenplatte"); if (G.stock[ep] < 30) G.stock[ep]++; }
		// Liefermengen je Minute aus den letzten 60 Sekunden
		rateT += dt;
		if (rateT >= 10)
		{
			rateT = 0; rateH.Add((double[])rate.Clone()); Array.Clear(rate);
			if (rateH.Count > 6) rateH.RemoveAt(0);
			var s = new double[nItems]; foreach (var r in rateH) for (int i = 0; i < nItems; i++) s[i] += r[i];
			double f = 60.0 / (rateH.Count * 10); for (int i = 0; i < nItems; i++) s[i] = JsRound(s[i] * f);
			rateShow = s;
		}
	}

	public readonly double[] Zeiten = new double[8]; // Bänder, Weichen, Maschinen, Betrieb, Mitarbeiter (ms, gleitend)
	static double Ms(long t0) => (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;

	public void Step(double dt)
	{
		if (dirtyP) Relist();
		long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
		// Gestaute Bänder ruhen ein paar Schritte (sch), statt jeden Schritt vergeblich weiterzugeben. Ein neues Teil weckt das Band sofort.
		// Zwei Phasen, bitgenau wie der einfache Durchlauf in Listenreihenfolge:
		// 1) parallel: jedes wache Band bewegt nur seine eigenen Teile (alter Stand wird gemerkt).
		// 2) der Reihe nach: Übergaben an der Bandspitze. Bekommt ein Band ein Teil, bevor es an der Reihe ist,
		//    wird es auf den alten Stand zurückgesetzt (Zurueck) und zu seiner Zeit wie bisher einzeln gerechnet.
		int B = belts.Count;
		if (bMerk.Length < B) bMerk = new byte[B * 2];
		if (Parallel) System.Threading.Tasks.Parallel.For(0, Teilstuecke(B), p => { var (a, z) = Stueck(p, B); for (int i = a; i < z; i++) bMerk[i] = BandVorab(belts[i], dt); });
		else for (int i = 0; i < B; i++) { belts[i].pz = 0; bMerk[i] = 3; }
		Zeiten[5] = Zeiten[5] * .9 + Ms(t0) * .1;
		for (int i = 0; i < B; i++)
		{
			if (bMerk[i] == 0) continue; // nichts zu übergeben und nicht berührt: fertig
			Zaehl[0]++;
			curB = i;
			var b = belts[i];
			var it = b.it;
			bool bew;
			if (b.pz == 1)
			{
				b.pz = 0; bew = b.pBew;
				if (it.Count > b.pN0 && BandBewegen(b, b.def.V * dt, b.pN0)) bew = true; // inzwischen angehängte Teile
			}
			else
			{
				if (it.Count == 0) continue;
				if (b.sch > 0) { b.sch--; continue; }
				bew = BandBewegen(b, b.def.V * dt);
			}
			if (it[0].t >= 1)
			{
				GV = b.def.V; Zaehl[1]++;
				if (Give(b.x + DX[b.r], b.y + DY[b.r], b.r, it[0].k, b.z + (b.sl > 0 ? 1 : 0))) { it.RemoveAt(0); b.fl = 0; Zaehl[2]++; }
				else if (!bew) { b.fl = Math.Min(6, b.fl + 1); b.sch = b.fl; }
				GV = 0;
			}
		}
		curB = int.MaxValue;
		Zeiten[0] = Zeiten[0] * .9 + Ms(t0) * .1; t0 = System.Diagnostics.Stopwatch.GetTimestamp();
		int S = splits.Count;
		if (sMerk.Length < S) sMerk = new byte[S * 2];
		if (Parallel) System.Threading.Tasks.Parallel.For(0, Teilstuecke(S), p => { var (a, z) = Stueck(p, S); for (int i = a; i < z; i++) sMerk[i] = WeicheVorab(splits[i], dt); });
		else for (int i = 0; i < S; i++) { splits[i].pz = 0; sMerk[i] = 3; }
		for (int i = 0; i < S; i++) { if (sMerk[i] == 0) continue; Zaehl[3]++; curS = i; StepWeiche(splits[i], dt); }
		curS = int.MaxValue;
		Zeiten[1] = Zeiten[1] * .9 + Ms(t0) * .1; t0 = System.Diagnostics.Stopwatch.GetTimestamp();
		foreach (var e in machines) StepMaschine(e, dt);
		Zeiten[2] = Zeiten[2] * .9 + Ms(t0) * .1; t0 = System.Diagnostics.Stopwatch.GetTimestamp();
		Betrieb(dt);
		Zeiten[3] = Zeiten[3] * .9 + Ms(t0) * .1; t0 = System.Diagnostics.Stopwatch.GetTimestamp();
		ArbStep(dt);
		Zeiten[4] = Zeiten[4] * .9 + Ms(t0) * .1;
	}

	/// <summary>Vorab-Phase parallel rechnen (aus = alles strikt der Reihe nach, für den Vergleich in der Prüfung)</summary>
	public bool Parallel = true;
	public readonly long[] Zaehl = new long[8];
	static int Teilstuecke(int n) => Math.Max(1, Math.Min(64, n / 512));
	static (int, int) Stueck(int p, int n) { int s = Teilstuecke(n); return ((int)((long)n * p / s), (int)((long)n * (p + 1) / s)); }

	static bool BandBewegen(Ent b, double v, int ab = 0)
	{
		var sp = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(b.it);
		bool bew = false; double mx = ab > 0 ? sp[ab - 1].t - Daten.Gap : 1;
		for (int i = ab; i < sp.Length; i++)
		{
			ref var q = ref sp[i];
			if (q.t < mx) { q.t = Math.Min(q.t + v, mx); bew = true; }
			mx = q.t - Daten.Gap;
		}
		return bew;
	}

	static double[] Platz(Ent e, int n) { if (e.altT == null || e.altT.Length < n) e.altT = new double[Math.Max(8, n * 2)]; return e.altT; }

	// Merker je Band/Weiche für den Schritt: 0 = fertig (nichts zu tun), sonst in Phase 2 der Reihe nach verbuchen
	byte[] bMerk = Array.Empty<byte>(), sMerk = Array.Empty<byte>();
	int curB = int.MaxValue, curS = int.MaxValue; // wer in Phase 2 gerade dran ist (danach: alle durch)
	bool BandVorDran(Ent b) => b.bi > curB && b.bi < belts.Count && belts[b.bi] == b;
	bool WeicheVorDran(Ent e) => e.bi > curS && e.bi < splits.Count && splits[e.bi] == e;

	static byte BandVorab(Ent b, double dt)
	{
		var it = b.it; int n = it.Count;
		b.pz = 0;
		if (n == 0) return 0;
		if (b.sch > 0) { b.sch--; return 0; }
		var alt = Platz(b, n); for (int i = 0; i < n; i++) alt[i] = it[i].t;
		b.pN0 = n; b.pBew = BandBewegen(b, b.def.V * dt); b.pz = 1;
		return (byte)(it[0].t >= 1 ? 1 : 0);
	}

	static bool WeicheBewegen(List<Weiche> l, double dt, bool kreuzung, int ab = 0)
	{
		bool akt = false;
		for (int i = ab; i < l.Count; i++)
		{
			var w = l[i]; double mx = i > 0 ? l[i - 1].t - Daten.Gap : 1;
			if (kreuzung) { if (w.t < mx) { w.t = Math.Min(w.t + Math.Max(2.4, w.v) * dt, mx); akt = true; } }
			else { double a = w.t; w.t = Math.Min(a + (w.v > 0 ? w.v : 1.6) * dt, Math.Max(a, mx)); if (w.t != a) akt = true; }
		}
		return akt;
	}

	static byte WeicheVorab(Ent e, double dt)
	{
		e.pz = 0; e.pFlGesetzt = false;
		if (e.sch > 0) { e.sch--; return 0; }
		bool geben;
		if (e.art == A_VERTEILER)
		{
			int n = e.buf.Count; if (n == 0) return 0;
			var alt = Platz(e, n); for (int i = 0; i < n; i++) alt[i] = e.buf[i].t;
			e.pN0 = n; e.pBew = WeicheBewegen(e.buf, dt, false); e.pz = 1;
			geben = e.buf[0].t >= 1;
		}
		else if (e.art == A_KREUZUNG)
		{
			int n0 = e.lanes[0].Count, n1 = e.lanes[1].Count; if (n0 + n1 == 0) return 0;
			var alt = Platz(e, n0 + n1);
			for (int i = 0; i < n0; i++) alt[i] = e.lanes[0][i].t;
			for (int i = 0; i < n1; i++) alt[n0 + i] = e.lanes[1][i].t;
			e.pN0 = n0; e.pN1 = n1; e.pz = 1;
			e.pBew = WeicheBewegen(e.lanes[0], dt, true) | WeicheBewegen(e.lanes[1], dt, true);
			geben = (n0 > 0 && e.lanes[0][0].t >= 1) || (n1 > 0 && e.lanes[1][0].t >= 1);
		}
		else return 3; // Greifer: immer der Reihe nach
		if (geben) return 1;
		// Nichts abzugeben: Ruhezähler schon hier wie am Ende von StepWeiche (alter Wert gemerkt, falls die Weiche noch etwas bekommt)
		e.pFl = e.fl; e.pFlGesetzt = true;
		if (e.pBew) e.fl = 0; else { e.fl = Math.Min(6, e.fl + 1); e.sch = e.fl; }
		return 0;
	}

	/// <summary>Ein vorab bewegtes Band oder eine Weiche wird berührt, bevor es an der Reihe ist: alten Stand zurück</summary>
	void Zurueck(Ent e)
	{
		e.pz = 0; var alt = e.altT;
		if (e.it != null && e.buf == null && e.lanes == null) bMerk[e.bi] = 3; else sMerk[e.bi] = 3;
		if (e.it != null && e.buf == null && e.lanes == null) { var sp = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(e.it); for (int i = 0; i < e.pN0; i++) sp[i].t = alt[i]; return; }
		if (e.art == A_VERTEILER) { for (int i = 0; i < e.pN0; i++) e.buf[i].t = alt[i]; return; }
		for (int i = 0; i < e.pN0; i++) e.lanes[0][i].t = alt[i];
		for (int i = 0; i < e.pN1; i++) e.lanes[1][i].t = alt[e.pN0 + i];
	}

	readonly List<int> dsPuffer = new(3);
	void StepWeiche(Ent e, double dt)
	{
		if (e.pz == 1 && e.pFlGesetzt) { e.fl = e.pFl; e.pFlGesetzt = false; } // Ruhezähler aus Phase 1 zurück: jetzt wird ganz verbucht
		if (e.sch > 0) { e.sch--; return; }
		bool akt = false;
		if (e.art == A_VERTEILER)
		{
			if (e.pz == 1) { e.pz = 0; akt = e.pBew; if (e.buf.Count > e.pN0 && WeicheBewegen(e.buf, dt, false, e.pN0)) akt = true; }
			else { if (e.buf.Count == 0) return; akt = WeicheBewegen(e.buf, dt, false); }
			if (e.buf.Count > 0 && e.buf[0].t >= 1)
			{
				var q = e.buf[0]; GV = q.v > 0 ? q.v : 1.6;
				var ds = dsPuffer; ds.Clear();
				bool fertigAbgegeben = false;
				if (e.f >= 0) { if (q.k == e.f) ds.Add(q.d); else { ds.Add((q.d + 1) % 4); ds.Add((q.d + 3) % 4); } }
				else
				{
					if (!e.zuG) ds.Add(q.d); if (!e.zuR) ds.Add((q.d + 1) % 4); if (!e.zuL) ds.Add((q.d + 3) % 4);
					bool prioZu = e.prio == "g" ? e.zuG : e.prio == "r" ? e.zuR : e.prio == "l" ? e.zuL : true;
					if (e.prio != null && !prioZu)
					{
						int pd = e.prio == "g" ? q.d : e.prio == "r" ? (q.d + 1) % 4 : (q.d + 3) % 4;
						if (Give(e.x + DX[pd], e.y + DY[pd], pd, q.k, e.z)) { e.buf.RemoveAt(0); e.fl = 0; fertigAbgegeben = true; }
						else { ds.Remove(pd); if (ds.Count == 0) fertigAbgegeben = true; }
					}
				}
				if (!fertigAbgegeben)
					for (int i = 0; i < ds.Count; i++)
					{
						int d = ds[(e.nx + i) % ds.Count];
						if (Give(e.x + DX[d], e.y + DY[d], d, q.k, e.z)) { e.buf.RemoveAt(0); e.nx = (e.nx + i + 1) % 3; akt = true; break; }
					}
				GV = 0;
				if (fertigAbgegeben) return;
			}
			if (akt) e.fl = 0; else { e.fl = Math.Min(6, e.fl + 1); e.sch = e.fl; }
		}
		else if (e.art is A_GREIFER or A_LANGGREIFER)
		{
			e.t += dt;
			if (e.t < .55 * e.gt) return;
			int d = e.r, R = e.art == A_LANGGREIFER ? 2 : 1;
			if (e.h < 0)
			{
				var s = At(e.x - DX[d] * R, e.y - DY[d] * R);
				if (s != null && s.z == e.z)
				{
					if (s.art == A_LEITUNG) { }
					else if (IsBelt(s))
					{
						if (e.f >= 0) { int j = -1; for (int q = 0; q < s.it.Count; q++) if (s.it[q].k == e.f && s.it[q].t > .2) { j = q; break; } if (j >= 0) { e.h = s.it[j].k; s.it.RemoveAt(j); } }
						else if (s.it.Count > 0 && s.it[0].t > .55) { e.h = s.it[0].k; s.it.RemoveAt(0); }
					}
					else if (s.k == "lagerkiste") { for (int i = 0; i < nItems; i++) if (s.inv[i] > 0 && (e.f < 0 || i == e.f)) { s.inv[i]--; e.h = i; break; } }
					else if (s.k == "zentrale") { if (e.f >= 0 && G.stock[e.f] >= 1) { G.stock[e.f]--; e.h = e.f; G.entn[e.f]++; } }
					else if (s.outq != null && s.outq.Count > 0 && s.def.Gen == 0)
					{
						if (e.f < 0) { e.h = s.outq[0]; s.outq.RemoveAt(0); }
						else { int j = s.outq.IndexOf(e.f); if (j >= 0) { e.h = s.outq[j]; s.outq.RemoveAt(j); } }
					}
				}
			}
			if (e.h >= 0 && Give(e.x + DX[d] * R, e.y + DY[d] * R, d, e.h, e.z)) { e.h = -1; e.t = 0; }
		}
		else // Kreuzung
		{
			bool vorab = e.pz == 1;
			if (vorab) { e.pz = 0; akt = e.pBew; }
			else if (e.lanes[0].Count == 0 && e.lanes[1].Count == 0) return;
			for (int a = 0; a < 2; a++)
			{
				var l = e.lanes[a];
				if (!vorab) { if (WeicheBewegen(l, dt, true)) akt = true; }
				else { int n = a == 0 ? e.pN0 : e.pN1; if (l.Count > n && WeicheBewegen(l, dt, true, n)) akt = true; }
				if (l.Count > 0 && l[0].t >= 1)
				{
					var q = l[0]; GV = Math.Max(2.4, q.v);
					if (Give(e.x + DX[q.d], e.y + DY[q.d], q.d, q.k, e.z)) { l.RemoveAt(0); akt = true; }
					GV = 0;
				}
			}
			if (akt) e.fl = 0; else { e.fl = Math.Min(6, e.fl + 1); e.sch = e.fl; }
		}
	}

	public static double TS(Ent e) => e.oc * Daten.Tier[e.tier].sp;

	void StepMaschine(Ent e, double dt)
	{
		if (e.bau > 0) { e.st = "wait"; return; }
		var k = e.def; double sat = e.net?.sat ?? 0;
		if (e.k == "solar") { e.st = e.net != null ? "ok" : "noPower"; return; }
		if (k.Burn > 0)
		{
			if (e.burn > 0) e.burn -= dt;
			int fu = I(k.Fuel ?? "kohle");
			if (e.burn <= 0 && e.inv[fu] > 0) { e.inv[fu]--; e.burn = k.Burn; }
			e.st = e.net == null ? "noPower" : e.burn > 0 ? "ok" : "wait";
			return;
		}
		if (e.outq.Count > 0) { var o = OutTile(e); if (Give(o.x, o.y, o.d, e.outq[0], e.z)) e.outq.RemoveAt(0); }
		if (e.k == "traeger") { e.st = e.Gesamt() > 0 ? "ok" : "wait"; return; }
		if (e.k == "lagerkiste") { e.st = "ok"; if (e.outq.Count == 0) for (int i = 0; i < nItems; i++) if (e.inv[i] > 0) { e.inv[i]--; e.outq.Add(i); break; } return; }
		if (e.net == null || sat <= 0) { e.st = "noPower"; return; }
		if (e.off || e.kaputt) { e.st = e.kaputt ? "defekt" : "off"; return; }
		switch (e.k)
		{
			case "wartungsstation": Station(e, dt); return;
			case "raketensilo": SiloStep(e, dt); return;
			case "versand": VersandStep(e, dt); return;
			case "bahnhof": ZugStep(e, dt); return;
			case "drohnenhafen": HafenStep(e, dt); return;
		}
		if (e.k is "bohrer" or "schnellbohrer" or "oelpumpe")
		{
			if (e.ore <= 0) { e.st = "wait"; return; }
			if (e.outq.Count >= 3) { e.st = "blocked"; return; }
			e.st = "ok"; e.prog += dt * sat * TS(e) * e.oreN / 4.0 * e.pur;
			if (e.prog >= k.T) { e.prog = 0; Mine(e); }
			return;
		}
		if (e.rez == null) { e.st = "wait"; return; }
		var r = Daten.Rez[e.rez];
		if (e.prog <= 0)
		{
			if (e.outq.Count >= 4) { e.st = "blocked"; return; }
			foreach (var q in r.In) if (e.inv[q.item] < q.n) { e.st = "wait"; return; }
			foreach (var q in r.In) e.inv[q.item] -= q.n;
			e.prog = 1e-6;
		}
		e.st = "ok"; e.prog += dt * sat * TS(e) * k.Sp;
		if (e.prog >= r.T) { e.prog = 0; Fertig(e, r); }
	}

	void SiloStep(Ent e, double dt)
	{
		int rt = I("raketenteil");
		if (e.launch != null)
		{
			e.st = "ok"; e.launch += dt;
			if (e.launch >= 22) { e.launch = null; G.rockets++; Deliver(I("rakete")); Toast("Rakete im All. Starts bisher: " + G.rockets); }
			return;
		}
		bool voll = e.inv[rt] >= Daten.Silo; e.st = voll ? "ok" : "wait";
		// Automatikstart: ist das Silo voll und hat Strom, hebt die Rakete von selbst ab
		if (voll && e.auto && e.net != null && e.net.sat >= .5) { e.inv[rt] = 0; e.launch = 0; }
	}

	public void RaketeStarten(Ent e) { if (e == null || e.k != "raketensilo" || e.launch != null) return; e.inv[I("raketenteil")] = 0; e.launch = 0; }
}
