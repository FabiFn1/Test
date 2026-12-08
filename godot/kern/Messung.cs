// Messmodus: lädt die große Schau-Fabrik (Spielstand der JavaScript-Fassung, 51.124 Bauwerke) und misst drei Kameraabstände und einen Rundblick zu Fuß.
// Aufruf: Schichtwerk.exe -- --messen   → Ergebnis in der Konsole und in user://messung.txt
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Godot;

namespace Schichtwerk;

public partial class Messung : Node
{
	Spiel spiel;
	public void Starte(Spiel s) { spiel = s; Ablauf(); }

	async void Ablauf()
	{
		// Feste Bedingungen: Mittag, klares Wetter – sonst schwanken die Werte je nach Tageszeit und Wetter
		spiel.TagNacht = false; spiel.Atmosphaere.WetterAn = false; spiel.Atmosphaere.Bewoelkt = spiel.Atmosphaere.Regen = spiel.Atmosphaere.Nebel = 0;
		var sb = new StringBuilder();
		var z = spiel.Sim.E.Values;
		float cx = (float)z.Average(e => e.x), cy = (float)z.Average(e => e.y);
		sb.AppendLine($"Schichtwerk (Godot) · {spiel.Sim.E.Count} Bauwerke · {RenderingServer.GetVideoAdapterName()} · {OS.GetProcessorName()} · {DisplayServer.WindowGetSize()}");
		sb.AppendLine("Ansicht | FPS im Schnitt | 1 % Low | ms je Bild | Spiellogik ms (ohne Grafik) | Simulation ms | Zeichenaufrufe | Dreiecke");
		var teile = new StringBuilder();
		async System.Threading.Tasks.Task Messen(string name, bool drehen)
		{
			for (double t0 = Time.GetTicksMsec(); Time.GetTicksMsec() - t0 < 3000;) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
			var bilder = new List<double>(); var haupt = new List<double>(); var sim = new List<double>(); long aufrufe = 0, dreiecke = 0;
			double start = Time.GetTicksMsec(), letzt = start;
			while (Time.GetTicksMsec() - start < 8000)
			{
				await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
				double j = Time.GetTicksMsec(); bilder.Add(j - letzt);
				if (drehen) spiel.Ich.Gieren += (float)(j - letzt) * .0006f;
				letzt = j;
				haupt.Add(spiel.Zeiten.Values.Sum());
				sim.Add(spiel.SimMs);
				aufrufe = (long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame);
				dreiecke = (long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame);
			}
			bilder.Sort();
			double ms = bilder.Average(), low = bilder[(int)(bilder.Count * .99)];
			sb.AppendLine($"{name} | {1000 / ms:0.0} | {1000 / low:0.0} | {ms:0.0} | {haupt.Average():0.0} | {sim.Average():0.0} | {aufrufe:N0} | {dreiecke / 1e6:0.0} Mio.");
			teile.AppendLine($"{name}: " + string.Join(" · ", spiel.Zeiten.OrderByDescending(q => q.Value).Take(8).Select(q => $"{q.Key} {q.Value:0.00}")));
		}
		foreach (var (name, abst) in new[] { ("fern", 450f), ("mittel", 120f), ("nah", 22f) })
		{
			spiel.Kamera.Setze(new Vector3(cx, 0, cy), abst);
			await Messen(name, false);
		}
		// Zu Fuß mitten in der Fabrik, langsam im Kreis umsehen
		spiel.Ich.Einschalten(new Vector3(cx, 0, cy));
		await Messen("zu Fuß", true);
		sb.AppendLine().AppendLine("Hauptstrang je Abschnitt (ms):").Append(teile);
		GD.Print(sb.ToString());
		using (var f = FileAccess.Open("user://messung.txt", FileAccess.ModeFlags.Write)) f?.StoreString(sb.ToString());
		GD.Print("Gespeichert in ", ProjectSettings.GlobalizePath("user://messung.txt"));
		GetTree().Quit();
	}
}
