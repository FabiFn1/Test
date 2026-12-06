// Mitarbeiter: Lohn, Baustellen, Reparaturen und Träger – übertragen aus src/sim/41-mitarbeiter.js und 43-traeger.js.
using System;
using System.Collections.Generic;
using System.Linq;
using static Schichtwerk.Welt;

namespace Schichtwerk;

public sealed class Arbeiter
{
	public double x, y, t, r;
	public int job, pi;
	public string typ = "";
	public List<int> path, last;
}

public sealed partial class Sim
{
	public readonly List<Arbeiter> Arb = new();
	double arbTA, arbTK;
	readonly int[] stamp = new int[N * N], vor = new int[N * N], q = new int[N * N];
	int nr;
	const int Last = 10;

	bool Geh(int x, int y)
	{
		if (x < 0 || y < 0 || x >= N || y >= N || W.Lv(x, y) < 1) return false;
		var e = E.GetValueOrDefault(grid[y * N + x]);
		return e == null || e.def.S == 1;
	}

	public bool IstStr(int x, int y) { var e = At(x, y); return e != null && e.k == "strasse"; }

	/// <summary>Breitensuche zu einem der Zielfelder; Absätze von mehr als einer Ebene sind nicht begehbar</summary>
	List<int> ArbPfad(int sx, int sy, HashSet<int> ziel)
	{
		int n = ++nr, s = sy * N + sx, h = 0, t = 0;
		q[t++] = s; stamp[s] = n; vor[s] = -1;
		while (h < t)
		{
			int i = q[h++];
			if (ziel.Contains(i)) { var p = new List<int>(); for (int j = i; j != -1; j = vor[j]) p.Add(j); p.Reverse(); return p; }
			int x = i % N, y = i / N, l = W.Lv(x, y);
			for (int d = 0; d < 4; d++)
			{
				int X = x + DX[d], Y = y + DY[d], j = Y * N + X;
				if (X < 0 || Y < 0 || X >= N || Y >= N || stamp[j] == n) continue;
				stamp[j] = n;
				if (!Geh(X, Y) || Math.Abs(W.Lv(X, Y) - l) > 1) continue;
				vor[j] = i; q[t++] = j;
			}
		}
		return null;
	}

	HashSet<int> RandFelder(Ent e)
	{
		int s = e.def.S; var z = new HashSet<int>();
		for (int i = -1; i <= s; i++)
			foreach (var (x, y) in new[] { (e.x + i, e.y - 1), (e.x + i, e.y + s), (e.x - 1, e.y + i), (e.x + s, e.y + i) })
				if (Geh(x, y)) z.Add(y * N + x);
		return z;
	}

	(int x, int y) ArbHeim()
	{
		var z = Zentrale;
		if (z == null) return (CX, CX);
		foreach (var (x, y) in new[] { (z.x + 2, z.y + 6), (z.x + 3, z.y + 6), (z.x + 6, z.y + 3), (z.x - 1, z.y + 3), (z.x + 3, z.y - 1) }) if (Geh(x, y)) return (x, y);
		var r = RandFelder(z);
		if (r.Count == 0) return (z.x, z.y + 6);
		int f = r.First(); return (f % N, f / N);
	}

	/// <summary>Einstellen (d &gt; 0) oder entlassen (d &lt; 0). Rückgabe: Fehlermeldung oder leer</summary>
	public string PersonalAendern(int d)
	{
		if (d > 0)
		{
			if (G.arb >= Daten.ArbMax) return "Mehr als " + Daten.ArbMax + " Mitarbeiter gehen nicht.";
			if (G.cr < Daten.ArbPreis) return "Für die Einstellung fehlen Credits.";
			G.cr -= Daten.ArbPreis; G.arb++;
		}
		else if (G.arb > 0) G.arb--;
		return "";
	}

	public void ReparaturAnfordern(Ent e) { if (e != null) e.repW = true; }
	bool ArbBedarf(Ent m) => Wears(m) && !(m.bau > 0) && (m.kaputt || m.hp < .25 || m.repW);

	void ArbStep(double dt)
	{
		// Träger: Sammelstellen mit Inhalt warten; Mitarbeiter mit Auftrag „tragen“ holen ab und liefern in der Zentrale
		foreach (var e in Art("traeger")) if (e.Gesamt() > 0) e.idle += dt;
		var zen = Zentrale;
		foreach (var w in Arb)
		{
			if (w.typ != "trag" || w.job == 0 || w.path != null) continue;
			var e = E.GetValueOrDefault(w.job);
			if (w.last == null)
			{
				if (e == null || e.bau > 0 || e.Gesamt() == 0) { w.job = 0; w.typ = ""; continue; }
				var l = new List<int>();
				for (int i = 0; i < e.inv.Length && l.Count < Last; i++) while (e.inv[i] > 0 && l.Count < Last) { e.inv[i]--; l.Add(i); }
				e.idle = 0;
				var p = zen != null ? ArbPfad((int)Math.Floor(w.x), (int)Math.Floor(w.y), RandFelder(zen)) : null;
				if (p == null) { foreach (var i in l) e.inv[i]++; e.unr = G.t > 0 ? G.t : 1; w.job = 0; w.typ = ""; continue; }
				w.last = l; w.path = p.Count > 1 ? p : null; w.pi = 0;
				if (w.path != null) continue;
			}
			foreach (var i in w.last) Deliver(i);
			G.getragen += w.last.Count; w.last = null; w.job = 0; w.typ = "";
		}

		bool pleite = G.cr < 0; double tempo = pleite ? .4 : 1;
		G.cr = Math.Max(-300, G.cr - G.arb * Daten.ArbLohn / 60 * dt);
		while (Arb.Count < G.arb) { var h = ArbHeim(); Arb.Add(new Arbeiter { x = h.x + .5, y = h.y + .5 }); }
		while (Arb.Count > G.arb)
		{
			int i = Arb.FindIndex(w => w.job == 0); if (i < 0) i = Arb.Count - 1;
			var w = Arb[i]; var m = E.GetValueOrDefault(w.job);
			if (m != null && w.typ == "rep") m.job = 0;
			Arb.RemoveAt(i);
		}
		arbTA += dt; if (arbTA > .5) { arbTA = 0; ArbZuteilen(); }
		arbTK += dt; bool waechst = false;
		foreach (var w in Arb)
		{
			var e = w.job != 0 ? E.GetValueOrDefault(w.job) : null;
			if (w.job != 0 && w.typ != "trag" && (e == null || (w.typ == "bau" && !(e.bau > 0)) || (w.typ == "rep" && !ArbBedarf(e))))
			{
				if (e != null && w.typ == "rep") e.job = 0;
				w.job = 0; w.path = null;
			}
			if (w.path != null)
			{
				int j = w.path[w.pi]; double tx = j % N + .5, ty = j / N + .5, dx = tx - w.x, dy = ty - w.y, d = Math.Sqrt(dx * dx + dy * dy);
				double v = 2.6 * tempo * dt * (IstStr((int)Math.Floor(w.x), (int)Math.Floor(w.y)) ? 1.8 : 1);
				if (d <= v) { w.x = tx; w.y = ty; if (++w.pi >= w.path.Count) w.path = null; }
				else { w.x += dx / d * v; w.y += dy / d * v; w.r = Math.Atan2(-dy, dx); }
				continue;
			}
			if (w.job == 0 || w.typ == "trag") continue;
			if (w.typ == "bau")
			{
				e.bau -= dt * tempo; waechst = true; KachelMerken(e.x, e.y, e.x, e.y);
				if (e.bau <= 0) { e.bau = 0; e.bau0 = 0; e.unr = 0; e.st = "wait"; dirtyK = dirtyP = true; Sfx("bau"); w.job = 0; }
			}
			else
			{
				w.t += dt * tempo;
				if (w.t >= 3) { RepMit(e); e.repW = false; e.job = 0; w.job = 0; }
			}
		}
		if (waechst && arbTK > .35) { arbTK = 0; dirtyK = true; }
	}

	void ArbZuteilen()
	{
		var frei = Arb.Where(w => w.job == 0).ToList();
		if (frei.Count > 0)
		{
			var jobs = new List<(Ent e, string typ)>();
			int et = Daten.Item["ersatzteil"];
			double etFrei = G.stock[et] - Arb.Count(w => w.typ == "rep" && w.job != 0);
			foreach (var e in machines)
			{
				if (e.bau > 0)
				{
					if (e.unr > 0 && G.t - e.unr < 4) continue;
					int mx = e.def.S >= 5 ? 3 : e.def.S >= 3 ? 2 : 1, n = Arb.Count(w => w.job == e.id);
					if (n < mx) jobs.Add((e, "bau"));
				}
				else if (ArbBedarf(e) && e.job == 0 && etFrei > 0)
				{
					if (e.unr > 0 && G.t - e.unr < 4) continue;
					jobs.Add((e, "rep")); etFrei--;
				}
			}
			int suchen = 0;
			foreach (var w in frei)
			{
				if (jobs.Count == 0)
				{
					if (w.path == null)
					{
						var h = ArbHeim();
						if (Math.Abs(w.x - h.x - .5) + Math.Abs(w.y - h.y - .5) > 1.5 && suchen++ < 2)
						{
							var p0 = ArbPfad((int)Math.Floor(w.x), (int)Math.Floor(w.y), new HashSet<int> { h.y * N + h.x });
							if (p0 != null) { w.path = p0; w.pi = 0; } else { w.x = h.x + .5; w.y = h.y + .5; }
						}
					}
					continue;
				}
				if (suchen >= 3) break;
				int bi = 0; double bd = 1e9;
				for (int i = 0; i < jobs.Count; i++) { double d = Math.Abs(jobs[i].e.x - w.x) + Math.Abs(jobs[i].e.y - w.y); if (d < bd) { bd = d; bi = i; } }
				var (e2, typ) = jobs[bi]; suchen++;
				var p = ArbPfad((int)Math.Floor(w.x), (int)Math.Floor(w.y), RandFelder(e2));
				if (p == null) { e2.unr = G.t > 0 ? G.t : 1; jobs.RemoveAt(bi); continue; }
				e2.unr = 0; w.job = e2.id; w.typ = typ; w.path = p.Count > 1 ? p : null; w.pi = 0; w.t = 0;
				if (typ == "rep") e2.job = -1;
				if (typ == "rep" || e2.def.S < 3 || Arb.Count(q2 => q2.job == e2.id) >= (e2.def.S >= 5 ? 3 : 2)) jobs.RemoveAt(bi);
			}
		}
		// Träger zuteilen
		var z = Zentrale;
		if (z == null) return;
		int such = 0;
		foreach (var e in Art("traeger"))
		{
			if (e.bau > 0 || such >= 2) continue;
			int n = e.Gesamt();
			if (n == 0) { e.idle = 0; continue; }
			if (n < Last && e.idle < 6) continue;
			if (e.unr > 0 && G.t - e.unr < 4) continue;
			if (Arb.Count(w => w.job == e.id) >= 3) continue;
			Arbeiter best = null; double bd = 1e9;
			foreach (var w in Arb) { if (w.job != 0 || w.path != null) continue; double d = Math.Abs(e.x - w.x) + Math.Abs(e.y - w.y); if (d < bd) { bd = d; best = w; } }
			if (best == null) break;
			such++;
			var p = ArbPfad((int)Math.Floor(best.x), (int)Math.Floor(best.y), RandFelder(e));
			if (p == null) { e.unr = G.t > 0 ? G.t : 1; continue; }
			e.unr = 0; best.job = e.id; best.typ = "trag"; best.path = p.Count > 1 ? p : null; best.pi = 0; best.last = null;
		}
	}
}
