// Verschleiß sichtbar machen (nur rund um den Betrachter, ~80 m):
// Statuslampe je Maschine (grün = in Ordnung, gelb = Zustand unter 50 %, rot blinkend = unter 25 % oder defekt, grau = aus/kein Strom),
// Funken und dunkler Rauch bei abgenutzten Maschinen. Rein optisch: liest nur den Simulationsstand, verändert nichts.
using System;
using System.Collections.Generic;
using Godot;

namespace Schichtwerk;

public partial class Verschleiss : Node3D
{
	Spiel spiel;
	MultiMeshInstance3D lampen, funken, rauch;
	const float WEIT = 80;
	const int LAMPEN = 600, FUNKEN = 480, RAUCH = 260;
	readonly Vector3[] fP = new Vector3[FUNKEN], fV = new Vector3[FUNKEN]; readonly float[] fT = new float[FUNKEN];
	readonly Vector3[] rP = new Vector3[RAUCH]; readonly float[] rT = new float[RAUCH], rS = new float[RAUCH];
	int fNaechster, rNaechster;
	readonly Random zufall = new(7); // nur Optik, nicht Teil der Simulation
	readonly List<Ent> nah = new();

	public void Starte(Spiel s)
	{
		spiel = s;
		var leucht = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true, AlbedoColor = new Color(1.35f, 1.35f, 1.35f) };
		lampen = Gruppe(new SphereMesh { Radius = .11f, Height = .22f, RadialSegments = 8, Rings = 4 }, leucht, LAMPEN);
		var funke = new StandardMaterial3D { ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true, AlbedoColor = new Color(4, 3, 1.6f), BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled, BillboardKeepScale = true };
		funken = Gruppe(new QuadMesh { Size = new Vector2(.05f, .05f) }, funke, FUNKEN);
		var qualm = new StandardMaterial3D
		{
			ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, VertexColorUseAsAlbedo = true, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
			BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled, BillboardKeepScale = true, AlbedoTexture = Wolke(), DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
		};
		rauch = Gruppe(new QuadMesh { Size = new Vector2(1, 1) }, qualm, RAUCH);
		for (int i = 0; i < FUNKEN; i++) fT[i] = -1;
		for (int i = 0; i < RAUCH; i++) rT[i] = -1;
	}

	MultiMeshInstance3D Gruppe(Mesh m, Material mat, int n)
	{
		m.SurfaceSetMaterial(0, mat);
		var mi = new MultiMeshInstance3D { Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = m, InstanceCount = n, VisibleInstanceCount = 0 }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
		AddChild(mi); return mi;
	}

	static ImageTexture Wolke()
	{
		var img = Image.CreateEmpty(64, 64, false, Image.Format.Rgba8);
		for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
			{
				float dx = (x - 31.5f) / 32, dy = (y - 31.5f) / 32, d = MathF.Sqrt(dx * dx + dy * dy);
				float a = Math.Clamp(1 - d, 0, 1); a = a * a * (3 - 2 * a);
				img.SetPixel(x, y, new Color(1, 1, 1, a));
			}
		return ImageTexture.CreateFromImage(img);
	}

	public static Color Lampenfarbe(Ent e, double zeit)
	{
		if (e.bau > 0) return new Color(.25f, .45f, 1f);
		bool blink = (zeit * 2.5 + e.id * .37) % 1 < .5;
		if (e.kaputt) return blink ? new Color(1, .06f, .04f) : new Color(.18f, .02f, .02f);
		if (e.st is "noPower" or "off") return new Color(.3f, .3f, .32f);
		if (e.hp < .25) return blink ? new Color(1, .1f, .05f) : new Color(.25f, .03f, .02f);
		if (e.hp < .5) return new Color(1, .75f, .05f);
		return e.st == "ok" ? new Color(.15f, 1, .25f) : new Color(.15f, .5f, .2f);
	}

	public void Takt(double zeit, float dt, Vector3 auge, bool sichtbar)
	{
		lampen.Visible = funken.Visible = rauch.Visible = sichtbar;
		if (!sichtbar) return;
		var sim = spiel.Sim; var atmo = spiel.Atmosphaere;
		nah.Clear();
		foreach (var e in sim.machines)
		{
			float s = e.def.S, dx = e.x + s / 2 - auge.X, dz = e.y + s / 2 - auge.Z;
			if (dx * dx + dz * dz < WEIT * WEIT) { nah.Add(e); if (nah.Count >= LAMPEN) break; }
		}
		var lm = lampen.Multimesh; lm.VisibleInstanceCount = nah.Count;
		for (int i = 0; i < nah.Count; i++)
		{
			var e = nah[i]; float s = e.def.S;
			var basis = new Basis(Vector3.Up, -e.r * Mathf.Pi / 2);
			var p = new Vector3(e.x + s / 2, Welt.YL(e.z), e.y + s / 2) + basis * atmo.LampenOrt(e);
			lm.SetInstanceTransform(i, new Transform3D(Basis.Identity, p));
			lm.SetInstanceColor(i, Lampenfarbe(e, zeit));
			// Abgenutzt und in Betrieb: ab und zu Funken, dunkler Rauch aus der Maschine
			if (e.hp < .5 && (e.st == "ok" || e.kaputt) && e.bau <= 0)
			{
				float schlecht = (float)(1 - e.hp * 2); // 0 … 1
				var mitte = new Vector3(e.x + s / 2, Welt.YL(e.z) + s * .55f, e.y + s / 2);
				if (zufall.NextDouble() < dt * (.6 + 2.5 * schlecht)) Funken(mitte + basis * new Vector3((float)zufall.NextDouble() - .5f, 0, (float)zufall.NextDouble() - .5f) * s * .6f, 6 + (int)(10 * schlecht));
				if (zufall.NextDouble() < dt * (1.2 + 3 * schlecht)) Qualm(mitte + new Vector3(0, s * .35f, 0), .35f + .5f * schlecht);
			}
		}
		// Funken: kurze glühende Punkte mit Schwerkraft
		var fm = funken.Multimesh; int nf = 0;
		for (int i = 0; i < FUNKEN; i++)
		{
			if (fT[i] < 0) continue;
			fT[i] -= dt; if (fT[i] < 0) continue;
			fV[i] += new Vector3(0, -9.5f * dt, 0); fP[i] += fV[i] * dt;
			fm.SetInstanceTransform(nf, new Transform3D(Basis.Identity.Scaled(Vector3.One * (.5f + fT[i] * 2)), fP[i]));
			fm.SetInstanceColor(nf, new Color(1, .55f + fT[i], .2f)); nf++;
		}
		fm.VisibleInstanceCount = nf;
		// Rauch: steigt, wird größer und blasser
		var rm = rauch.Multimesh; int nr = 0;
		for (int i = 0; i < RAUCH; i++)
		{
			if (rT[i] < 0) continue;
			rT[i] += dt; if (rT[i] > 3.2f) { rT[i] = -1; continue; }
			float t = rT[i] / 3.2f;
			rP[i] += new Vector3(.25f * dt, (1.1f - t * .6f) * dt, .1f * dt);
			rm.SetInstanceTransform(nr, new Transform3D(Basis.Identity.Scaled(Vector3.One * rS[i] * (.6f + t * 2.2f)), rP[i]));
			rm.SetInstanceColor(nr, new Color(.09f, .085f, .08f, (1 - t) * .55f * Math.Min(1, t * 6))); nr++;
		}
		rm.VisibleInstanceCount = nr;
	}

	void Funken(Vector3 p, int n)
	{
		for (int k = 0; k < n; k++)
		{
			int i = fNaechster; fNaechster = (fNaechster + 1) % FUNKEN;
			fP[i] = p; fT[i] = .35f + (float)zufall.NextDouble() * .4f;
			float w = (float)zufall.NextDouble() * Mathf.Tau;
			fV[i] = new Vector3(MathF.Cos(w) * (1 + (float)zufall.NextDouble() * 2.5f), 2 + (float)zufall.NextDouble() * 3, MathF.Sin(w) * (1 + (float)zufall.NextDouble() * 2.5f));
		}
	}

	void Qualm(Vector3 p, float s)
	{
		int i = rNaechster; rNaechster = (rNaechster + 1) % RAUCH;
		rP[i] = p + new Vector3((float)zufall.NextDouble() * .3f, 0, (float)zufall.NextDouble() * .3f); rT[i] = 0; rS[i] = s;
	}
}
