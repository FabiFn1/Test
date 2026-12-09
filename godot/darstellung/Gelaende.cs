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
float h21(vec2 p) { return fract(sin(dot(p, vec2(127.1, 311.7))) * 43758.5453); }
// ein kurzer, zur Spitze schmaler werdender Halm je Zelle, zufällig gedreht und versetzt
float halm(vec2 q) {
	vec2 id = floor(q), f = fract(q) - 0.5;
	float a = h21(id) * 6.2832;
	vec2 d = vec2(cos(a), sin(a));
	vec2 p = f - (vec2(h21(id + 3.1), h21(id + 7.7)) - 0.5) * 0.3;
	float t = clamp(dot(p, d), -0.32, 0.32);
	float w = 0.07 * (0.2 + 0.8 * (0.32 - t) / 0.64);
	return (1.0 - smoothstep(w * 0.45, w, length(p - d * t))) * (0.55 + 0.45 * h21(id + 17.3));
}
// Halmteppich in zwei Größen; wird zur Ferne hin (Zellen kleiner als wenige Pixel) zum Mittelwert ausgeblendet
float halme(vec2 x) {
	vec2 q1 = x * 10.0, q2 = mat2(vec2(0.8, 0.6), vec2(-0.6, 0.8)) * x * 23.0;
	float s1 = 1.0 - smoothstep(0.12, 0.35, length(fwidth(q1)));
	float s2 = 1.0 - smoothstep(0.12, 0.35, length(fwidth(q2)));
	float b1 = max(max(halm(q1), halm(q1 + vec2(0.5, 0.37))), halm(q1 * 1.13 + vec2(0.21, 0.73)));
	float b2 = max(max(halm(q2), halm(q2 + vec2(0.31, 0.5))), halm(q2 * 0.89 + vec2(0.66, 0.12)));
	return mix(0.4, b1, s1) * 0.55 + mix(0.4, b2, s2) * 0.45;
}
void fragment() {
	vec3 b = mix(texture(boden, wp.xz / 3.0).rgb, texture(boden, wp.xz / 11.0 + 0.37).rgb, 0.4);
	float hell = dot(b, vec3(0.299, 0.587, 0.114)) / 0.3;
	vec3 farbe = COLOR.rgb * mix(1.0, hell, 0.6) * 0.8;
	float kante0 = 1.0 - smoothstep(0.3, 0.7, wn.y);
	// weiche großflächige Übergänge: trockene Erde, Moos, sattes Gras
	float n1 = texture(boden, wp.xz / 53.0 + 0.71).g, n2 = texture(boden, wp.xz / 131.0 + 0.13).r;
	float v = smoothstep(0.3, 0.7, n1 * 0.55 + n2 * 0.65);
	farbe *= mix(vec3(1.1, 0.96, 0.84), vec3(0.88, 1.07, 0.86), v);
	// feine Wiesenstruktur: auf grünlichem Boden kleine Grastupfer, damit zwischen den Büscheln keine kahlen Flächen bleiben
	float gruen = smoothstep(0.004, 0.018, COLOR.g - max(COLOR.r, COLOR.b));
	float fein = texture(boden, wp.xz * 1.7 + 0.21).g * 0.6 + texture(boden, wp.xz * 4.3).g * 0.4;
	vec3 wiese = mix(vec3(0.07, 0.12, 0.035), vec3(0.2, 0.3, 0.08), smoothstep(0.2, 0.5, fein)) * mix(0.75, 1.1, hell * 0.5) * (0.85 + 0.3 * v);
	// Halmmuster: dunkle Lücken am Grund, helle gelbgrüne Halme in der Farbe der Büschel
	float hm = halme(wp.xz);
	wiese = mix(vec3(0.07, 0.13, 0.03) * (0.85 + 0.3 * v), mix(vec3(0.17, 0.29, 0.06), vec3(0.3, 0.42, 0.1), fein), smoothstep(0.05, 0.75, hm));
	farbe = mix(farbe, wiese, gruen * 0.85 * (1.0 - kante0));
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
			MaterialOverride = WasserMaterial(),
			CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
		};
		AddChild(wasser);
		AddChild(Horizont());
		for (int i = 0; i < neu.Length; i++) { neu[i] = true; felsNeu[i] = true; }
		sim.AmtGeaendert = i => { if (sim.W.Amt[i] == 0) felsNeu[(i / N / KACHEL) * NK + (i % N) / KACHEL] = true; };
	}

	/// <summary>Wasser: kleine Wellen (Normalen aus mehreren Sinuswellen), spiegelt den Himmel, am Rand durchsichtiger (Fresnel)</summary>
	static ShaderMaterial WasserMaterial() => new()
	{
		Shader = new Shader
		{
			Code = @"shader_type spatial;
render_mode blend_mix, depth_draw_always, cull_back;
uniform vec3 tief : source_color = vec3(0.03, 0.11, 0.14);
uniform vec3 flach : source_color = vec3(0.09, 0.22, 0.24);
varying vec3 wp;
void vertex() { wp = (MODEL_MATRIX * vec4(VERTEX, 1.0)).xyz; }
vec2 welle(vec2 p, vec2 r, float f, float t) { float a = dot(p, r) * f + t; return r * cos(a) * f; }
void fragment() {
	vec2 p = wp.xz; float t = TIME;
	vec2 g = welle(p, normalize(vec2(1.0, 0.3)), 0.9, t * 1.3) * 0.05 + welle(p, normalize(vec2(-0.4, 1.0)), 1.7, t * 1.9) * 0.03
		+ welle(p, normalize(vec2(0.7, -0.8)), 3.1, t * 2.6) * 0.015 + welle(p, normalize(vec2(-1.0, -0.2)), 0.35, t * 0.8) * 0.06;
	vec3 n = normalize(vec3(-g.x, 1.0, -g.y));
	NORMAL = normalize((VIEW_MATRIX * vec4(n, 0.0)).xyz);
	float fr = pow(1.0 - clamp(dot(NORMAL, VIEW), 0.0, 1.0), 4.0);
	ALBEDO = mix(flach, tief, 0.6);
	ROUGHNESS = 0.04; METALLIC = 0.0; SPECULAR = 0.9;
	ALPHA = mix(0.78, 0.97, fr);
}"
		}
	};

	/// <summary>Sanfte, bewaldet wirkende Hügel hinter dem Kartenrand bis zum Horizont (nur Kulisse, nicht begehbar)</summary>
	static MeshInstance3D Horizont()
	{
		const int S = 24, R = 760; int n = (N + 2 * R) / S;
		var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles);
		static float H(float x, float z)
		{
			float d = Math.Max(Math.Max(-x, x - N), Math.Max(-z, z - N));
			if (d <= 0) return -3;
			float r = MathF.Sin(x * .011f + 1.3f) * MathF.Cos(z * .013f - .7f) * .5f + .5f;
			r = r * .65f + (MathF.Sin(x * .031f + z * .017f) * .5f + .5f) * .35f;
			return -1.5f + Mathf.SmoothStep(30, 320, d) * (18 + 70 * r);
		}
		static Color F(float h)
		{
			float t = Math.Clamp(h / 70f, 0, 1);
			return new Color(.13f, .2f, .1f).Lerp(new Color(.24f, .3f, .22f), t);
		}
		for (int j = 0; j < n; j++)
			for (int i = 0; i < n; i++)
			{
				float x0 = -R + i * S, z0 = -R + j * S, x1 = x0 + S, z1 = z0 + S;
				if (x0 >= -S && x1 <= N + S && z0 >= -S && z1 <= N + S) continue; // Karte selbst auslassen
				Vector3 a = new(x0, H(x0, z0), z0), b = new(x1, H(x1, z0), z0), c = new(x0, H(x0, z1), z1), d = new(x1, H(x1, z1), z1);
				foreach (var v in new[] { a, b, c, b, d, c }) { st.SetColor(F(v.Y)); st.SetNormal(new Vector3(H(v.X - 2, v.Z) - H(v.X + 2, v.Z), 4, H(v.X, v.Z - 2) - H(v.X, v.Z + 2)).Normalized()); st.AddVertex(v); }
			}
		var m = st.Commit();
		return new MeshInstance3D { Mesh = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, MaterialOverride = new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = 1, CullMode = BaseMaterial3D.CullModeEnum.Disabled } };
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
