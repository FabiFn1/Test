// Prüft die Godot-Fassung gegen die Prüfwerte der JavaScript-Simulation (daten/pruefwerte.json, erzeugt von scripts/godot-daten.js).
// Aufruf: godot --headless --path godot -- --pruefung
using System;
using Godot;

namespace Schichtwerk;

public static class Pruefung
{
	static int fehler;

	static void Pruefe(string name, object ist, object soll)
	{
		bool ok = Equals(ist, soll) || ist.ToString() == soll.ToString();
		GD.Print(ok ? "OK     " : "FEHLER ", name, ": ", ist, ok ? "" : " (erwartet " + soll + ")");
		if (!ok) fehler++;
	}

	static long Summe<T>(T[] a) where T : IConvertible
	{
		long s = 0;
		for (int i = 0; i < a.Length; i++) s = (s + a[i].ToInt64(null) * ((i % 9973) + 1)) % 2147483647;
		return s;
	}

	public static int Lauf()
	{
		var p = Json.ParseString(FileAccess.GetFileAsString("res://daten/pruefwerte.json")).AsGodotDictionary();
		var k = p["karte"].AsGodotDictionary();
		var t0 = Time.GetTicksMsec();
		var w = new Welt();
		w.WeltErz(0, 1);
		GD.Print("Erzfelder in ", Time.GetTicksMsec() - t0, " ms");
		Pruefe("Zahl der Erzfelder", w.Patches.Count, (int)k["felder"]);
		Pruefe("Erzsorten", Summe(w.Ore), (long)k["ore"]);
		Pruefe("Reinheit", Summe(w.Pur), (long)k["pur"]);
		Pruefe("Erzmengen", Summe(w.Amt), (long)k["amt"]);
		t0 = Time.GetTicksMsec();
		w.GenTer(0);
		GD.Print("Gelände in ", Time.GetTicksMsec() - t0, " ms");
		Pruefe("Höhenstufen", Summe(w.Ter), (long)k["ter"]);
		// Neues Spiel und eine Minute Spielzeit
		Daten.Laden(FileAccess.GetFileAsString("res://daten/spiel.json"));
		var sim = new Sim();
		t0 = Time.GetTicksMsec();
		sim.Fresh();
		GD.Print("Neues Spiel in ", Time.GetTicksMsec() - t0, " ms");
		var ents = p["ents"].AsGodotArray();
		Pruefe("Bauwerke beim Start", sim.E.Count, ents.Count);
		t0 = Time.GetTicksMsec();
		for (int i = 0; i < 60 * 60; i++) sim.Takt(1.0 / 60);
		GD.Print("Eine Minute Simulation in ", Time.GetTicksMsec() - t0, " ms");
		var nm = p["nachMinute"].AsGodotDictionary();
		var tot = nm["total"].AsGodotDictionary();
		foreach (var key in tot.Keys) Pruefe("Geliefert " + key, sim.G.total[Daten.Item[(string)key]], (double)tot[key]);
		var sto = nm["stock"].AsGodotDictionary();
		foreach (var key in sto.Keys) Pruefe("Lager " + key, Math.Round(sim.G.stock[Daten.Item[(string)key]], 6), Math.Round((double)sto[key], 6));
		Pruefe("Simulationsschritte", sim.schritte, (int)nm["schritte"]);
		GD.Print(fehler == 0 ? "Ergebnis: alles gleich" : $"Ergebnis: {fehler} Abweichungen");
		return fehler;
	}
}
