// Vorwärmen: alle Netze und Materialien einmal kurz vor der Kamera zeigen (mit Schatten und einer Lampe),
// damit die Grafikkarte ihre Shader beim Start übersetzt und nicht erst, wenn etwas zum ersten Mal ins Bild kommt.
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Schichtwerk;

public partial class Vorwaermen : Node3D
{
	int bilder;

	public void Starte(Spiel spiel)
	{
		var netze = new List<(Mesh m, Material ueber)>();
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
		var cam = spiel.GetViewport().GetCamera3D();
		if (cam == null) { QueueFree(); return; }
		var vorn = cam.GlobalTransform.Origin - cam.GlobalTransform.Basis.Z * 6;
		int i = 0;
		foreach (var (m, u) in netze)
		{
			var aabb = m.GetAabb(); float s = .4f / Mathf.Max(.1f, aabb.GetLongestAxisSize());
			var p = vorn + cam.GlobalTransform.Basis.X * ((i % 12) - 6) * .45f + cam.GlobalTransform.Basis.Y * ((i / 12 % 8) - 4) * .45f;
			var inst = new MeshInstance3D { Mesh = m, MaterialOverride = u, CastShadow = GeometryInstance3D.ShadowCastingSetting.On };
			AddChild(inst); inst.GlobalTransform = new Transform3D(Basis.Identity.Scaled(Vector3.One * s), p);
			i++;
		}
		var lampe = new OmniLight3D { OmniRange = 8, LightEnergy = .5f }; AddChild(lampe); lampe.GlobalPosition = vorn;
	}

	public override void _Process(double delta)
	{
		// ein paar Bilder stehen lassen, damit auch Schatten- und Tiefendurchgänge übersetzt sind
		if (++bilder > 4) QueueFree();
	}
}
