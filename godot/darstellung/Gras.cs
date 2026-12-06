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
render_mode cull_disabled;
uniform sampler2D farbe : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D alpha : filter_linear_mipmap;
void vertex() {
	vec3 wp = (MODEL_MATRIX * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
	float w = sin(TIME * 1.6 + wp.x * 0.31 + wp.z * 0.23) * 0.6 + sin(TIME * 2.7 + wp.x * 0.9 - wp.z * 0.4) * 0.3;
	float h = UV2.x;
	// Wie der Boden beleuchten: Halme haben keine sinnvolle Flächennormale
	NORMAL = vec3(0.0, 1.0, 0.0);
	VERTEX.x += w * 0.13 * h * h;
	VERTEX.z += w * 0.07 * h * h;
}
void fragment() {
	ALBEDO = texture(farbe, UV).rgb * vec3(2.0, 2.3, 1.7);
	ALPHA = texture(alpha, UV).g;
	ALPHA_SCISSOR_THRESHOLD = 0.4;
	ROUGHNESS = 0.9;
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
				for (int k = 0; k < 3; k++)
				{
					double hh = Math.Sin(i * 12.9898 + k * 78.233) * 43758.5453; float r = (float)(hh - Math.Floor(hh)), r2 = r * 7.31f % 1, r3 = r * 13.7f % 1;
					if (r3 < .12f) continue;
					float sc = (.75f + r2 * .6f) * Math.Min(1, (RADIUS - d) / 8f);
					var b = new Basis(Vector3.Up, r3 * Mathf.Tau).Scaled(new Vector3(sc * .7f, sc * (.22f + r * .14f), sc * .7f));
					l.Add(new Transform3D(b, new Vector3(x + .15f + r * .7f, YL(lv), y + .15f + r2 * .7f)));
				}
			}
		var mm = mi.Multimesh;
		mm.InstanceCount = l.Count;
		for (int i = 0; i < l.Count; i++) mm.SetInstanceTransform(i, l[i]);
	}
}
