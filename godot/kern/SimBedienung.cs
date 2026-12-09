// Bauen, Abreißen, Fundamente und neues Spiel – übertragen aus den Simulationsteilen von src/ui/19-bedienung.js,
// src/sim/12-zustand.js (fresh) und src/save/32-karten-spielstaende-schwierigkeit-freies-bauen.js.
using System;
using System.Collections.Generic;
using System.Linq;
using static Schichtwerk.Welt;

namespace Schichtwerk;

public sealed class NeuesSpiel { public bool frei; public string schw = "normal"; public int seed; }

public sealed partial class Sim
{
	public bool Afford(string k, int mult = 1)
	{
		if (G.frei) return true;
		foreach (var (i, n) in Daten.K[k].Kosten) if (G.stock[i] < n * mult) return false;
		return true;
	}

	public void Pay(string k, int sg = -1) { if (G.frei) return; foreach (var (i, n) in Daten.K[k].Kosten) G.stock[i] += sg * n; }

	public string KostenText(string k) => string.Join(", ", Daten.K[k].Kosten.Select(q => q.n + " " + Daten.ItemName[q.item]));

	public bool CanPlace(string k, int x, int y)
	{
		int lv = W.Lv(x, y);
		if (lv < 1) return false;
		foreach (var (a, b) in Foot(k, x, y))
		{
			if (a < 0 || b < 0 || a >= N || b >= N) return false;
			if (W.Lv(a, b) != lv) return false;
			var e = At(a, b);
			if (e != null && !(IsBelt(e) && (Daten.K[k].Band || k is "verteiler" or "kreuzung" or "sortierer"))) return false;
		}
		if (k is "bohrer" or "schnellbohrer" or "oelpumpe")
		{
			int n = 0;
			foreach (var (a, b) in ErzFeld(k, x, y)) { int i = b * N + a, o = W.Ore[i]; if (o != 0 && W.Amt[i] > 0 && W.F[i] == 0 && (o == 7) == (k == "oelpumpe")) n++; }
			if (n == 0) return false;
		}
		return true;
	}

	/// <summary>Grund, warum hier nicht gebaut werden kann (für die Meldung)</summary>
	public string PlatzGrund(string k, int x, int y)
	{
		int lv = W.Lv(x, y);
		bool eben = Foot(k, x, y).All(p => W.Lv(p.x, p.y) == lv);
		return lv < 1 ? "Hier ist Wasser. Füll es mit einem Fundament auf." : !eben ? "Der Boden ist hier nicht eben. Bau zuerst ein Fundament." :
			k == "oelpumpe" ? "Ölpumpen gehören auf eine Ölquelle." : k.Contains("bohrer") ? "Bohrer brauchen ein Rohstofffeld unter sich oder direkt daneben." : "Dieser Platz ist belegt.";
	}

	public string Rezeptvorwahl; public string RezeptvorwahlFuer;

	public bool Place(string k, int x, int y, int r, bool quiet = false)
	{
		if (!CanPlace(k, x, y)) { if (!quiet) { Toast(PlatzGrund(k, x, y)); Sfx("fehler"); } return false; }
		var ex = At(x, y);
		if (ex != null && IsBelt(ex))
		{
			if (ex.k == k && ex.r == r) return false;
			if (ex.k == k) { ex.r = r; { var sp = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(ex.it); for (int i = 0; i < sp.Length; i++) sp[i].t = Math.Min(sp[i].t, 1); } dirtyB = true; KachelMerken(x - 1, y - 1, x + 1, y + 1); Relist(); return true; }
		}
		if (!Afford(k)) { if (!quiet) Toast("Nicht genug Material: " + KostenText(k)); return false; }
		Pay(k);
		var it = new List<Teil>(); int br = ex?.r ?? 0;
		if (ex != null) { if ((ex.k == "leitung") == (k == "leitung")) it = ex.it; Pay(ex.k, 1); Del(ex); }
		var e = Add(k, x, y, k == "kreuzung" && ex != null ? (br + 1) % 4 : r);
		if (e.it != null) e.it = it;
		if (!G.frei && Daten.K[k].S >= 2) { e.bau = e.bau0 = Daten.K[k].S * Daten.K[k].S * .9; e.st = "wait"; }
		if (RezeptvorwahlFuer == k) e.rez = Rezeptvorwahl;
		Relist();
		if (!quiet || Daten.K[k].S == 1) Sfx(Daten.K[k].S >= 2 ? "klick" : "klick");
		return true;
	}

	public void Remove(Ent e)
	{
		if (e.k == "zentrale") { Toast("Die Zentrale bleibt stehen."); return; }
		Pay(e.k, 1); Del(e); Relist();
		Sfx("abriss");
	}

	public int FundUp;
	public List<(int x, int y, int c, int ht, bool frei)> FundArea((int x, int y) a, (int x, int y) b)
	{
		int x0 = Math.Min(a.x, b.x), x1 = Math.Max(a.x, b.x), y0 = Math.Min(a.y, b.y), y1 = Math.Max(a.y, b.y);
		var l = new List<(int, int, int, int, bool)>();
		int st = W.Lv(a.x, a.y), ht = Math.Min(7, st + FundUp);
		void Scan() { for (int y = y0; y <= y1 && l.Count < 900; y++) for (int x = x0; x <= x1 && l.Count < 900; x++) { if (x < 0 || y < 0 || x >= N || y >= N) continue; int c = W.Lv(x, y); if (c < ht) l.Add((x, y, c, ht, At(x, y) == null)); } }
		Scan();
		if (l.Count == 0 && FundUp == 0 && st < 7) { ht = st + 1; Scan(); }
		return l;
	}

	public void BuildFund((int x, int y) a, (int x, int y) b)
	{
		int stein = Daten.Item["stein"];
		if (G.frei) G.stock[stein] = Math.Max(G.stock[stein], 100000);
		int n = 0; bool lack = false;
		foreach (var (x, y, c, ht, frei) in FundArea(a, b))
		{
			if (!frei) continue;
			int cost = (ht - c) * 2;
			if (G.stock[stein] < cost) { lack = true; break; }
			G.stock[stein] -= cost; W.F[y * N + x] = (byte)ht; n++; KachelMerken(x, y, x, y);
		}
		if (lack) Toast("Nicht genug Stein für das ganze Fundament.");
		if (n > 0) { dirtyF = dirtyB = dirtyP = true; Relist(); }
	}

	public bool RemoveFund(int x, int y)
	{
		int i = y * N + x;
		if (W.F[i] > W.Ter[i] && At(x, y) == null) { G.stock[Daten.Item["stein"]] += (W.F[i] - W.Ter[i]) * 2; W.F[i] = 0; KachelMerken(x, y, x, y); dirtyF = dirtyB = true; Relist(); return true; }
		return false;
	}

	/// <summary>Freigeschaltete Bauwerke: Grundausstattung plus alles aus erreichten Meilensteinen</summary>
	public List<string> Avail()
	{
		if (G.frei) return Daten.Tools.ToList();
		var u = new HashSet<string> { "band", "mast", "bohrer", "ofen", "generator", "fundament", "strasse" };
		for (int i = 0; i < G.ms && i < Daten.MS.Length; i++) foreach (var k in Daten.MS[i].Neu) u.Add(k);
		return Daten.Tools.Where(u.Contains).ToList();
	}

	void WeltNeu()
	{
		double ef = G.schw == "leicht" ? 2 : G.schw == "schwer" ? .85 : 1;
		W.WeltErz(G.seed, ef);
		MsFaktor = G.schw == "leicht" ? .5 : G.schw == "schwer" ? 1.5 : 1;
	}

	public void Fresh(NeuesSpiel opt = null)
	{
		opt ??= new NeuesSpiel();
		G = new Stand(Daten.ItemId.Length) { frei = opt.frei, schw = opt.schw, seed = opt.seed, tut = opt.frei ? -1 : 0 };
		Zufall.Saat(opt.seed);
		foreach (var (i, n) in Daten.StartLager) G.stock[i] = n;
		WeltNeu();
		E.Clear(); Array.Clear(grid); Array.Clear(gridE); nextId = 1; Array.Clear(W.F);
		W.GenTer(G.seed, G.carve);
		Arb.Clear(); Komplexe = new(); KomplexNr = 0; Auftraege = new(); Angebote = new(); Sps = new();
		int o = OX;
		Add("zentrale", 45 + o, 45 + o, 0); Add("bohrer", 37 + o, 47 + o, 0); Add("band", 39 + o, 47 + o, 0); Add("band", 40 + o, 47 + o, 0);
		Add("ofen", 41 + o, 47 + o, 0); Add("band", 43 + o, 47 + o, 0); Add("band", 44 + o, 47 + o, 0); Add("mast", 40 + o, 45 + o, 0); Add("mast", 36 + o, 45 + o, 0);
		Relist();
		dirtyF = true;
	}
}
