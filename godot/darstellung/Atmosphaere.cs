// Atmosphäre: Wetter (klar, bewölkt, Regen, Gewitter, Nebel – wie WET in src/render/34-natur.js) und Lampen bei Nacht.
// Regen fällt in einem Kasten um die Kamera; Lampen leuchten nachts an den Maschinen in der Nähe (Lichtpunkte aus den Blender-Modellen).
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Schichtwerk;

public partial class Atmosphaere : Node3D
{
	Spiel spiel;
	public bool WetterAn = true;
	public string Typ = "klar";
	public double Bis = 0; double naechsterBlitz = 5;
	public float Bewoelkt, Regen, Nebel, Blitz;
	/// <summary>Faktor für den Dunst nach Kamerahöhe (1 = zu Fuß/nah, kleiner in der hohen Übersicht), setzt das Spiel je Bild</summary>
	public float NebelHoehe = 1;
	static readonly Dictionary<string, (float bew, float regen, float nebel)> TYPEN = new() { ["klar"] = (0, 0, 0), ["wolkig"] = (.6f, 0, 0), ["regen"] = (.95f, 1, .15f), ["gewitter"] = (1, 1, .2f), ["nebel"] = (.5f, 0, 1) };
	public static readonly Dictionary<string, string> NAME = new() { ["klar"] = "Klar", ["wolkig"] = "Bewölkt", ["regen"] = "Regen", ["gewitter"] = "Gewitter", ["nebel"] = "Nebel" };
	GpuParticles3D regen;
	readonly List<OmniLight3D> lampen = new();
	MultiMeshInstance3D gluehen;
	readonly Random R = new();
	readonly Dictionary<string, Vector3> lampOrt = new();

	public void Starte(Spiel s)
	{
		spiel = s;
		// Regen: Striche, die in einem Kasten um die Kamera fallen
		var tropfen = new QuadMesh { Size = new Vector2(.012f, .7f), Material = new StandardMaterial3D { AlbedoColor = new Color(.72f, .8f, .88f, .35f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, BillboardMode = BaseMaterial3D.BillboardModeEnum.FixedY, CullMode = BaseMaterial3D.CullModeEnum.Disabled } };
		var pm = new ParticleProcessMaterial { EmissionShape = ParticleProcessMaterial.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(30, 1, 30), Direction = new Vector3(.12f, -1, 0), Spread = 3, InitialVelocityMin = 22, InitialVelocityMax = 26, Gravity = Vector3.Zero };
		regen = new GpuParticles3D { Amount = 5000, Lifetime = 1.6, ProcessMaterial = pm, DrawPass1 = tropfen, Emitting = false, VisibilityAabb = new Aabb(new Vector3(-35, -45, -35), new Vector3(70, 50, 70)), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
		AddChild(regen);
		for (int i = 0; i < 10; i++) { var l = new OmniLight3D { LightColor = new Color(1f, .82f, .55f), OmniRange = 7, LightEnergy = 0, ShadowEnabled = false, Visible = false }; AddChild(l); lampen.Add(l); }
		var kugel = new SphereMesh { Radius = .09f, Height = .18f, RadialSegments = 8, Rings = 4, Material = new StandardMaterial3D { EmissionEnabled = true, Emission = new Color(1f, .8f, .5f), EmissionEnergyMultiplier = 4, AlbedoColor = new Color(1, .9f, .7f) } };
		gluehen = new MultiMeshInstance3D { Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = kugel, InstanceCount = 400 }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
		gluehen.Multimesh.VisibleInstanceCount = 0;
		AddChild(gluehen);
	}

	public Vector3 LampenOrt(Ent e)
	{
		if (lampOrt.TryGetValue(e.k, out var p)) return p;
		p = new Vector3(e.def.S / 2f - .15f, Math.Min(2.2f, e.def.S * .55f + .3f), e.def.S / 2f - .15f);
		if (Modelle.Vorhanden(e.k))
		{
			var d = Json.ParseString(FileAccess.GetFileAsString($"res://modelle/{e.k}.json")).AsGodotDictionary();
			if (d.ContainsKey("punkte"))
			{
				var pk = d["punkte"].AsGodotDictionary();
				foreach (var name in new[] { "lampe", "licht" })
					if (pk.ContainsKey(name)) { var a = pk[name].AsGodotArray(); if (a.Count == 3 && a[0].VariantType != Variant.Type.Array) { p = new Vector3((float)a[0], (float)a[1], (float)a[2]); break; } }
			}
		}
		return lampOrt[e.k] = p;
	}

	public void Takt(double dt, float nacht, Vector3 mitte, Godot.Environment env, ProceduralSkyMaterial himmel, DirectionalLight3D sonne)
	{
		var sim = spiel.Sim;
		// Wetterwechsel
		if (sim.G.t > Bis || !TYPEN.ContainsKey(Typ))
		{
			double r = R.NextDouble(); string alt = Typ;
			Typ = r < .46 ? "klar" : r < .68 ? "wolkig" : r < .84 ? "regen" : r < .92 ? "gewitter" : "nebel";
			if (Typ == alt) Typ = alt == "klar" ? "wolkig" : "klar";
			Bis = sim.G.t + (Typ == "klar" ? 240 + R.NextDouble() * 260 : 110 + R.NextDouble() * 150);
		}
		var z = WetterAn ? TYPEN[Typ] : (0f, 0f, 0f);
		float k = (float)Math.Min(1, dt * .25);
		Bewoelkt += (z.Item1 - Bewoelkt) * k; Regen += (z.Item2 - Regen) * k; Nebel += (z.Item3 - Nebel) * k;
		sonne.LightEnergy *= 1 - .6f * Bewoelkt;
		// von hoch oben deutlich weniger Dunst, damit Fabrik- und Waldfarben knackig bleiben (Wetter-Nebel bleibt sichtbar)
		env.FogDensity = .0006f * NebelHoehe + (.045f * Nebel * Nebel + .006f * Regen) * Math.Max(.35f, NebelHoehe);
		env.FogLightColor = env.FogLightColor.Lerp(new Color(.5f, .54f, .58f) * (1 - .85f * nacht), Math.Max(Bewoelkt * .7f, Nebel));
		himmel.SkyTopColor = himmel.SkyTopColor.Lerp(new Color(.4f, .44f, .5f) * (1 - .85f * nacht), Bewoelkt * .75f);
		himmel.SkyHorizonColor = himmel.SkyHorizonColor.Lerp(new Color(.55f, .58f, .62f) * (1 - .85f * nacht), Bewoelkt * .6f);
		// Regen um die Kamera
		regen.Emitting = Regen > .3f;
		regen.Position = mitte + new Vector3(0, 30, 0);
		regen.AmountRatio = Math.Clamp(Regen, 0, 1);
		// Gewitter: Blitz und Donner
		if (WetterAn && Typ == "gewitter" && Regen > .6f && sim.G.speed > 0)
		{
			naechsterBlitz -= dt;
			if (naechsterBlitz <= 0) { naechsterBlitz = 5 + R.NextDouble() * 10; Blitz = 1; GetTree().CreateTimer(.5 + R.NextDouble() * 1.8).Timeout += () => spiel.Klang.Spiele("donner", .7f); }
		}
		Blitz = Math.Max(0, Blitz - (float)dt * 5);
		env.AmbientLightEnergy += Blitz > .5f || (Blitz > .15f && Blitz < .3f) ? 2.5f : 0;
		// Lampen bei Nacht (und bei dunklem Wetter)
		float dunkel = Math.Clamp(nacht + Bewoelkt * .3f - .3f, 0, 1);
		var mm = gluehen.Multimesh;
		if (dunkel < .05f) { mm.VisibleInstanceCount = 0; foreach (var l in lampen) l.Visible = false; return; }
		var nah = sim.machines.Concat(sim.Art("zentrale")).Where(e => Math.Abs(e.x - mitte.X) < 60 && Math.Abs(e.y - mitte.Z) < 60)
			.OrderBy(e => Math.Abs(e.x + e.def.S / 2f - mitte.X) + Math.Abs(e.y + e.def.S / 2f - mitte.Z)).Take(mm.InstanceCount).ToList();
		mm.VisibleInstanceCount = nah.Count;
		for (int i = 0; i < nah.Count; i++)
		{
			var e = nah[i]; float s = e.def.S;
			var basis = new Basis(Vector3.Up, -e.r * Mathf.Pi / 2);
			var p = new Vector3(e.x + s / 2, Welt.YL(e.z), e.y + s / 2) + basis * LampenOrt(e);
			mm.SetInstanceTransform(i, new Transform3D(Basis.Identity, p));
			if (i < lampen.Count) { lampen[i].Visible = true; lampen[i].Position = p; lampen[i].LightEnergy = 2.2f * dunkel; }
		}
		for (int i = nah.Count; i < lampen.Count; i++) lampen[i].Visible = false;
	}
}
