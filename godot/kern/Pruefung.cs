// Prüft die Godot-Fassung gegen die Prüfwerte der JavaScript-Simulation (daten/pruefwerte.json, erzeugt von scripts/godot-daten.js).
// Aufruf: godot --headless --path godot -- --pruefung
using System;
using System.Linq;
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
		// Bauen und Abreißen mit Bezahlung (wie tests/sim.test.ts)
		int ep = Daten.Item["eisenplatte"];
		sim.G.stock[ep] = 100;
		var zen = sim.Zentrale; int bx = zen.x - 6, by = zen.y + 10;
		bool gebaut = sim.Place("band", bx, by, 0, true);
		double nachBau = sim.G.stock[ep];
		sim.Remove(sim.At(bx, by));
		Pruefe("Band gebaut", gebaut, true);
		Pruefe("Band kostet 1 Eisenplatte", nachBau, 99.0);
		Pruefe("Abriss gibt sie zurück", sim.G.stock[ep], 100.0);
		// Speichern und Laden
		for (int i = 0; i < 600; i++) sim.Takt(1.0 / 60);
		string stand = sim.Speichern();
		int vorher = sim.E.Count; double lagerVorher = sim.G.stock[ep], gesamtVorher = sim.G.total[ep];
		int teileVorher = sim.belts.Sum(b => b.it.Count);
		var sim2 = new Sim(); sim2.Laden(stand);
		Pruefe("Bauwerke nach dem Laden", sim2.E.Count, vorher);
		Pruefe("Lager nach dem Laden", sim2.G.stock[ep], lagerVorher);
		Pruefe("Geliefert nach dem Laden", sim2.G.total[ep], gesamtVorher);
		Pruefe("Teile auf den Bändern nach dem Laden", sim2.belts.Sum(b => b.it.Count), teileVorher);
		for (int i = 0; i < 1800; i++) sim2.Takt(1.0 / 60);
		Pruefe("Geladener Stand läuft weiter", sim2.G.total[ep] > gesamtVorher, true);
		// Spielstand der JavaScript-Fassung: große Schau-Fabrik (16 Werke)
		if (FileAccess.FileExists("res://daten/schau4.json"))
		{
			var sim3 = new Sim();
			t0 = Time.GetTicksMsec();
			sim3.Laden(FileAccess.GetFileAsString("res://daten/schau4.json"));
			GD.Print("Schau-Fabrik geladen in ", Time.GetTicksMsec() - t0, " ms");
			Pruefe("Bauwerke der Schau-Fabrik", sim3.E.Count, 51124);
			t0 = Time.GetTicksMsec();
			for (int i = 0; i < 30 * 20; i++) sim3.Step(1.0 / 30);
			double ms = (Time.GetTicksMsec() - t0) / 600.0;
			GD.Print($"  davon Bänder {sim3.Zeiten[0]:0.00} · Weichen {sim3.Zeiten[1]:0.00} · Maschinen {sim3.Zeiten[2]:0.00} · Betrieb {sim3.Zeiten[3]:0.00} · Mitarbeiter {sim3.Zeiten[4]:0.00} ms");
			GD.Print($"Schau-Fabrik: {ms:0.00} ms je Simulationsschritt (30 Schritte je Sekunde, JavaScript brauchte etwa 16–26 ms je Bild)");
			Pruefe("Schau-Fabrik liefert", Enumerable.Range(0, Daten.ItemId.Length).Sum(i => sim3.G.total[i]) > 0, true);
			// Bitgenau: 720 Schritte strikt der Reihe nach gegen 720 Schritte mit paralleler Vorab-Phase – kompletter Spielstand muss gleich sein
			var seq = new Sim { Parallel = false }; seq.Laden(FileAccess.GetFileAsString("res://daten/schau4.json"));
			var par = new Sim { Parallel = true }; par.Laden(FileAccess.GetFileAsString("res://daten/schau4.json"));
			double tSeq = 0, tPar = 0;
			for (int i = 0; i < 720; i++)
			{
				long a = System.Diagnostics.Stopwatch.GetTimestamp(); seq.Step(1.0 / 30);
				long b = System.Diagnostics.Stopwatch.GetTimestamp(); par.Step(1.0 / 30);
				long c = System.Diagnostics.Stopwatch.GetTimestamp();
				if (i >= 60) { tSeq += b - a; tPar += c - b; }
			}
			double f = 1000.0 / System.Diagnostics.Stopwatch.Frequency / 660;
			GD.Print($"  parallel: Bänder vorab {par.Zeiten[5]:0.00} · Bänder gesamt {par.Zeiten[0]:0.00} · Weichen {par.Zeiten[1]:0.00} · Maschinen {par.Zeiten[2]:0.00} · Betrieb {par.Zeiten[3]:0.00}");
			GD.Print($"  der Reihe nach: Bänder {seq.Zeiten[0]:0.00} · Weichen {seq.Zeiten[1]:0.00} · Maschinen {seq.Zeiten[2]:0.00} · Betrieb {seq.Zeiten[3]:0.00} · Bänder {seq.belts.Count}, Weichen {seq.splits.Count}, Maschinen {seq.machines.Count}, ruhend {seq.belts.Count(b => b.sch > 0)}, leer {seq.belts.Count(b => b.it.Count == 0)}");
			GD.Print($"  je Schritt: Bänder in Phase 2 {par.Zaehl[0]/720} · Übergabeversuche {par.Zaehl[1]/720} · gelungen {par.Zaehl[2]/720} · Weichen in Phase 2 {par.Zaehl[3]/720} · Mitarbeiter {seq.Zeiten[4]:0.00} ms");
			GD.Print($"720 Schritte: der Reihe nach {tSeq * f:0.00} ms je Schritt, parallel {tPar * f:0.00} ms je Schritt ({System.Environment.ProcessorCount} Kerne)");
			Pruefe("720 Schritte parallel = der Reihe nach (ganzer Spielstand)", par.Speichern() == seq.Speichern(), true);
			// Referenz: Prüfsumme des Spielstands nach 720 Schritten. Ändert sich das Spielverhalten absichtlich, hier neu eintragen.
			string summe = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(seq.Speichern())))[..16];
			Pruefe("Spielstand nach 720 Schritten = Referenz (Prüfsumme)", summe, "F9E7E397445D8368");
			Pruefe("Teile auf Bändern nach 720 Schritten gleich", par.belts.Sum(b => b.it.Count), seq.belts.Sum(b => b.it.Count));
		}
		GD.Print(fehler == 0 ? "Ergebnis: alles gleich" : $"Ergebnis: {fehler} Abweichungen");
		return fehler;
	}
}
