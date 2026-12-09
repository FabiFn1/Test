// Natur: Wälder aus Tannen und Laubbäumen, Büsche – mit den Blender-Pflanzen (Zweig- und Blattkarten).
// Verteilung über Rauschen, nicht auf Erz, Wasser oder Bauwerken und nicht im Kern rund um die Zentrale.
// Nah die detaillierten Karten, ab etwa 200 Feldern einfache Kegel und Kugeln (spart beim Blick zum Horizont viel).
using System;
using System.Collections.Generic;
using Godot;
using static Schichtwerk.Welt;

namespace Schichtwerk;

public partial class Natur : Node3D
{
	Sim sim;
	const int K = Gelaende.KACHEL, NK = N / K;
	readonly List<Node3D>[] kacheln = new List<Node3D>[NK * NK];
	ArrayMesh nadel, stamm, laub, laubS, busch, fernNadel, fernLaub, schilf;
	Mesh fels; Material felsMat;
	float[] rausch;
	public readonly HashSet<int> Neu = new();

	public void Starte(Sim s)
	{
		sim = s;
		var d = Json.ParseString(FileAccess.GetFileAsString("res://modelle/pflanzen.json")).AsGodotDictionary();
		ArrayMesh Netz(string teil, Material m)
		{
			var q = d[teil].AsGodotDictionary();
			float[] F(string n) { var raw = Convert.FromBase64String((string)q[n]); var f = new float[raw.Length / 4]; Buffer.BlockCopy(raw, 0, f, 0, raw.Length); return f; }
			var p = F("p"); var nn = F("n"); var u = F("u");
			var raw = Convert.FromBase64String((string)q["i"]); var idx = new int[raw.Length / 2];
			for (int k = 0; k < idx.Length; k++) idx[k] = BitConverter.ToUInt16(raw, k * 2);
			for (int k = 0; k < idx.Length; k += 3) (idx[k + 1], idx[k + 2]) = (idx[k + 2], idx[k + 1]);
			int n = p.Length / 3; var vs = new Vector3[n]; var ns = new Vector3[n]; var us = new Vector2[n];
			for (int k = 0; k < n; k++) { vs[k] = new Vector3(p[k * 3], p[k * 3 + 1], p[k * 3 + 2]); ns[k] = new Vector3(nn[k * 3], nn[k * 3 + 1], nn[k * 3 + 2]); us[k] = new Vector2(u[k * 2], 1 - u[k * 2 + 1]); }
			var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max);
			arr[(int)Mesh.ArrayType.Vertex] = vs; arr[(int)Mesh.ArrayType.Normal] = ns; arr[(int)Mesh.ArrayType.TexUV] = us; arr[(int)Mesh.ArrayType.Index] = idx;
			var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr); mesh.SurfaceSetMaterial(0, m);
			return mesh;
		}
		ShaderMaterial Karte(string tex)
		{
			var m = new ShaderMaterial
			{
				Shader = new Shader
				{
					Code = @"shader_type spatial;
render_mode cull_disabled;
uniform sampler2D farbe : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D alpha : filter_linear_mipmap;
void fragment() {
	ALBEDO = texture(farbe, UV).rgb;
	// In kleinen Mip-Stufen die Deckung anheben, sonst lösen sich ferne Zweige auf
	vec2 g = UV * 1024.0; float md = max(dot(dFdx(g), dFdx(g)), dot(dFdy(g), dFdy(g)));
	ALPHA = texture(alpha, UV).g * (1.0 + max(0.0, 0.5 * log2(md)) * 0.28);
	ALPHA_SCISSOR_THRESHOLD = 0.45;
	ROUGHNESS = 0.85;
}"
				}
			};
			m.SetShaderParameter("farbe", GD.Load<Texture2D>($"res://modelle/{tex}_farbe.jpg"));
			m.SetShaderParameter("alpha", GD.Load<Texture2D>($"res://modelle/{tex}_alpha.jpg"));
			return m;
		}
		var rinde = new StandardMaterial3D { AlbedoTexture = GD.Load<Texture2D>("res://texturen/rinde_farbe.jpg"), Roughness = .95f };
		nadel = Netz("nadel", Karte("nadel")); stamm = Netz("stamm", rinde);
		laub = Netz("laubK", Karte("laub")); laubS = Netz("laubS", rinde); busch = Netz("busch", Karte("laub"));
		// Fernformen
		var kegel = new CylinderMesh { TopRadius = 0, BottomRadius = 1.9f, Height = 6.2f, RadialSegments = 7 };
		fernNadel = new ArrayMesh(); fernNadel.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, kegel.GetMeshArrays());
		fernNadel.SurfaceSetMaterial(0, new StandardMaterial3D { AlbedoColor = new Color(.08f, .15f, .08f), Roughness = .95f });
		var kugel = new SphereMesh { Radius = 1.2f, Height = 2.2f, RadialSegments = 8, Rings = 4 };
		fernLaub = new ArrayMesh(); fernLaub.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, kugel.GetMeshArrays());
		fernLaub.SurfaceSetMaterial(0, new StandardMaterial3D { AlbedoColor = new Color(.16f, .26f, .08f), Roughness = .95f });
		// Schilf am Wasser: die Grashalme hoch und schmal gestreckt, kühleres Grün
		var schilfMat = Karte("gras"); schilfMat.Shader = new Shader { Code = schilfMat.Shader.Code.Replace("ALBEDO = texture(farbe, UV).rgb;", "ALBEDO = texture(farbe, UV).rgb * vec3(1.5, 1.6, 1.1);") };
		schilf = Netz("gras", schilfMat);
		fels = Modelle.Lade("fels").Netz;
		felsMat = new StandardMaterial3D { AlbedoTexture = GD.Load<Texture2D>("res://modelle/fels_farbe.jpg"), Roughness = .9f, AlbedoColor = new Color(.85f, .84f, .8f) };
		rausch = Rauschen(N, 71);
		for (int i = 0; i < NK * NK; i++) Neu.Add(i);
	}

	/// <summary>Weiches Rauschen 0…1 aus zwei Oktaven (eigener Zufall, fest für jede Karte)</summary>
	static float[] Rauschen(int n, int saat)
	{
		var r = new Welt.Zufall(saat); var f = new float[n * n];
		foreach (var (zellen, gewicht) in new[] { (9, .6f), (27, .4f) })
		{
			int g = zellen + 1; var gr = new float[g * g]; for (int i = 0; i < gr.Length; i++) gr[i] = (float)r.F();
			for (int y = 0; y < n; y++)
				for (int x = 0; x < n; x++)
				{
					float fx = (float)x / n * zellen, fy = (float)y / n * zellen; int i = (int)fx, j = (int)fy; float u = fx - i, v = fy - j, s = u * u * (3 - 2 * u), q = v * v * (3 - 2 * v);
					float a = gr[j * g + i], b = gr[j * g + i + 1], c = gr[(j + 1) * g + i], d = gr[(j + 1) * g + i + 1];
					f[y * n + x] += gewicht * ((a * (1 - s) + b * s) * (1 - q) + (c * (1 - s) + d * s) * q);
				}
		}
		return f;
	}

	/// <summary>Nächster Waldrand von (cx, cy) aus: Stelle davor und Blickrichtung zum Wald (für Bilder)</summary>
	public (float x, float z, float gieren) Waldrand(int cx, int cy)
	{
		for (int r = 40; r < 400; r += 2)
			for (int a = 0; a < 64; a++)
			{
				float w = a / 64f * Mathf.Tau; int x = cx + (int)(MathF.Cos(w) * r), y = cy + (int)(MathF.Sin(w) * r);
				if (x < 20 || y < 20 || x >= N - 20 || y >= N - 20) continue;
				if (rausch[y * N + x] < .66f || sim.grid[y * N + x] != 0) continue;
				float px = cx + MathF.Cos(w) * (r - 16), pz = cy + MathF.Sin(w) * (r - 16);
				int pi = (int)pz * N + (int)px; if (sim.W.Ter[pi] < 1 || sim.grid[pi] != 0) continue;
				return (px, pz, MathF.Atan2(-(x - px), -(y - pz)));
			}
		return (cx, cy, 0);
	}

	/// <summary>Steht hier (vermutlich) Wald? Für die Wahl freier Bildstandorte</summary>
	public bool Wald(int x, int y) => rausch[Math.Clamp(y, 0, N - 1) * N + Math.Clamp(x, 0, N - 1)] > .54f;

	public void Aktualisieren()
	{
		int budget = 8;
		foreach (int k in new List<int>(Neu)) { if (budget-- <= 0) break; Neu.Remove(k); BaueKachel(k % NK, k / NK); }
	}

	void BaueKachel(int kx, int ky)
	{
		int k = ky * NK + kx;
		if (kacheln[k] != null) foreach (var n in kacheln[k]) n.QueueFree();
		kacheln[k] = new List<Node3D>();
		var w = sim.W;
		var L = new Dictionary<string, List<Transform3D>>();
		void Put(string art, Transform3D t) { if (!L.TryGetValue(art, out var l)) L[art] = l = new(); l.Add(t); }
		// Abstand (in Feldern, gekappt bei 5) zum nächsten Bauwerk: Bäume brauchen 4, Büsche und Felsen 2 Felder Luft,
		// damit keine Krone in Bänder oder Maschinen wächst
		const int RAND = 5, KR = K + 2 * RAND;
		var ab = new byte[KR * KR];
		for (int j = 0; j < KR; j++)
			for (int i = 0; i < KR; i++)
			{
				int gx = kx * K - RAND + i, gy = ky * K - RAND + j;
				bool bau = gx >= 0 && gy >= 0 && gx < N && gy < N && sim.grid[gy * N + gx] != 0;
				ab[j * KR + i] = bau ? (byte)0 : (byte)RAND;
			}
		// Chebyshev-Abstand: zwei Durchläufe
		for (int j = 0; j < KR; j++) for (int i = 0; i < KR; i++)
			{
				int v = ab[j * KR + i];
				if (i > 0) v = Math.Min(v, ab[j * KR + i - 1] + 1); if (j > 0) v = Math.Min(v, ab[(j - 1) * KR + i] + 1);
				if (i > 0 && j > 0) v = Math.Min(v, ab[(j - 1) * KR + i - 1] + 1); if (i < KR - 1 && j > 0) v = Math.Min(v, ab[(j - 1) * KR + i + 1] + 1);
				ab[j * KR + i] = (byte)v;
			}
		for (int j = KR - 1; j >= 0; j--) for (int i = KR - 1; i >= 0; i--)
			{
				int v = ab[j * KR + i];
				if (i < KR - 1) v = Math.Min(v, ab[j * KR + i + 1] + 1); if (j < KR - 1) v = Math.Min(v, ab[(j + 1) * KR + i] + 1);
				if (i < KR - 1 && j < KR - 1) v = Math.Min(v, ab[(j + 1) * KR + i + 1] + 1); if (i > 0 && j < KR - 1) v = Math.Min(v, ab[(j + 1) * KR + i - 1] + 1);
				ab[j * KR + i] = (byte)v;
			}
		for (int y = ky * K; y < ky * K + K; y++)
			for (int x = kx * K; x < kx * K + K; x++)
			{
				if (x < 3 || y < 3 || x >= N - 3 || y >= N - 3) continue;
				int i = y * N + x;
				if (w.Ter[i] < 1 || w.Ore[i] != 0 || w.F[i] != 0 || sim.grid[i] != 0) continue;
				uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663); h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15;
				float r1 = (h & 0xffff) / 65536f, r2 = ((h >> 16) & 0xffff) / 65536f;
				double dz = Math.Sqrt((x - CX) * (x - CX) + (y - CX) * (y - CX));
				if (dz < 36) continue;
				float n = rausch[i];
				int abstand = ab[(y - ky * K + RAND) * KR + (x - kx * K + RAND)];
				float hBoden = YL(w.Ter[i]);
				// Wald: dichte Tannen, am Rand Laubbäume und Büsche (dichter als früher, wie in der HTML-Fassung)
				bool amWasser = w.Ter[i - 1] == 0 || w.Ter[i + 1] == 0 || w.Ter[i - N] == 0 || w.Ter[i + N] == 0;
				bool amErz = w.Ore[i - 3] != 0 || w.Ore[i + 3] != 0 || w.Ore[i - 3 * N] != 0 || w.Ore[i + 3 * N] != 0 || w.Ore[i - 2 * N - 2] != 0 || w.Ore[i + 2 * N + 2] != 0;
				float r3 = ((h >> 5) & 1023) / 1024f;
				if (amWasser && r1 < .6f)
				{
					for (int q = 0; q < 2; q++)
					{
						float s = .7f + ((r2 + q * .37f) % 1) * .5f;
						Put("schilf", new Transform3D(new Basis(Vector3.Up, r1 * 30 + q * 2).Scaled(new Vector3(s * .45f, s * 1.5f, s * .45f)), new Vector3(x + .2f + ((r3 + q * .5f) % 1) * .6f, hBoden - .05f, y + .2f + ((r2 + q * .29f) % 1) * .6f)));
					}
					continue;
				}
				// Felsen: um Erzfelder gehäuft, sonst vereinzelt im Wald
				if (abstand >= 2 && ((amErz && r1 < .09f) || (n > .55f && r1 > .985f) || r1 > .9985f))
				{
					float s = .25f + r2 * (amErz ? .55f : .9f);
					var bf = new Basis(new Vector3(r2 - .5f, 1, r3 - .5f).Normalized(), r1 * 50).Scaled(new Vector3(s * (1 + r3 * .6f), s * (.6f + r2 * .5f), s));
					Put("fels", new Transform3D(bf, new Vector3(x + .5f, hBoden - .1f * s, y + .5f)));
					continue;
				}
				if (abstand < 2) continue;
				if (n > .56f && r1 < .62f && abstand >= 3)
				{
					float s = .36f + r2 * .34f, px = x + .2f + r2 * .6f, pz = y + .2f + ((h >> 7) & 255) / 255f * .6f;
					var b = new Basis(Vector3.Up, r1 * 40).Scaled(new Vector3(s, s, s));
					Put("nadel", new Transform3D(b, new Vector3(px, hBoden + 3.4f * s, pz)));
					Put("stamm", new Transform3D(b, new Vector3(px, hBoden + .8f * s, pz)));
				}
				else if (n > .49f && r1 < .1f && abstand >= 4)
				{
					float s = .75f + r2 * .7f, px = x + .2f + r2 * .6f, pz = y + .5f;
					var b = new Basis(Vector3.Up, r1 * 60).Scaled(new Vector3(s, s, s));
					Put("laub", new Transform3D(b, new Vector3(px, hBoden, pz)));
					Put("laubS", new Transform3D(b, new Vector3(px, hBoden, pz)));
				}
				else if ((n > .44f && r1 < .1f) || r1 < .012f)
				{
					float s = .7f + r2 * .9f;
					Put("busch", new Transform3D(new Basis(Vector3.Up, r2 * 6).Scaled(new Vector3(s, s, s)), new Vector3(x + r1 * 10 % 1, hBoden, y + r2)));
				}
			}
		void Gruppe(string art, Mesh m, List<Transform3D> l, float von, float bis, bool schatten = true)
		{
			var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = m, InstanceCount = l.Count };
			for (int i = 0; i < l.Count; i++) mm.SetInstanceTransform(i, l[i]);
			var mi = new MultiMeshInstance3D { Multimesh = mm, VisibilityRangeBegin = von, VisibilityRangeEnd = bis, CastShadow = schatten ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off };
			AddChild(mi); kacheln[k].Add(mi);
		}
		const float NAH = 100; // danach Kegel/Kugeln – spart in der Ich-Perspektive Millionen Dreiecke
		if (L.TryGetValue("nadel", out var na)) { Gruppe("nadel", nadel, na, 0, NAH); Gruppe("stamm", stamm, L["stamm"], 0, NAH, false); Gruppe("fern", fernNadel, na.ConvertAll(t => new Transform3D(t.Basis, t.Origin - new Vector3(0, .3f * t.Basis.Scale.Y, 0))), NAH, 0, false); }
		if (L.TryGetValue("laub", out var la)) { Gruppe("laub", laub, la, 0, NAH); Gruppe("laubS", laubS, L["laubS"], 0, NAH, false); Gruppe("fernL", fernLaub, la.ConvertAll(t => new Transform3D(t.Basis, t.Origin + new Vector3(0, 2.5f * t.Basis.Scale.Y, 0))), NAH, 0, false); }
		if (L.TryGetValue("busch", out var bu)) Gruppe("busch", busch, bu, 0, 70, false);
		if (L.TryGetValue("schilf", out var sc)) Gruppe("schilf", schilf, sc, 0, 60, false);
		if (L.TryGetValue("fels", out var fe)) { Gruppe("fels", fels, fe, 0, 220, false); ((GeometryInstance3D)kacheln[k][^1]).MaterialOverride = felsMat; }
	}
}
