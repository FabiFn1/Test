// Gras in der Nähe: Büschel aus dem Gras-Atlas (blender/pflanzen.py, CC0), die sich im Wind wiegen.
// Nur rund um den Spieler bzw. die Kamera, neu verteilt, sobald man sich ein paar Felder bewegt hat.
using System;
using System.Collections.Generic;
using Godot;
using static Schichtwerk.Welt;

namespace Schichtwerk;

public partial class Gras : Node3D
{
	Sim sim;
	MultiMeshInstance3D mi;
	Vector2 zuletzt = new(-999, -999);
	int version = -1;
	const int RADIUS = 30;

	public void Starte(Sim s)
	{
		sim = s;
		var d = Json.ParseString(FileAccess.GetFileAsString("res://modelle/pflanzen.json")).AsGodotDictionary()["gras"].AsGodotDictionary();
		float[] F(string n) { var raw = Convert.FromBase64String((string)d[n]); var f = new float[raw.Length / 4]; Buffer.BlockCopy(raw, 0, f, 0, raw.Length); return f; }
		var p = F("p"); var nn = F("n"); var u = F("u"); var gh = F("gh");
		var raw = Convert.FromBase64String((string)d["i"]); var idx = new int[raw.Length / 2];
		for (int k = 0; k < idx.Length; k++) idx[k] = BitConverter.ToUInt16(raw, k * 2);
		for (int k = 0; k < idx.Length; k += 3) (idx[k + 1], idx[k + 2]) = (idx[k + 2], idx[k + 1]);
		int n = p.Length / 3; var vs = new Vector3[n]; var ns = new Vector3[n]; var us = new Vector2[n]; var u2 = new Vector2[n];
		for (int k = 0; k < n; k++) { vs[k] = new Vector3(p[k * 3], p[k * 3 + 1], p[k * 3 + 2]); ns[k] = new Vector3(nn[k * 3], nn[k * 3 + 1], nn[k * 3 + 2]); us[k] = new Vector2(u[k * 2], 1 - u[k * 2 + 1]); u2[k] = new Vector2(gh[k], 0); }
		var arr = new Godot.Collections.Array(); arr.Resize((int)Mesh.ArrayType.Max);
		arr[(int)Mesh.ArrayType.Vertex] = vs; arr[(int)Mesh.ArrayType.Normal] = ns; arr[(int)Mesh.ArrayType.TexUV] = us; arr[(int)Mesh.ArrayType.TexUV2] = u2; arr[(int)Mesh.ArrayType.Index] = idx;
		var mesh = new ArrayMesh(); mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
		var m = new ShaderMaterial
		{
			Shader = new Shader
			{
				Code = @"shader_type spatial;
render_mode cull_disabled, diffuse_lambert_wrap, specular_disabled;
uniform sampler2D farbe : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D alpha : filter_linear_mipmap;
uniform vec3 wurzel : source_color = vec3(0.16, 0.24, 0.07);
uniform vec3 spitze : source_color = vec3(0.62, 0.74, 0.26);
varying float hoch;
void vertex() {
	vec3 wp = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
	// Wind: langsame Böen, die über die Wiese wandern, plus feines Zittern
	float boe = sin(TIME * 0.7 + wp.x * 0.05 + wp.z * 0.035) * 0.5 + 0.5;
	float w = (sin(TIME * 1.6 + wp.x * 0.31 + wp.z * 0.23) * 0.6 + sin(TIME * 2.7 + wp.x * 0.9 - wp.z * 0.4) * 0.3) * (0.45 + boe * 0.75);
	float h = UV2.x; hoch = h;
	// Halme haben keine sinnvolle Flächennormale: nach oben, an der Spitze leicht zur Seite (weicheres Licht)
	NORMAL = normalize(vec3(VERTEX.x * 0.6 * h, 1.0, VERTEX.z * 0.6 * h));
	// Halme zur Mitte hin aufrichten: die Spitzen rücken nach innen, das Büschel steht statt flach zu liegen
	// V-förmig aufgefächert: unten schmal gebündelt, oben breiter
	VERTEX.xz *= mix(0.55, 1.35, h);
	VERTEX.x += w * 0.14 * h * h;
	VERTEX.z += w * 0.08 * h * h;
}
void fragment() {
	vec3 t = texture(farbe, UV).rgb;
	float hell = clamp(dot(t, vec3(0.3, 0.59, 0.11)) * 2.2, 0.55, 1.25);
	// Verlauf von dunkler Wurzel zu hellem sonnengelb-grünem Halm, die Textur liefert nur noch die Zeichnung
	ALBEDO = mix(wurzel, spitze, smoothstep(0.0, 1.0, hoch)) * hell;
	ALPHA = texture(alpha, UV).g;
	ALPHA_SCISSOR_THRESHOLD = 0.4;
	ROUGHNESS = 0.95;
	// etwas Licht scheint durch die Halme
	BACKLIGHT = vec3(0.25, 0.3, 0.1) * hoch;
	AO = mix(0.55, 1.0, hoch); AO_LIGHT_AFFECT = 0.3;
}"
			}
		};
		m.SetShaderParameter("farbe", GD.Load<Texture2D>("res://modelle/gras_farbe.jpg"));
		m.SetShaderParameter("alpha", GD.Load<Texture2D>("res://modelle/gras_alpha.jpg"));
		mesh.SurfaceSetMaterial(0, m);
		mi = new MultiMeshInstance3D { Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
		AddChild(mi);
	}

	public void Sichtbar(bool an, Vector3 mitte)
	{
		mi.Visible = an;
		if (!an) return;
		var c = new Vector2(mitte.X, mitte.Z);
		if (c.DistanceTo(zuletzt) < 6 && version == sim.Version) return;
		zuletzt = c; version = sim.Version;
		var w = sim.W; var l = new List<Transform3D>();
		int cx = (int)c.X, cz = (int)c.Y;
		for (int y = cz - RADIUS; y <= cz + RADIUS; y++)
			for (int x = cx - RADIUS; x <= cx + RADIUS; x++)
			{
				if (x < 1 || y < 1 || x >= N - 1 || y >= N - 1) continue;
				float d = MathF.Sqrt((x - cx) * (x - cx) + (y - cz) * (y - cz)); if (d > RADIUS) continue;
				int i = y * N + x, lv = w.Ter[i];
				if (lv < 1 || w.Ore[i] != 0 || sim.grid[i] != 0 || w.F[i] > lv) continue;
				for (int k = 0; k < 8; k++)
				{
					double hh = Math.Sin(i * 12.9898 + k * 78.233) * 43758.5453; float r = (float)(hh - Math.Floor(hh)), r2 = r * 7.31f % 1, r3 = r * 13.7f % 1;
					if (r3 < .1f) continue;
					// kompakt und aufrecht: schmal in der Breite, dafür höher (vorher breit und flach wie Sterne)
					float sc = (.5f + r2 * .4f) * Math.Min(1, (RADIUS - d) / 8f);
					var b = new Basis(Vector3.Up, r3 * Mathf.Tau).Scaled(new Vector3(sc * .3f, sc * (.45f + r * .45f), sc * .3f));
					l.Add(new Transform3D(b, new Vector3(x + .08f + r * .84f, YL(lv), y + .08f + r2 * .84f)));
				}
			}
		var mm = mi.Multimesh;
		mm.InstanceCount = l.Count;
		for (int i = 0; i < l.Count; i++) mm.SetInstanceTransform(i, l[i]);
	}
}
