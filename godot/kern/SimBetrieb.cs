// Betrieb: Verschleiß, Qualität, Wartung, Aufrüsten – übertragen aus src/sim/13-betrieb.js und 45-ersatzteile-nach-schaden.js.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Schichtwerk;

public sealed partial class Sim
{
	/// <summary>Ist die Mechanik freigeschaltet, die mit dem Meilenstein n kommt?</summary>
	public bool Fx(string n) => G.ms > Daten.MsIndex(n);
	public bool Wears(Ent e) => e.def.P > 0 && !Daten.NoWear.Contains(e.k);
	public bool TierFrei(int n) => n == 1 ? Fx("Mechanik") : n == 2 ? Fx("Forschung IV") : true;

	void Fertig(Ent e, Rezept r)
	{
		var st = Stats(e); var T_ = Daten.Tier[e.tier];
		double q = 0;
		if (Fx("Stahl")) { double scr = Daten.Scr.TryGetValue(e.k, out var a) ? a : e.def.As != null && Daten.Scr.TryGetValue(e.def.As, out var b2) ? b2 : 0; q = scr * T_.sc * (1 + 2 * (1 - e.hp)); }
		for (int i = 0; i < r.OutN; i++)
		{
			if (Zufall.NextDouble() < q) { st.b++; e.rej++; if (e.rej > 30) { e.rej = 30; G.lost++; } }
			else { st.g++; e.outq.Add(r.Out); }
		}
	}

	public void Repair(Ent m) { m.hp = 1; m.kaputt = false; m.lm = .7 + Zufall.NextDouble() * .6; m.job = 0; }

	public int RepKosten(Ent m) => Math.Max(1, (int)Math.Ceiling((1 - m.hp) / .25 - 1e-6));

	/// <summary>Reparatur mit Ersatzteilen aus dem Lager: je angefangene 25 % Schaden ein Ersatzteil</summary>
	public int RepMit(Ent m)
	{
		int et = Daten.Item["ersatzteil"], k = RepKosten(m), n = Math.Min(k, (int)Math.Floor(G.stock[et]));
		if (n < 1) return 0;
		G.stock[et] -= n;
		if (n >= k) Repair(m); else { m.hp = Math.Min(1, m.hp + .25 * n); if (m.hp > 0) m.kaputt = false; }
		return n;
	}

	public int Reparieren(System.Collections.Generic.IEnumerable<Ent> list)
	{
		int n = 0, et = Daten.Item["ersatzteil"];
		foreach (var m in list)
		{
			if (!Wears(m) || m.hp > .9) continue;
			if (G.stock[et] < 1) { Toast("Keine Ersatzteile im Lager."); break; }
			G.stock[et]--; Repair(m); n++;
		}
		return n;
	}

	void Station(Ent e, double dt)
	{
		e.st = "ok"; int t = e.tier, cap = new[] { 2, 4, 8 }[t]; double r = new[] { 18, 28, 40 }[t];
		int et = Daten.Item["ersatzteil"];
		e.jobs ??= new();
		for (int i = e.jobs.Count - 1; i >= 0; i--)
		{
			var j = e.jobs[i]; j.t += dt / j.dur;
			if (j.t >= 1)
			{
				var m = E.GetValueOrDefault(j.id);
				if (m != null && G.stock[et] > 0) { RepMit(m); m.job = 0; } else if (m != null) m.job = 0;
				e.jobs.RemoveAt(i);
			}
		}
		e.scan -= dt;
		if (e.scan > 0 || e.jobs.Count >= cap) return;
		e.scan = 2;
		if (G.stock[et] < 1) return;
		double cx = e.x + 1.5, cy = e.y + 1.5;
		foreach (var m in machines)
		{
			if (e.jobs.Count >= cap) break;
			if (!Wears(m) || m.job != 0 || !(m.kaputt || m.hp < .35)) continue;
			double d = Math.Sqrt((m.x - cx) * (m.x - cx) + (m.y - cy) * (m.y - cy));
			if (d > r) continue;
			m.job = e.id; e.jobs.Add(new Wartungsjob { id = m.id, t = 0, dur = d / 10 + 6 });
		}
	}

	(int x, int y, int d) RearT(Ent e) => OutTile(e.k, e.x, e.y, (e.r + 2) % 4);

	double bT, kT, aT;
	void Betrieb(double dt)
	{
		G.t += dt;
		bool on = Fx("Forschung I");
		bT += dt; bool dec = bT >= 30; if (dec) bT = 0;
		int aus = Daten.Item["ausschuss"];
		foreach (var e in machines)
		{
			if (!Wears(e)) continue;
			var st = Stats(e);
			if (e.st == "ok")
			{
				st.r += dt;
				if (on && !e.kaputt)
				{
					e.hp -= dt * e.oc * e.oc / (Daten.Life * Daten.Tier[e.tier].life * e.lm);
					if (e.hp <= 0) { e.hp = 0; e.kaputt = true; G.ausf++; }
				}
			}
			else if (e.st == "defekt" || e.st == "noPower") st.d += dt; else st.w += dt;
			if (e.rej > 0) { var o = RearT(e); if (Give(o.x, o.y, o.d, aus, e.z)) e.rej--; }
			if (dec) { st.r *= .95; st.w *= .95; st.d *= .95; st.g *= .95; st.b *= .95; }
		}
		kT += dt; if (kT >= 1) { kT = 0; SpsRun(); }
		aT += dt; if (aT >= 5) { aT = 0; AuftragTakt(); }
	}

	// SPS-Logik und Kundenaufträge folgen mit der Leitwarte
	void SpsRun() { }
	void AuftragTakt() { }

	public bool TierUp(Ent e)
	{
		int n = e.tier + 1;
		if (n > 2) return false;
		if (!TierFrei(n)) { Toast("Noch nicht freigeschaltet."); return false; }
		var c = Daten.TierKosten[n];
		foreach (var (i, m) in c) if (G.stock[i] < m) { Toast("Material fehlt: " + m + " " + Daten.ItemName[i]); return false; }
		if (G.cr < Daten.TierCr[n]) { Toast("Dafür fehlen Credits."); return false; }
		foreach (var (i, m) in c) G.stock[i] -= m;
		G.cr -= Daten.TierCr[n]; e.tier = n; dirtyK = true;
		return true;
	}
}
