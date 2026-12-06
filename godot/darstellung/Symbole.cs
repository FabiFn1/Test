// Symbole: jedes Material wird beim Start einmal als kleines Bild gerendert (seine 3D-Form in Materialfarbe).
// Genutzt im Lager, im Maschinenfenster und schwebend über Maschinen in der Nähe (was sie herstellen, Störungen).
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Schichtwerk;

public partial class Symbole : Node3D
{
	public static Texture2D[] Bild;
	SubViewport vp;
	MeshInstance3D teil;
	Spiel spiel;
	readonly List<(Sprite3D bild, Label3D text)> schilder = new();
	public bool Fertig;

	public void Starte(Spiel s, Dictionary<string, Mesh> formen)
	{
		spiel = s;
		Bild = new Texture2D[Daten.ItemId.Length];
		vp = new SubViewport { Size = new Vector2I(96, 96), TransparentBg = true, OwnWorld3D = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Always };
		AddChild(vp);
		var cam = new Camera3D { Projection = Camera3D.ProjectionType.Orthogonal, Size = .5f, Position = new Vector3(.45f, .45f, .45f) };
		vp.AddChild(cam); cam.LookAt(new Vector3(0, .04f, 0));
		vp.AddChild(new DirectionalLight3D { Rotation = new Vector3(-.9f, .6f, 0), LightEnergy = 1.3f });
		vp.AddChild(new WorldEnvironment { Environment = new Godot.Environment { AmbientLightSource = Godot.Environment.AmbientSource.Color, AmbientLightColor = new Color(.6f, .62f, .66f), AmbientLightEnergy = 1 } });
		teil = new MeshInstance3D(); vp.AddChild(teil);
		Erzeugen(formen);
		for (int i = 0; i < 48; i++)
		{
			var b = new Sprite3D { Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, PixelSize = .007f, Visible = false, NoDepthTest = false };
			var t = new Label3D { Billboard = BaseMaterial3D.BillboardModeEnum.Enabled, PixelSize = .006f, FontSize = 36, OutlineSize = 10, Visible = false, Modulate = new Color(1, .45f, .35f) };
			AddChild(b); AddChild(t); schilder.Add((b, t));
		}
	}

	async void Erzeugen(Dictionary<string, Mesh> formen)
	{
		var mat = new StandardMaterial3D { VertexColorUseAsAlbedo = true, Roughness = .5f };
		for (int i = 0; i < Daten.ItemId.Length; i++)
		{
			var form = Bauwerke.IconArt(Daten.ItemId[i]);
			if (!formen.TryGetValue(form, out var m)) continue;
			// Einfärben wie auf dem Band: Teile mit aV (Alphakanal der Eckfarbe) bekommen die Materialfarbe
			var c = new Color(Daten.ItemFarbe[i] << 8 | 0xff).SrgbToLinear();
			var sm = new ShaderMaterial { Shader = new Shader { Code = "shader_type spatial;\nuniform vec3 tint;\nvoid fragment(){ ALBEDO = COLOR.rgb * mix(vec3(1.0), tint, COLOR.a); ROUGHNESS = 0.5; }" } };
			sm.SetShaderParameter("tint", new Vector3(c.R, c.G, c.B));
			teil.Mesh = m; teil.MaterialOverride = sm;
			await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
			await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
			Bild[i] = ImageTexture.CreateFromImage(vp.GetTexture().GetImage());
		}
		vp.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
		Fertig = true;
	}

	static readonly Dictionary<string, string> STOER = new() { ["noPower"] = "kein Strom", ["defekt"] = "defekt", ["blocked"] = "Ausgang voll", ["off"] = "aus" };

	/// <summary>Schilder über Maschinen in der Nähe: was sie herstellen, darunter Störungen</summary>
	public void Schilder(Vector3 mitte, float weite)
	{
		var sim = spiel.Sim;
		int n = 0;
		if (Fertig)
			foreach (var e in sim.machines.Where(e => Math.Abs(e.x - mitte.X) < weite && Math.Abs(e.y - mitte.Z) < weite).OrderBy(e => Math.Abs(e.x - mitte.X) + Math.Abs(e.y - mitte.Z)))
			{
				if (n >= schilder.Count) break;
				int prod = e.rez != null ? Daten.Rez[e.rez].Out : e.ore > 0 ? Daten.Item[Welt.ORES[e.ore]] : -1;
				string st = e.bau > 0 ? "Baustelle" : STOER.GetValueOrDefault(e.st);
				if (prod < 0 && st == null) continue;
				var (b, t) = schilder[n++];
				float h = Welt.YL(e.z) + (e.def.S >= 3 ? 3.4f : 2.2f);
				var p = new Vector3(e.x + e.def.S / 2f, h, e.y + e.def.S / 2f);
				b.Visible = prod >= 0 && Bild[prod] != null; if (b.Visible) { b.Texture = Bild[prod]; b.Position = p; }
				t.Visible = st != null; if (t.Visible) { t.Text = st; t.Position = p - new Vector3(0, .45f, 0); t.Modulate = st == "Baustelle" ? new Color(.95f, .75f, .2f) : new Color(1, .45f, .35f); }
			}
		for (int i = n; i < schilder.Count; i++) { schilder[i].bild.Visible = false; schilder[i].text.Visible = false; }
	}
}
