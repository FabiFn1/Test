// Spielstand speichern und laden: Spielstand (G), geänderte Erzmengen, Fundamente und alle Bauwerke mit Inhalt.
// Materialien stehen mit Namen drin (wie in der JavaScript-Fassung), damit der Stand auch nach neuen Materialien lesbar bleibt.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using static Schichtwerk.Welt;

namespace Schichtwerk;

public sealed partial class Sim
{
	public const int SpeicherVersion = 1;

	static JsonObject Mengen(double[] a) { var o = new JsonObject(); for (int i = 0; i < a.Length; i++) if (a[i] != 0) o[Daten.ItemId[i]] = a[i]; return o; }
	static void Mengen(JsonNode n, double[] a) { Array.Clear(a); if (n is JsonObject o) foreach (var (k, v) in o) if (Daten.Item.TryGetValue(k, out int i)) a[i] = v.GetValue<double>(); }
	static JsonArray Liste(IEnumerable<int> l) => new(l.Select(i => (JsonNode)Daten.ItemId[i]).ToArray());
	static List<int> Liste(JsonNode n) => n is JsonArray a ? a.Select(x => Daten.Item.TryGetValue(x.GetValue<string>(), out int i) ? i : -1).Where(i => i >= 0).ToList() : new();

	public string Speichern()
	{
		var g = new JsonObject
		{
			["stock"] = Mengen(G.stock), ["total"] = Mengen(G.total), ["del"] = Mengen(G.del), ["entn"] = Mengen(G.entn),
			["ms"] = G.ms, ["tut"] = G.tut, ["arb"] = G.arb, ["rockets"] = G.rockets, ["seed"] = G.seed, ["zs"] = Zufall.S.ToString(), ["cr"] = G.cr, ["speed"] = G.speed, ["t"] = G.t,
			["lost"] = G.lost, ["ausf"] = G.ausf, ["frei"] = G.frei, ["won2"] = G.won2, ["schw"] = G.schw,
			["getragen"] = G.getragen, ["versand"] = G.versand, ["geliefert"] = G.geliefert, ["zuege"] = G.zuege,
			["carve"] = new JsonArray(G.carve.Select(i => (JsonNode)i).ToArray()),
		};
		var ore = new JsonArray(); for (int i = 0; i < W.Amt.Length; i++) if (W.Amt[i] != W.Amt0[i]) { ore.Add(i); ore.Add(W.Amt[i]); }
		var fund = new JsonArray(); for (int i = 0; i < W.F.Length; i++) if (W.F[i] != 0) { fund.Add(i); fund.Add((int)W.F[i]); }
		var es = new JsonArray();
		foreach (var e in E.Values)
		{
			var o = new JsonObject { ["k"] = e.k, ["x"] = e.x, ["y"] = e.y, ["r"] = e.r, ["oid"] = e.id };
			if (e.it != null && e.it.Count > 0) o["it"] = new JsonArray(e.it.Select(q => (JsonNode)new JsonArray(q.t, Daten.ItemId[q.k])).ToArray());
			if (e.inv != null) { o["inv"] = Mengen(e.inv.Select(v => (double)v).ToArray()); o["out"] = Liste(e.outq); o["prog"] = e.prog; o["burn"] = e.burn; o["hp"] = e.hp; o["lm"] = e.lm; o["st"] = e.st; }
			if (e.rez != null) o["rez"] = e.rez;
			if (e.f >= 0) o["f"] = Daten.ItemId[e.f];
			if (e.link != 0) o["link"] = e.link;
			if (e.launch != null) o["launch"] = e.launch;
			if (e.kaputt) o["kaputt"] = true; if (e.off) o["off"] = true; if (e.auto) o["auto"] = true; if (e.repW) o["repW"] = true;
			if (e.tier > 0) o["tier"] = e.tier; if (e.rej > 0) o["rej"] = e.rej; if (e.oc != 1) o["oc"] = e.oc; if (e.gt != 1) o["gt"] = e.gt;
			if (e.bau > 0) { o["bau"] = e.bau; o["bau0"] = e.bau0; }
			if (e.h >= 0) o["h"] = Daten.ItemId[e.h];
			if (e.zuG || e.zuR || e.zuL) o["zu"] = new JsonObject { ["g"] = e.zuG, ["r"] = e.zuR, ["l"] = e.zuL };
			if (e.prio != null) o["prio"] = e.prio;
			if (e.buf != null && e.buf.Count > 0) o["buf"] = new JsonArray(e.buf.Select(w => (JsonNode)new JsonObject { ["k"] = Daten.ItemId[w.k], ["d"] = w.d, ["t"] = w.t, ["v"] = w.v }).ToArray());
			if (e.lanes != null) o["sl"] = new JsonArray(e.lanes.Select(l => (JsonNode)new JsonArray(l.Select(w => (JsonNode)new JsonObject { ["k"] = Daten.ItemId[w.k], ["d"] = w.d, ["t"] = w.t, ["v"] = w.v }).ToArray())).ToArray());
			if (e.fly != null) o["fly"] = new JsonObject { ["t"] = e.fly.t, ["dur"] = e.fly.dur, ["rein"] = e.fly.rein, ["l"] = Liste(e.fly.l) };
			if (e.zug != null) o["zug"] = new JsonObject { ["t"] = e.zug.t, ["s"] = e.zug.s, ["l"] = Liste(e.zug.l) };
			es.Add(o);
		}
		g["kx"] = new JsonArray(Komplexe.Select(x => (JsonNode)new JsonObject { ["id"] = x.id, ["name"] = x.name, ["x0"] = x.x0, ["y0"] = x.y0, ["x1"] = x.x1, ["y1"] = x.y1 }).ToArray());
		g["kxN"] = KomplexNr;
		JsonObject Auf(Auftrag a) => new() { ["id"] = a.id, ["kunde"] = a.kunde, ["k"] = Daten.ItemId[a.k], ["n"] = a.n, ["got"] = a.got, ["lohn"] = a.lohn, ["dauer"] = a.dauer, ["bis"] = a.bis };
		g["auf"] = new JsonArray(Auftraege.Select(a => (JsonNode)Auf(a)).ToArray());
		g["ang"] = new JsonArray(Angebote.Select(a => (JsonNode)Auf(a)).ToArray());
		JsonObject Bed(Bedingung c) => c == null ? null : new() { ["s"] = c.s, ["i"] = c.i >= 0 ? Daten.ItemId[c.i] : null, ["op"] = c.op, ["v"] = c.v, ["x"] = c.x };
		g["sps"] = new JsonArray(Sps.Select(r => (JsonNode)new JsonObject { ["a"] = Bed(r.a), ["b"] = Bed(r.b), ["x"] = r.x, ["t"] = r.t, ["an"] = r.an }).ToArray());
		return new JsonObject { ["v"] = SpeicherVersion, ["G"] = g, ["ore"] = ore, ["fund"] = fund, ["es"] = es }.ToJsonString();
	}

	public void Laden(string json)
	{
		var s = JsonNode.Parse(json).AsObject();
		var g = s["G"].AsObject();
		double D(string k, double std = 0) => g[k] is JsonValue v ? v.GetValue<double>() : std;
		G = new Stand(Daten.ItemId.Length)
		{
			ms = (int)D("ms"), tut = (int)D("tut", -2), arb = (int)D("arb", 3), rockets = (int)D("rockets"), seed = (int)D("seed"), cr = D("cr", 500), speed = D("speed", 1), t = D("t"),
			lost = D("lost"), ausf = D("ausf"), frei = g["frei"]?.GetValue<bool>() ?? false, won2 = g["won2"]?.GetValue<bool>() ?? false, schw = g["schw"]?.GetValue<string>() ?? "normal",
			getragen = D("getragen"), versand = D("versand"), geliefert = D("geliefert"), zuege = D("zuege"),
			carve = g["carve"] is JsonArray ca ? ca.Select(x => x.GetValue<int>()).ToList() : new(),
		};
		// Zufallszustand: fehlt er (ältere Stände), fest aus der Saat
		if (g["zs"] is JsonValue zv && ulong.TryParse(zv.ToString(), out ulong zs)) Zufall.S = zs; else Zufall.Saat(G.seed);
		Mengen(g["stock"], G.stock); Mengen(g["total"], G.total); Mengen(g["del"], G.del); Mengen(g["entn"], G.entn);
		Komplexe = g["kx"] is JsonArray kx ? kx.Select(x => new Komplex { id = x["id"].GetValue<int>(), name = x["name"]?.GetValue<string>() ?? "Komplex", x0 = x["x0"].GetValue<int>(), y0 = x["y0"].GetValue<int>(), x1 = x["x1"].GetValue<int>(), y1 = x["y1"].GetValue<int>() }).ToList() : new();
		KomplexNr = (int)D("kxN", Komplexe.Count);
		Auftrag Auf(JsonNode a) => new() { id = a["id"].GetValue<int>(), kunde = a["kunde"].GetValue<string>(), k = Daten.Item.GetValueOrDefault(a["k"].GetValue<string>(), 0), n = a["n"].GetValue<double>(), got = a["got"]?.GetValue<double>() ?? 0, lohn = a["lohn"].GetValue<double>(), dauer = a["dauer"].GetValue<double>(), bis = a["bis"]?.GetValue<double>() ?? 0 };
		Auftraege = g["auf"] is JsonArray au ? au.Select(Auf).ToList() : new();
		Angebote = g["ang"] is JsonArray an ? an.Select(Auf).ToList() : new();
		aufId = Auftraege.Concat(Angebote).Select(a => a.id).DefaultIfEmpty(0).Max() + 1;
		Bedingung Bed(JsonNode c) => c == null ? null : new() { s = c["s"]?.GetValue<string>() ?? "lager", op = c["op"]?.GetValue<string>() ?? "<", v = c["v"] is JsonValue vv ? (vv.TryGetValue<double>(out double dv) ? dv : double.TryParse(vv.ToString(), out dv) ? dv : 0) : 0, x = c["x"] is JsonValue xv && xv.TryGetValue<int>(out int xi) ? xi : 0, i = c["i"] is JsonValue iv && Daten.Item.TryGetValue(iv.GetValue<string>(), out int ii) ? ii : -1 };
		Sps = g["sps"] is JsonArray sp ? sp.Select(r => new Regel { a = Bed(r["a"]) ?? new(), b = Bed(r["b"]), x = r["x"] is JsonValue rx && rx.TryGetValue<int>(out int rxi) ? rxi : 0, t = r["t"]?.GetValue<string>() ?? "aus", an = r["an"]?.GetValue<bool>() ?? true }).ToList() : new();
		WeltNeu();
		W.GenTer(G.seed, G.carve);
		Array.Clear(W.F);
		// Spielstände der JavaScript-Fassung: Fundamente und Erzmengen stehen dort in G
		var fundN = s["fund"] ?? g["fund"]; var oreN = s["ore"] ?? g["ore"];
		if (fundN is JsonArray fu) for (int i = 0; i + 1 < fu.Count; i += 2) W.F[fu[i].GetValue<int>()] = (byte)fu[i + 1].GetValue<int>();
		if (oreN is JsonArray or) for (int i = 0; i + 1 < or.Count; i += 2) W.Amt[or[i].GetValue<int>()] = or[i + 1].GetValue<int>();
		W.PatchTotals();
		E.Clear(); Array.Clear(grid); Array.Clear(gridE); nextId = 1; Arb.Clear();
		int maxId = 0;
		foreach (var n in s["es"].AsArray())
		{
			var o = n.AsObject();
			string k = o["k"].GetValue<string>();
			if (!Daten.K.ContainsKey(k)) continue;
			int oid = o["oid"]?.GetValue<int>() ?? 0;
			var e = Add(k, o["x"].GetValue<int>(), o["y"].GetValue<int>(), o["r"].GetValue<int>(), oid > 0 && !E.ContainsKey(oid) ? oid : 0);
			maxId = Math.Max(maxId, e.id);
			double Z(string f, double std = 0) => o[f] is JsonValue v ? v.GetValue<double>() : std;
			int It(string f) => o[f] is JsonValue v && Daten.Item.TryGetValue(v.GetValue<string>(), out int i) ? i : -1;
			if (o["it"] is JsonArray it && e.it != null)
				foreach (var q in it)
				{
					// eigenes Format [t, k], JavaScript-Fassung {t, k}
					var (tq, kq) = q is JsonArray qa ? (qa[0].GetValue<double>(), qa[1].GetValue<string>()) : (q["t"].GetValue<double>(), q["k"].GetValue<string>());
					int i = Daten.Item.GetValueOrDefault(kq, -1); if (i >= 0) e.it.Add(new Teil(tq, i));
				}
			if (e.inv != null)
			{
				var inv = new double[e.inv.Length]; Mengen(o["inv"], inv); for (int i = 0; i < inv.Length; i++) e.inv[i] = (int)inv[i];
				e.outq = Liste(o["out"]); e.prog = Z("prog"); e.burn = Z("burn"); e.hp = Z("hp", 1); e.lm = Z("lm", 1); e.st = o["st"]?.GetValue<string>() ?? "wait";
			}
			e.rez = o["rez"]?.GetValue<string>(); e.f = It("f"); e.h = It("h"); e.link = (int)Z("link");
			if (o["launch"] is JsonValue la) e.launch = la.GetValue<double>();
			e.kaputt = o["kaputt"] != null; e.off = o["off"] != null; e.auto = o["auto"] != null; e.repW = o["repW"] != null;
			e.tier = (int)Z("tier"); e.rej = (int)Z("rej"); e.oc = Z("oc", 1); e.gt = Z("gt", 1); e.bau = Z("bau"); e.bau0 = Z("bau0");
			if (o["zu"] is JsonObject zu) { e.zuG = zu["g"]?.GetValue<bool>() ?? false; e.zuR = zu["r"]?.GetValue<bool>() ?? false; e.zuL = zu["l"]?.GetValue<bool>() ?? false; }
			e.prio = o["prio"]?.GetValue<string>();
			Weiche Wch(JsonNode w) => new() { k = Daten.Item.GetValueOrDefault(w["k"].GetValue<string>(), 0), d = w["d"]?.GetValue<int>() ?? 0, t = w["t"]?.GetValue<double>() ?? 0, v = w["v"]?.GetValue<double>() ?? 0 };
			if (o["buf"] is JsonArray bu && e.buf != null) foreach (var w in bu) e.buf.Add(Wch(w));
			if (o["sl"] is JsonArray sl && e.lanes != null && sl.Count == 2 && sl[0] is JsonArray) for (int a = 0; a < 2 && a < sl.Count; a++) foreach (var w in sl[a].AsArray()) e.lanes[a].Add(Wch(w));
			if (o["fly"] is JsonObject fl) e.fly = new Flug { t = fl["t"].GetValue<double>(), dur = fl["dur"].GetValue<double>(), rein = fl["rein"] is JsonValue rv && (rv.TryGetValue<bool>(out bool rb) ? rb : rv.GetValue<double>() != 0), l = Liste(fl["l"]) };
			if (o["zug"] is JsonObject zg) e.zug = new Zugfahrt { t = zg["t"].GetValue<double>(), s = zg["s"].GetValue<string>(), l = Liste(zg["l"]) };
			if (e.k is "bohrer" or "schnellbohrer" or "oelpumpe") OreInfo(e);
		}
		nextId = Math.Max(nextId, maxId + 1);
		Relist();
		dirtyF = true;
	}
}
