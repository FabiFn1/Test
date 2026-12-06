// Gelände: Kacheln von 64 × 64 Feldern aus den Höhenstufen der Karte, mit Steilkanten zwischen den Stufen,
// Bodenfoto (Waldboden, an Kanten Fels), Erzfeldern (eingefärbter Boden und Felsbrocken), Fundamenten und Wasser.
using System;
using System.Collections.Generic;
using Godot;
using static Schichtwerk.Welt;

namespace Schichtwerk;

public partial class Gelaende : Node3D
{
	public const int KACHEL = 64;
	const int NK = N / KACHEL;
	Sim sim;
	readonly MeshInstance3D[] kacheln = new MeshInstance3D[NK * NK];
	readonly MultiMeshInstance3D[] felsen = new MultiMeshInstance3D[NK * NK];
	readonly MultiMeshInstance3D[] fundamente = new MultiMeshInstance3D[NK * NK];
	readonly bool[] neu = new bool[NK * NK];
	readonly bool[] felsNeu = new bool[NK * NK];
	ShaderMaterial bodenMat;
	StandardMaterial3D felsMat;
	Modell fels, fund;
	static readonly Color[] ERZ = { default, Farbe(0x8a4a38), Farbe(0xc0743a), Farbe(0x9e9b90), Farbe(0x2a2c30), Farbe(0xd0dce4), Farbe(0xa8502c), Farbe(0x1c1620), Farbe(0xd8c840), Farbe(0x5e9a3e) };
	static Color Farbe(uint h) => new Color((h << 8) | 0xff);

	public void Starte(Sim s)
	{
		sim = s;
		bodenMat = new ShaderMaterial
		{
			Shader = new Shader
			{
				Code = @"shader_type spatial;
uniform sampler2D boden : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
uniform sampler2D fels : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
varying vec3 wp;
varying vec3 wn;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; wn = NORMAL; }
void fragment() {
	vec3 b = mix(texture(boden, wp.xz / 3.0).rgb, texture(boden, wp.xz / 11.0 + 0.37).rgb, 0.4);
	float hell = dot(b, vec3(0.299, 0.587, 0.114)) / 0.3;
	vec3 farbe = COLOR.rgb * mix(1.0, hell, 0.6) * 0.8;
	// Steilkanten: Fels von der Seite
	float kante = 1.0 - smoothstep(0.3, 0.7, wn.y);
	vec3 f = texture(fels, vec2(wp.x + wp.z, wp.y) / 2.5).rgb * 0.75;
	ALBEDO = mix(farbe, f, kante);
	ROUGHNESS = 0.95;
}"
			}
		};
		bodenMat.SetShaderParameter("boden", GD.Load<Texture2D>("res://texturen/waldboden_farbe.jpg"));
		bodenMat.SetShaderParameter("fels", GD.Load<Texture2D>("res://texturen/fels_farbe.jpg"));
		fels = Modelle.Lade("fels");
		felsMat = new StandardMaterial3D { AlbedoTexture = GD.Load<Texture2D>("res://modelle/fels_farbe.jpg"), VertexColorUseAsAlbedo = true, Roughness = .9f, AlbedoColor = new Color(1.7f, 1.7f, 1.7f) };
		fund = Modelle.Lade("fundament");
		// Wasser: eine Fläche knapp unter der Ebene 1
		var wasser = new MeshInstance3D
		{
			Mesh = new PlaneMesh { Size = new Vector2(N + 400, N + 400) },
			Position = new Vector3(N / 2f, -.32f, N / 2f),
			MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(.05f, .16f, .2f, .82f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, Roughness = .08f, Metallic = .2f },
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
		};
		AddChild(wasser);
		for (int i = 0; i < neu.Length; i++) { neu[i] = true; felsNeu[i] = true; }
		sim.AmtGeaendert = i => { if (sim.W.Amt[i] == 0) felsNeu[(i / N / KACHEL) * NK + (i % N) / KACHEL] = true; };
	}

	/// <summary>Kacheln neu bauen, die sich geändert haben (Fundamente) – ein paar je Bild, damit nichts ruckelt</summary>
	public void Aktualisieren(bool alles = false)
	{
		if (sim.dirtyF) { sim.dirtyF = false; for (int i = 0; i < neu.Length; i++) { neu[i] = true; felsNeu[i] = true; } }
		int budget = alles ? int.MaxValue : 6;
		for (int i = 0; i < neu.Length && budget > 0; i++)
		{
			if (neu[i]) { neu[i] = false; BaueKachel(i % NK, i / NK); budget--; }
			if (felsNeu[i]) { felsNeu[i] = false; BaueFelsen(i % NK, i / NK); }
		}
	}

	Color Bodenfarbe(int x, int y, int i)
	{
		var w = sim.W;
		uint h = (uint)(x * 73856093 ^ y * 19349663);
		float r = (h % 1000) / 1000f;
		var c = new Color(.38f, .41f, .26f).Lerp(new Color(.40f, .43f, .265f), r).SrgbToLinear();
		if (w.Ter[i] == 0) return new Color(.25f, .23f, .17f).SrgbToLinear();
		int o = w.Ore[i];
		if (o != 0 && w.Amt[i] > 0) c = c.Lerp(ERZ[o].SrgbToLinear(), o == 7 ? .9f : .55f);
		return c;
	}

	void BaueKachel(int kx, int ky)
	{
		var w = sim.W;
		var st = new SurfaceTool();
		st.Begin(Mesh.PrimitiveType.Triangles);
		int x0 = kx * KACHEL, y0 = ky * KACHEL;
		int T(int x, int y) => x < 0 || y < 0 || x >= N || y >= N ? 1 : w.Ter[y * N + x];
		void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n, Color col)
		{
			st.SetNormal(n); st.SetColor(col);
			st.AddVertex(a); st.AddVertex(b); st.AddVertex(c);
			st.AddVertex(a); st.AddVertex(c); st.AddVertex(d);
		}
		for (int y = y0; y < y0 + KACHEL; y++)
			for (int x = x0; x < x0 + KACHEL; x++)
			{
				int i = y * N + x, l = T(x, y);
				float h = YL(l);
				var col = Bodenfarbe(x, y, i);
				// Oberseite (im Uhrzeigersinn von oben gesehen)
				Quad(new Vector3(x, h, y), new Vector3(x + 1, h, y), new Vector3(x + 1, h, y + 1), new Vector3(x, h, y + 1), Vector3.Up, col);
				// Steilkanten zu niedrigeren Nachbarn
				var kc = col * .8f;
				int ln = T(x + 1, y); if (ln < l) Quad(new Vector3(x + 1, h, y + 1), new Vector3(x + 1, h, y), new Vector3(x + 1, YL(ln), y), new Vector3(x + 1, YL(ln), y + 1), Vector3.Right, kc);
				ln = T(x - 1, y); if (ln < l) Quad(new Vector3(x, h, y), new Vector3(x, h, y + 1), new Vector3(x, YL(ln), y + 1), new Vector3(x, YL(ln), y), Vector3.Left, kc);
				ln = T(x, y + 1); if (ln < l) Quad(new Vector3(x, h, y + 1), new Vector3(x + 1, h, y + 1), new Vector3(x + 1, YL(ln), y + 1), new Vector3(x, YL(ln), y + 1), Vector3.Back, kc);
				ln = T(x, y - 1); if (ln < l) Quad(new Vector3(x + 1, h, y), new Vector3(x, h, y), new Vector3(x, YL(ln), y), new Vector3(x + 1, YL(ln), y), Vector3.Forward, kc);
			}
		int k = ky * NK + kx;
		var mesh = st.Commit();
		if (kacheln[k] == null) { kacheln[k] = new MeshInstance3D { MaterialOverride = bodenMat }; AddChild(kacheln[k]); }
		kacheln[k].Mesh = mesh;
		// Fundamente: ein Betonblock je Feld und Ebene über dem natürlichen Gelände (das Gelände selbst zeigt nur die natürlichen Höhen)
		var liste = new List<Transform3D>();
		for (int y = y0; y < y0 + KACHEL; y++)
			for (int x = x0; x < x0 + KACHEL; x++)
			{
				int i = y * N + x;
				for (int l = w.F[i]; l > w.Ter[i]; l--)
					liste.Add(new Transform3D(new Basis(Vector3.Up, ((x * 7 + y * 13 + l) & 3) * Mathf.Pi / 2), new Vector3(x + .5f, YL(l), y + .5f)));
			}
		fundamente[k] = Ersetze(fundamente[k], fund.Netz, liste, null);
	}

	void BaueFelsen(int kx, int ky)
	{
		var w = sim.W;
		var liste = new List<Transform3D>(); var farben = new List<Color>();
		int x0 = kx * KACHEL, y0 = ky * KACHEL;
		for (int y = y0; y < y0 + KACHEL; y++)
			for (int x = x0; x < x0 + KACHEL; x++)
			{
				int i = y * N + x, o = w.Ore[i];
				if (o == 0 || o == 7 || w.Amt[i] <= 0 || w.F[i] != 0) continue;
				uint h = (uint)(x * 2654435761u ^ y * 40503u);
				if ((h & 1) == 1) continue; // jedes zweite Feld ein Brocken
				float s = .18f + .2f * Math.Min(1, w.Amt[i] / 1200f) + (h >> 8) % 100 / 1000f;
				var b = new Basis(Vector3.Up, (h >> 4) % 628 / 100f).Scaled(new Vector3(s, s * .8f, s));
				liste.Add(new Transform3D(b, new Vector3(x + .25f + (h >> 12) % 50 / 100f, YL(w.Lv(x, y)) + s * .25f, y + .25f + (h >> 18) % 50 / 100f)));
				farben.Add(ERZ[o].Lightened(.15f));
			}
		felsen[ky * NK + kx] = Ersetze(felsen[ky * NK + kx], fels.Netz, liste, farben, felsMat, 160);
	}

	MultiMeshInstance3D Ersetze(MultiMeshInstance3D alt, Mesh mesh, List<Transform3D> liste, List<Color> farben, Material mat = null, float sicht = 0)
	{
		if (liste.Count == 0) { alt?.QueueFree(); return null; }
		var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = farben != null, Mesh = mesh, InstanceCount = liste.Count };
		for (int i = 0; i < liste.Count; i++) { mm.SetInstanceTransform(i, liste[i]); if (farben != null) mm.SetInstanceColor(i, farben[i]); }
		if (alt == null) { alt = new MultiMeshInstance3D(); AddChild(alt); }
		alt.Multimesh = mm;
		if (mat != null) alt.MaterialOverride = mat;
		if (sicht > 0) alt.VisibilityRangeEnd = sicht;
		return alt;
	}
}
