// Versandstation, Güterzüge und Drohnenhafen – übertragen aus src/sim/38-versandstation.js, 33-zuege.js und 12-zustand.js.
using System;
using System.Collections.Generic;
using static Schichtwerk.Welt;

namespace Schichtwerk;

public sealed partial class Sim
{
	static double Hyp(double a, double b) => Math.Sqrt(a * a + b * b);

	List<int> Entnehmen(Ent e, int max)
	{
		var l = new List<int>();
		for (int i = 0; i < e.inv.Length && l.Count < max; i++) while (e.inv[i] > 0 && l.Count < max) { e.inv[i]--; l.Add(i); }
		return l;
	}

	void VersandStep(Ent e, double dt)
	{
		var z = Zentrale;
		if (z == null) { e.st = "wait"; return; }
		int cap = new[] { 10, 20, 30 }[e.tier];
		// Liefern: Ist ein Stoff gewählt, holen die Drohnen ihn aus der Zentrale und die Station gibt ihn am Ausgang ab
		if (e.f >= 0)
		{
			if (e.fly != null)
			{
				e.st = "ok"; e.fly.t += dt / e.fly.dur;
				if (e.fly.t >= 1) { if (e.fly.rein) e.outq.AddRange(e.fly.l); else foreach (var i in e.fly.l) Deliver(i); e.fly = null; }
				return;
			}
			if (e.outq.Count > cap) { e.st = "blocked"; return; }
			int n = (int)Math.Min(cap, Math.Floor(G.stock[e.f]));
			if (n < 1) { e.st = "wait"; return; }
			G.stock[e.f] -= n; G.entn[e.f] += n; G.geliefert += n;
			var l = new List<int>(); for (int i = 0; i < n; i++) l.Add(e.f);
			e.fly = new Flug { t = 0, dur = Hyp(z.x + 3 - e.x - 1, z.y + 3 - e.y - 1) / 14 + 2, l = l, rein = true };
			e.st = "ok"; return;
		}
		if (e.fly != null)
		{
			e.st = "ok"; e.fly.t += dt / e.fly.dur;
			if (e.fly.t >= 1) { foreach (var i in e.fly.l) Deliver(i); G.versand += e.fly.l.Count; e.fly = null; }
			return;
		}
		int m = e.Gesamt();
		if (m == 0) { e.st = "wait"; e.idle = 0; return; }
		e.st = "ok"; e.idle += dt;
		if (m >= cap || e.idle > 3)
		{
			var l = Entnehmen(e, cap); e.idle = 0;
			e.fly = new Flug { t = 0, dur = Hyp(z.x + 3 - e.x - 1, z.y + 3 - e.y - 1) / 14 + 2, l = l };
		}
	}

	void HafenStep(Ent e, double dt)
	{
		if (e.fly != null)
		{
			e.st = "ok"; e.fly.t += dt / e.fly.dur;
			if (e.fly.t >= 1)
			{
				var z = E.GetValueOrDefault(e.link);
				if (z != null && z.outq != null && z.outq.Count < 60) { z.outq.AddRange(e.fly.l); e.fly = null; }
				else { e.fly.t = 1; e.st = "blocked"; }
			}
			return;
		}
		int n = e.Gesamt(); var zz = E.GetValueOrDefault(e.link);
		if (zz != null && n > 0)
		{
			e.idle += dt;
			if (n >= 20 || e.idle > 6)
			{
				var l = Entnehmen(e, 20); e.idle = 0;
				e.fly = new Flug { t = 0, dur = Hyp(zz.x - e.x, zz.y - e.y) / 12 + 3, l = l };
			}
			e.st = "ok";
		}
		else e.st = "wait";
	}

	// ---------- Güterzüge ----------
	public List<(double x, double y)> ZugPfad(Ent a, Ent b)
	{
		var ziel = new HashSet<int>();
		void Rand(Ent e, Action<int, int> f) { int s = e.def.S; for (int i = 0; i < s; i++) { f(e.x - 1, e.y + i); f(e.x + s, e.y + i); f(e.x + i, e.y - 1); f(e.x + i, e.y + s); } }
		bool IstG(int x, int y) { var q = At(x, y); return q != null && q.k == "gleis" && q.z == a.z; }
		Rand(b, (x, y) => { if (IstG(x, y)) ziel.Add(y * N + x); });
		if (ziel.Count == 0) return null;
		var vorg = new Dictionary<int, int>(); var qu = new List<int>();
		Rand(a, (x, y) => { int i = y * N + x; if (IstG(x, y) && !vorg.ContainsKey(i)) { vorg[i] = -1; qu.Add(i); } });
		for (int h = 0; h < qu.Count; h++)
		{
			int i = qu[h];
			if (ziel.Contains(i)) { var p = new List<(double, double)>(); for (int j = i; j != -1; j = vorg[j]) p.Add((j % N + .5, j / N + .5)); p.Reverse(); return p; }
			int x = i % N, y = i / N;
			foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
			{
				int X = x + dx, Y = y + dy, j = Y * N + X;
				if (IstG(X, Y) && !vorg.ContainsKey(j)) { vorg[j] = i; qu.Add(j); }
			}
		}
		return null;
	}

	public List<(double x, double y)> ZugWeg(Ent e)
	{
		if (e.pfadV != Version)
		{
			e.pfadV = Version;
			var z = E.GetValueOrDefault(e.link);
			e.pfadCache = z != null && z.k == "bahnhof" ? ZugPfad(e, z) : null;
		}
		return e.pfadCache as List<(double, double)>;
	}

	void ZugStep(Ent e, double dt)
	{
		var z = E.GetValueOrDefault(e.link); var p = z != null ? ZugWeg(e) : null; var zg = e.zug;
		if (zg == null)
		{
			if (z == null || p == null) { e.st = "wait"; return; }
			int n = e.Gesamt(); e.st = "ok";
			if (n > 0)
			{
				e.idle += dt;
				if (n >= 100 || e.idle > 8) { var l = Entnehmen(e, 100); e.idle = 0; e.zug = new Zugfahrt { t = 0, s = "hin", l = l }; G.zuege++; Sfx("pfiff"); }
			}
			return;
		}
		e.st = "ok";
		if (p == null) { if (zg.s == "hin") foreach (var i in zg.l) e.inv[i]++; e.zug = null; return; }
		int L = p.Count - 1;
		if (zg.s == "hin")
		{
			zg.t = Math.Min(L, zg.t + dt * 5);
			if (zg.t >= L) { if (z.outq.Count < 80) { z.outq.AddRange(zg.l); zg.l = new(); zg.s = "zurueck"; } else e.st = "blocked"; }
		}
		else { zg.t -= dt * 5; if (zg.t <= 0) e.zug = null; }
	}
}
