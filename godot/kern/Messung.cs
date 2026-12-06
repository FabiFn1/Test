// Messmodus: lädt die große Schau-Fabrik (Spielstand der JavaScript-Fassung, 51.124 Bauwerke) und misst drei Kameraabstände.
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
		var sb = new StringBuilder();
		var z = spiel.Sim.E.Values;
		float cx = (float)z.Average(e => e.x), cy = (float)z.Average(e => e.y);
		sb.AppendLine($"Schichtwerk (Godot) · {spiel.Sim.E.Count} Bauwerke · {RenderingServer.GetVideoAdapterName()} · {OS.GetProcessorName()} · {DisplayServer.WindowGetSize()}");
		sb.AppendLine("Ansicht | FPS im Schnitt | 1 % Low | ms je Bild | Hauptstrang ms | Simulation ms | Zeichenaufrufe | Dreiecke");
		foreach (var (name, abst) in new[] { ("fern", 450f), ("mittel", 120f), ("nah", 22f) })
		{
			spiel.Kamera.Setze(new Vector3(cx, 0, cy), abst);
			for (double t0 = Time.GetTicksMsec(); Time.GetTicksMsec() - t0 < 3000;) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
			var bilder = new List<double>(); var haupt = new List<double>(); var sim = new List<double>(); long aufrufe = 0, dreiecke = 0;
			double start = Time.GetTicksMsec(), letzt = start;
			while (Time.GetTicksMsec() - start < 8000)
			{
				await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
				double j = Time.GetTicksMsec(); bilder.Add(j - letzt); letzt = j;
				haupt.Add(Performance.GetMonitor(Performance.Monitor.TimeProcess) * 1000);
				sim.Add(spiel.SimMs);
				aufrufe = (long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame);
				dreiecke = (long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame);
			}
			bilder.Sort();
			double ms = bilder.Average(), low = bilder[(int)(bilder.Count * .99)];
			sb.AppendLine($"{name} | {1000 / ms:0.0} | {1000 / low:0.0} | {ms:0.0} | {haupt.Average():0.0} | {sim.Average():0.0} | {aufrufe:N0} | {dreiecke / 1e6:0.0} Mio.");
		}
		GD.Print(sb.ToString());
		using (var f = FileAccess.Open("user://messung.txt", FileAccess.ModeFlags.Write)) f?.StoreString(sb.ToString());
		GD.Print("Gespeichert in ", ProjectSettings.GlobalizePath("user://messung.txt"));
		GetTree().Quit();
	}
}
