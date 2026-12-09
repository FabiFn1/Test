// Komplexe, Kennzahlen, Kundenaufträge und SPS-Logik – übertragen aus src/sim/13-betrieb.js.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Schichtwerk;

public sealed class Komplex { public int id, x0, y0, x1, y1; public string name; }
public sealed class Auftrag { public int id, k; public string kunde; public double n, got, lohn, dauer, bis; }
public sealed class Bedingung { public string s = "lager", op = "<"; public int i = -1, x; public double v = 10; }
public sealed class Regel { public Bedingung a = new(), b; public int x; public string t = "aus"; public bool an = true, q; }
public struct Kennz { public int n, df, off; public double a, p, q, oee, hp, sc, aus; }

public sealed partial class Sim
{
	public List<Komplex> Komplexe = new();
	public int KomplexNr;
	public List<Auftrag> Auftraege = new(), Angebote = new();
	double angT;
	int aufId = 1;
	public List<Regel> Sps = new();
	static readonly string[] KUNDEN = { "Nordwerk Logistik", "Elbe Maschinenbau", "Harzer Getriebe", "Rheintal Elektro", "Ostsee Werft", "Alpen Anlagenbau", "Spree Automation", "Weser Stahlhandel" };
	static readonly HashSet<string> ROH = new() { "eisenerz", "kupfererz", "kohle", "stein", "quarz", "bauxit", "rohoel", "schwefel", "uranerz" };

	public bool InKomplex(Ent e, Komplex x) => e.x + e.def.S > x.x0 && e.x <= x.x1 && e.y + e.def.S > x.y0 && e.y <= x.y1;
	public List<Ent> KomplexMaschinen(Komplex x) => machines.Where(e => Wears(e) && (x == null || InKomplex(e, x))).ToList();

	public Kennz Kennzahlen(List<Ent> l)
	{
		double r = 0, w = 0, d = 0, g = 0, b = 0, hp = 0; int df = 0, off = 0;
		foreach (var e in l) { var s = Stats(e); r += s.r; w += s.w; d += s.d; g += s.g; b += s.b; hp += e.hp; if (e.kaputt) df++; if (e.off) off++; }
		double a = r + d > 0 ? r / (r + d) : 1, p = r + w > 0 ? r / (r + w) : 1, q = g + b > 0 ? g / (g + b) : 1, tt = r + w + d;
		return new Kennz { n = l.Count, a = a, p = p, q = q, oee = a * p * q, hp = l.Count > 0 ? hp / l.Count : 1, sc = 1 - q, df = df, off = off, aus = tt > 0 ? g / (tt / Math.Max(1, l.Count)) * 60 : 0 };
	}

	public void KomplexSchalten(int id, bool aus) { var x = Komplexe.FirstOrDefault(q => q.id == id); if (x != null) foreach (var e in KomplexMaschinen(x)) e.off = aus; }

	public void KomplexNeu((int x, int y) a, (int x, int y) c)
	{
		KomplexNr++;
		Komplexe.Add(new Komplex { id = KomplexNr, name = "Komplex " + KomplexNr, x0 = Math.Min(a.x, c.x), y0 = Math.Min(a.y, c.y), x1 = Math.Max(a.x, c.x), y1 = Math.Max(a.y, c.y) });
	}

	// ---------- Kundenaufträge ----------
	void AuftragTakt()
	{
		if (!Fx("Erste Teile")) return;
		for (int i = Auftraege.Count - 1; i >= 0; i--) { var a = Auftraege[i]; if (G.t > a.bis) { Toast($"Auftrag abgelaufen: {a.kunde}. Keine Bezahlung."); Auftraege.RemoveAt(i); } }
		angT += 5;
		if (angT < 60 || Angebote.Count >= 4) return;
		angT = 0;
		var pool = Enumerable.Range(0, Daten.ItemId.Length).Where(k => Daten.Val[k] > 0 && G.total[k] > 0 && Daten.ItemId[k] != "ausschuss" && !ROH.Contains(Daten.ItemId[k])).ToList();
		if (pool.Count == 0) return;
		int it = pool[Zufall.Next(pool.Count)];
		double n = Math.Max(250, Welt.JsRound(Math.Min(80000, G.total[it] * .6 + 300 + G.ms * 150) / 50) * 50);
		double l = Welt.JsRound(n * Daten.Val[it] * (.3 + Zufall.NextDouble() * .2));
		Angebote.Add(new Auftrag { id = aufId++, kunde = KUNDEN[Zufall.Next(KUNDEN.Length)], k = it, n = n, lohn = l, dauer = Math.Max(1800, Math.Min(7200, n * 2)) });
	}

	public void AuftragAn(int id)
	{
		if (Auftraege.Count >= 3) { Toast("Höchstens 3 Aufträge gleichzeitig."); return; }
		var a = Angebote.FirstOrDefault(q => q.id == id); if (a == null) return;
		Angebote.Remove(a); a.bis = G.t + a.dauer; Auftraege.Add(a);
	}

	/// <summary>Auftrag aus dem Lager erfüllen. Rückgabe: Meldung</summary>
	public string AuftragAusliefern(int id)
	{
		var a = Auftraege.FirstOrDefault(q => q.id == id); if (a == null) return "";
		if (G.stock[a.k] < a.n) return $"Im Lager fehlen noch {Math.Ceiling(a.n - G.stock[a.k]):N0} {Daten.ItemName[a.k]}.";
		G.stock[a.k] -= a.n; G.cr += a.lohn; Auftraege.Remove(a);
		return $"Auftrag erfüllt: {a.kunde}, +{a.lohn:N0} Cr";
	}

	public string AuftragAbbrechen(int id)
	{
		var a = Auftraege.FirstOrDefault(q => q.id == id); if (a == null) return "";
		double s = Math.Ceiling(a.lohn * .1); G.cr -= s; Auftraege.Remove(a);
		return $"Auftrag abgebrochen: {a.kunde}. Strafe {s:N0} Cr.";
	}

	// ---------- SPS ----------
	public double Sensor(Bedingung c)
	{
		if (c.s == "lager") return c.i >= 0 ? G.stock[c.i] : 0;
		var x = Komplexe.FirstOrDefault(q => q.id == c.x);
		var l = KomplexMaschinen(x);
		if (c.s == "last") { var n = Zentrale?.net; return n != null && n.gen > 0 ? n.dem / n.gen * 100 : 0; }
		if (c.s == "stoer") return l.Count(e => e.kaputt);
		if (c.s == "zustand") return Kennzahlen(l).hp * 100;
		if (c.s == "oee") return Kennzahlen(l).oee * 100;
		if (c.s == "ausschuss") { int a = Daten.Item["ausschuss"]; double n = 0; foreach (var e in l) n += e.rej + (e.k == "recycler" ? e.inv[a] : 0); return n; }
		return 0;
	}

	static bool Cmp(double a, string o, double b) => o == "<" ? a < b : o == ">" ? a > b : a == b;

	readonly HashSet<int> vorrang = new();
	void SpsRun()
	{
		if (Sps.Count == 0 || !Fx("Kraftwerk")) return;
		var wun = new Dictionary<int, bool>();
		foreach (var r in Sps)
		{
			if (!r.an) { r.q = false; continue; }
			bool v = Cmp(Sensor(r.a), r.a.op, r.a.v);
			if (r.b != null) v = v && Cmp(Sensor(r.b), r.b.op, r.b.v);
			r.q = v;
			if (!wun.ContainsKey(r.x)) wun[r.x] = false;
			if (r.t == "vorrang") { if (v) vorrang.Add(r.x); continue; }
			bool aus = r.t == "aus" ? v : !v;
			if (aus) wun[r.x] = true;
		}
		// Recycling-Vorrang: solange die Bedingung gilt, ruht im Komplex die Frischmaterial-Erzeugung (Bohrer, Öfen …),
		// nur Recycler und Sortierung laufen – aufbereiteter Ausschuss geht vor neuem Material
		foreach (var (x, o) in wun)
		{
			var q = Komplexe.FirstOrDefault(z => z.id == x); if (q == null) continue;
			bool vr = vorrang.Contains(x);
			foreach (var e in KomplexMaschinen(q)) e.off = o || (vr && e.k != "recycler");
		}
		vorrang.Clear();
	}
}
