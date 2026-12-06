// Vorwärmen: alle Netze und Materialien einmal kurz vor der Kamera zeigen (mit Schatten und einer Lampe),
// damit die Grafikkarte ihre Shader beim Start übersetzt und nicht erst, wenn etwas zum ersten Mal ins Bild kommt.
// In kleinen Portionen über mehrere Bilder verteilt, mit Ladeanzeige – das Fenster friert dabei nicht ein.
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Schichtwerk;

public partial class Vorwaermen : Node3D
{
	const int PORTION = 12;
	readonly List<(Mesh m, Material ueber)> netze = new();
	readonly Queue<(List<Node3D> teile, int bild)> stehend = new();
	int naechstes, bild;
	Spiel spiel;
	CanvasLayer anzeige; Label text; ProgressBar balken;
	OmniLight3D lampe;

	public void Starte(Spiel s)
	{
		spiel = s;
		var gesehen = new HashSet<(Mesh, Material)>();
		void Dazu(Mesh m, Material u) { if (m != null && gesehen.Add((m, u))) netze.Add((m, u)); }
		void Laufen(Node n)
		{
			if (n is MeshInstance3D mi) Dazu(mi.Mesh, mi.MaterialOverride);
			else if (n is MultiMeshInstance3D mm) Dazu(mm.Multimesh?.Mesh, mm.MaterialOverride);
			else if (n is GpuParticles3D gp) Dazu(gp.DrawPass1, null);
			if (n is SubViewport) return;
			foreach (var k in n.GetChildren()) Laufen(k);
		}
		Laufen(spiel);
		foreach (var k in Daten.Tools.Concat(new[] { "zentrale" }).Where(Modelle.Vorhanden)) Dazu(Modelle.Lade(k).Netz, null);
		anzeige = new CanvasLayer { Layer = 120 }; AddChild(anzeige);
		var grund = new ColorRect { Color = new Color(.07f, .08f, .09f) }; grund.SetAnchorsPreset(Control.LayoutPreset.FullRect); anzeige.AddChild(grund);
		var v = new VBoxContainer(); v.SetAnchorsPreset(Control.LayoutPreset.Center); v.GrowHorizontal = v.GrowVertical = Control.GrowDirection.Both; v.CustomMinimumSize = new Vector2(420, 0); anzeige.AddChild(v);
		var titel = new Label { Text = "SCHICHTWERK", HorizontalAlignment = HorizontalAlignment.Center }; titel.AddThemeFontSizeOverride("font_size", 34); v.AddChild(titel);
		text = new Label { Text = "Grafik wird vorbereitet …", HorizontalAlignment = HorizontalAlignment.Center, Modulate = new Color(.7f, .74f, .78f) }; v.AddChild(text);
		balken = new ProgressBar { MaxValue = netze.Count, ShowPercentage = false, CustomMinimumSize = new Vector2(420, 10) }; v.AddChild(balken);
		lampe = new OmniLight3D { OmniRange = 8, LightEnergy = .5f }; AddChild(lampe);
	}

	public override void _Process(double delta)
	{
		bild++;
		var cam = GetViewport().GetCamera3D();
		// Portionen, die schon ein paar Bilder standen (auch Schatten- und Tiefendurchgang), wieder entfernen
		while (stehend.Count > 0 && bild - stehend.Peek().bild > 3) foreach (var t in stehend.Dequeue().teile) t.QueueFree();
		if (naechstes < netze.Count && cam != null)
		{
			var ct = cam.GlobalTransform; var vorn = ct.Origin - ct.Basis.Z * 6;
			lampe.GlobalPosition = vorn;
			var teile = new List<Node3D>();
			for (int j = 0; j < PORTION && naechstes < netze.Count; j++, naechstes++)
			{
				var (m, u) = netze[naechstes];
				float s = .4f / Mathf.Max(.1f, m.GetAabb().GetLongestAxisSize());
				var p = vorn + ct.Basis.X * ((j % 6) - 3) * .5f + ct.Basis.Y * ((j / 6) - 1) * .5f;
				var inst = new MeshInstance3D { Mesh = m, MaterialOverride = u, CastShadow = GeometryInstance3D.ShadowCastingSetting.On };
				AddChild(inst); inst.GlobalTransform = new Transform3D(Basis.Identity.Scaled(Vector3.One * s), p);
				teile.Add(inst);
			}
			stehend.Enqueue((teile, bild));
			balken.Value = naechstes;
		}
		else if (stehend.Count == 0) QueueFree();
	}
}
