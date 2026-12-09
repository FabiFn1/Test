// Lädt die in Blender gebauten Modelle (godot/modelle/*.json + Atlas-Texturen) als Godot-Netze.
// Je Teil eine Fläche: "Atlas" (gebackene Farbe, Rauheit/Metall, Normalen), "Glut", das laufende "Band", der eingefärbte "Rahmen"
// oder ein schlichtes Spielmaterial. Drehende Teile (spin) liegen relativ zu ihrem Drehpunkt vor und werden hier wieder hingesetzt.
using System;
using System.Collections.Generic;
using Godot;

namespace Schichtwerk;

public sealed class Modell
{
	public ArrayMesh Netz;
	public List<(int flaeche, Vector3 drehpunkt)> Drehteile = new();
	public Aabb Box;
}

public static class Modelle
{
	static readonly Dictionary<string, Modell> cache = new();
	static ShaderMaterial bandMat, bandStill;
	static StandardMaterial3D rahmenMat;
	static readonly Dictionary<string, Color> farben = new()
	{
		["Glut"] = new Color(1f, .45f, .1f), ["Lack_Gelb"] = new Color(.85f, .62f, .1f), ["Lack_Blau"] = new Color(.1f, .25f, .5f),
		["Lack_Dunkel"] = new Color(.12f, .12f, .13f), ["Stahl_Verzinkt"] = new Color(.6f, .62f, .63f), ["Lack_Grau"] = new Color(.45f, .47f, .48f), ["Lack_Rot"] = new Color(.55f, .1f, .07f),
	};

	public static bool Vorhanden(string name) => FileAccess.FileExists($"res://modelle/{name}.json");

	static float[] Floats(string b64) { var raw = Convert.FromBase64String(b64); var f = new float[raw.Length / 4]; Buffer.BlockCopy(raw, 0, f, 0, raw.Length); return f; }

	static int[] Indizes(string b64, int ecken)
	{
		var raw = Convert.FromBase64String(b64);
		int[] a;
		if (ecken < 65536) { a = new int[raw.Length / 2]; for (int k = 0; k < a.Length; k++) a[k] = BitConverter.ToUInt16(raw, k * 2); }
		else { a = new int[raw.Length / 4]; Buffer.BlockCopy(raw, 0, a, 0, raw.Length); }
		// three.js zählt Dreiecke gegen den Uhrzeigersinn als Vorderseite, Godot im Uhrzeigersinn
		for (int k = 0; k < a.Length; k += 3) (a[k + 1], a[k + 2]) = (a[k + 2], a[k + 1]);
		return a;
	}

	public static StandardMaterial3D AtlasMaterial(string name)
	{
		var m = new StandardMaterial3D
		{
			AlbedoTexture = GD.Load<Texture2D>($"res://modelle/{name}_farbe.jpg"),
			AlbedoColor = new Color(1.1f, 1.08f, 1.05f),
			Roughness = 1, Metallic = .45f,
			NormalEnabled = true, NormalTexture = GD.Load<Texture2D>($"res://modelle/{name}_normal.jpg"),
			TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
		};
		var orm = GD.Load<Texture2D>($"res://modelle/{name}_orm.jpg");
		m.RoughnessTexture = orm; m.RoughnessTextureChannel = BaseMaterial3D.TextureChannel.Green;
		m.MetallicTexture = orm; m.MetallicTextureChannel = BaseMaterial3D.TextureChannel.Blue;
		return m;
	}

	/// <summary>Laufender Gurt: dunkles Gummi mit hellen Laufpfeilen; tempo 0 = stehend (Kreuzung)</summary>
	public static ShaderMaterial BandMaterial(bool laeuft = true)
	{
		if (laeuft && bandMat != null) return bandMat;
		if (!laeuft && bandStill != null) return bandStill;
		if (!RenderingServer.GlobalShaderParameterGetList().Contains("band_fern_ab")) RenderingServer.GlobalShaderParameterAdd("band_fern_ab", RenderingServer.GlobalShaderParameterType.Float, 1e6f);
		var s = new Shader
		{
			Code = @"shader_type spatial;
uniform float tempo = 1.6;
// Ab diesem Abstand (m) zeigt der Gurt statt einzelner Teile eine laufende Ladung (UV-Scroll), Belegung 0…1 aus der Instanzfarbe (Alpha)
global uniform float band_fern_ab;
varying float bel;
void vertex() { bel = COLOR.a; }
void fragment() {
	float u = fract(UV.x - TIME * tempo);
	float v = abs(UV.y - 0.5);
	float pfeil = step(abs(u - 0.5 + v * 0.6), 0.06) * step(v, 0.28);
	vec3 gummi = vec3(0.045, 0.047, 0.05) * (0.85 + 0.3 * fract(sin(dot(floor(UV * 64.0), vec2(12.9, 78.2))) * 43758.5));
	ALBEDO = mix(gummi, vec3(0.55, 0.58, 0.6), pfeil * 0.8);
	float fern = smoothstep(band_fern_ab, band_fern_ab + 20.0, length(VERTEX));
	if (fern > 0.0 && tempo > 0.0) {
		// vier Teile je Feld, laufen mit dem Band; ob ein Platz belegt ist, entscheidet ein fester Zufall je Platz gegen die Belegung
		float q = UV.x * 4.0 - TIME * tempo * 4.0;
		float platz = floor(q);
		float da = step(fract(sin(platz * 91.7 + 3.1) * 43758.5), bel);
		float kiste = step(fract(q), 0.62) * step(v, 0.3) * da;
		ALBEDO = mix(ALBEDO, vec3(0.62, 0.5, 0.36), kiste * fern);
	}
	ROUGHNESS = 0.85;
}"
		};
		var m = new ShaderMaterial { Shader = s };
		if (!laeuft) { m.SetShaderParameter("tempo", 0f); bandStill = m; } else bandMat = m;
		return m;
	}

	static Material Material(string teil, string name)
	{
		switch (teil)
		{
			case "Atlas": return AtlasMaterial(name);
			case "Band": return BandMaterial(true);
			case "BandStill": return BandMaterial(false);
			case "Rahmen":
				// Farbe je Bandstufe kommt als Instanzfarbe
				return rahmenMat ??= new StandardMaterial3D { VertexColorUseAsAlbedo = true, AlbedoColor = new Color(1, 1, 1), Roughness = .45f, Metallic = .5f };
		}
		var m = new StandardMaterial3D { AlbedoColor = farben.GetValueOrDefault(teil, new Color(.5f, .5f, .5f)), Roughness = .5f, Metallic = .3f };
		if (teil == "Glut") { m.EmissionEnabled = true; m.Emission = new Color(1, .4f, .08f); m.EmissionEnergyMultiplier = 3; }
		return m;
	}

	public static Modell Lade(string name)
	{
		if (cache.TryGetValue(name, out var c)) return c;
		var d = Json.ParseString(FileAccess.GetFileAsString($"res://modelle/{name}.json")).AsGodotDictionary();
		var mod = new Modell { Netz = new ArrayMesh() };
		bool erste = true;
		foreach (var tv in d["teile"].AsGodotArray())
		{
			var t = tv.AsGodotDictionary();
			var p = Floats((string)t["p"]); var n = Floats((string)t["n"]); var u = Floats((string)t["u"]);
			int ecken = p.Length / 3;
			var piv = Vector3.Zero;
			if (t.ContainsKey("piv")) { var a = t["piv"].AsGodotArray(); piv = new Vector3((float)a[0], (float)a[1], (float)a[2]); }
			var vs = new Vector3[ecken]; var ns = new Vector3[ecken]; var us = new Vector2[ecken];
			for (int k = 0; k < ecken; k++)
			{
				vs[k] = new Vector3(p[k * 3], p[k * 3 + 1], p[k * 3 + 2]) + piv;
				ns[k] = new Vector3(n[k * 3], n[k * 3 + 1], n[k * 3 + 2]);
				// Blender/three.js: v = 0 unten im Bild; Godot: v = 0 oben
				us[k] = new Vector2(u[k * 2], 1 - u[k * 2 + 1]);
			}
			var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max);
			arr[(int)Mesh.ArrayType.Vertex] = vs; arr[(int)Mesh.ArrayType.Normal] = ns; arr[(int)Mesh.ArrayType.TexUV] = us;
			arr[(int)Mesh.ArrayType.Index] = Indizes((string)t["i"], ecken);
			string m = (string)t["m"];
			var st = new SurfaceTool();
			st.CreateFromArrays(arr);
			if (m == "Atlas") st.GenerateTangents();
			st.SetMaterial(Material(m, name));
			st.Commit(mod.Netz);
			int fl = mod.Netz.GetSurfaceCount() - 1;
			if (t.ContainsKey("spin")) mod.Drehteile.Add((fl, piv));
			var box = new Aabb(vs[0], Vector3.Zero); foreach (var v in vs) box = box.Expand(v);
			mod.Box = erste ? box : mod.Box.Merge(box); erste = false;
		}
		cache[name] = mod;
		return mod;
	}
}
