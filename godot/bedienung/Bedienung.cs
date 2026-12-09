// Bedienung wie in src/ui/19-bedienung.js: Werkzeug wählen, Vorschau, Klick baut, Bänder und Gleise ziehen (Kreuzungen entstehen von selbst),
// Fundamente als Fläche aufziehen, Abriss mit gedrückter Taste, R dreht, F übernimmt das Bauwerk unter dem Zeiger, Rechtsklick legt das Werkzeug weg.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using static Schichtwerk.Welt;

namespace Schichtwerk;

public partial class Bedienung : Node3D
{
	Spiel spiel;
	Sim sim => spiel.Sim;
	public string Werkzeug;           // null = Auswahl, "x" = Abriss, "fx" = Fundament abreißen, sonst Bauwerk
	public int Rot;
	public Ent Auswahl;
	public (int x, int y)? Zeiger;    // Feld unter dem Mauszeiger
	Vector2 zeigerFein;
	/// <summary>Feld genau unter dem Mauszeiger (ohne Versatz für große Bauwerke)</summary>
	public (int x, int y) FeinFeld => ((int)Math.Floor(zeigerFein.X), (int)Math.Floor(zeigerFein.Y));
	(int x, int y)? ziehStart;
	bool zieht, abrissZieht;
	Vector2 rechtsStart;
	MultiMeshInstance3D vorschau;
	StandardMaterial3D gut, schlecht;
	MeshInstance3D flaeche, pfeil;
	public event Action Geaendert;

	public void Starte(Spiel s)
	{
		spiel = s;
		gut = new StandardMaterial3D { AlbedoColor = new Color(.3f, 1, .45f, .45f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
		schlecht = new StandardMaterial3D { AlbedoColor = new Color(1, .3f, .25f, .45f), Transparency = BaseMaterial3D.TransparencyEnum.Alpha, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded };
		vorschau = new MultiMeshInstance3D { Multimesh = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, InstanceCount = 512 }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
		vorschau.Multimesh.VisibleInstanceCount = 0;
		AddChild(vorschau);
		flaeche = new MeshInstance3D { Mesh = new BoxMesh { Size = Vector3.One }, Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
		AddChild(flaeche);
		// Gelber Pfeil am Ausgang großer Maschinen
		var st = new SurfaceTool(); st.Begin(Mesh.PrimitiveType.Triangles); st.SetNormal(Vector3.Up);
		// Flaches Dreieck, Spitze nach +X (Ausgangsrichtung bei Drehung 0), von oben im Uhrzeigersinn
		st.AddVertex(new Vector3(-.3f, 0, -.32f)); st.AddVertex(new Vector3(.38f, 0, 0)); st.AddVertex(new Vector3(-.3f, 0, .32f));
		pfeil = new MeshInstance3D { Mesh = st.Commit(), Visible = false, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color(.95f, .75f, .15f), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, CullMode = BaseMaterial3D.CullModeEnum.Disabled } };
		AddChild(pfeil);
	}

	public void WerkzeugSetzen(string k)
	{
		Werkzeug = k; ziehStart = null; zieht = false;
		if (k != null) AuswahlSetzen(null);
		Geaendert?.Invoke();
	}

	public void AuswahlSetzen(Ent e)
	{
		Auswahl = e; Geaendert?.Invoke();
		if (e != null && IchAktiv && spiel.Ich.Gefangen) { Input.MouseMode = Input.MouseModeEnum.Visible; GetViewport().SetInputAsHandled(); }
		else if (e == null && IchAktiv && !spiel.Kamera.Gesperrt) Input.MouseMode = Input.MouseModeEnum.Captured;
	}

	// ---------- Zeigen: Strahl von der Kamera bis zum Gelände (wie pick() im Original) ----------
	bool IchAktiv => spiel.Ich != null && spiel.Ich.An;

	const float BAU_REICHWEITE = 10.5f;
	static float Hoehe(Ent e) => e.k == "mast" ? 3.6f : e.k == "grossmast" ? 5.9f : e.def.S >= 3 ? 2.6f : e.def.S == 2 ? 1.4f : .7f;

	Vector2? Treffer(Vector2 bildschirm)
	{
		if (IchAktiv)
		{
			// Fadenkreuz in der Bildmitte; der Strahl trifft auch Gebäudewände, nicht nur den Boden dahinter
			var c = spiel.Ich.Cam;
			var mitte = spiel.Ich.Gefangen ? GetViewport().GetVisibleRect().Size / 2 : bildschirm;
			Vector3 ur = c.ProjectRayOrigin(mitte), dr = c.ProjectRayNormal(mitte);
			float t = .05f;
			for (int i = 0; i < 900; i++)
			{
				float x = ur.X + dr.X * t, y = ur.Y + dr.Y * t, z = ur.Z + dr.Z * t;
				int tx = (int)Math.Floor(x), tz = (int)Math.Floor(z);
				float g = YL(sim.W.Lv(tx, tz));
				if (y <= g) return new Vector2(x, z);
				var e = sim.At(tx, tz);
				if (e != null && !Sim.IsBelt(e) && y <= g + Hoehe(e)) return new Vector2(x, z);
				if (y < -2 || t > BAU_REICHWEITE) return null; // Bau-Reichweite zu Fuß: etwa 20 m (ein Feld ≈ 2 m)
				t += .04f + t * .012f;
			}
			return null;
		}
		var cam = spiel.Kamera;
		Vector3 o = cam.ProjectRayOrigin(bildschirm), d = cam.ProjectRayNormal(bildschirm);
		if (d.Y >= -1e-3f) return null;
		float top = YL(8), s = Math.Max(0, (o.Y - top) / -d.Y);
		for (int i = 0; i < 4000; i++)
		{
			float x = o.X + d.X * s, y = o.Y + d.Y * s, z = o.Z + d.Z * s;
			if (y <= YL(sim.W.Lv((int)Math.Floor(x), (int)Math.Floor(z))) || y < -2) return new Vector2(x, z);
			s += .12f;
		}
		return null;
	}

	int Groesse => Werkzeug != null && Werkzeug != "x" && Werkzeug != "fx" && Daten.K.ContainsKey(Werkzeug) ? Daten.K[Werkzeug].S : 1;
	(int x, int y) FeldFuer(Vector2 w, int s) => ((int)Math.Floor(w.X - (s - 1) / 2f), (int)Math.Floor(w.Y - (s - 1) / 2f));

	bool IstLinie => Werkzeug != null && (Daten.K.TryGetValue(Werkzeug, out var b) && b.Band || Werkzeug == "gleis" || Werkzeug == "strasse");

	public override void _UnhandledInput(InputEvent ev)
	{
		if (sim == null) return;
		if (IchAktiv && ev is InputEventMouseButton rad && rad.Pressed && (rad.ButtonIndex == MouseButton.WheelUp || rad.ButtonIndex == MouseButton.WheelDown))
		{
			Rot = (Rot + (rad.ButtonIndex == MouseButton.WheelDown ? 1 : 3)) % 4; GetViewport().SetInputAsHandled(); return;
		}
		if (IchAktiv && ev is InputEventMouseButton mb0 && mb0.ButtonIndex == MouseButton.Middle) return;
		if (ev is InputEventMouseMotion mm)
		{
			var w = Treffer(mm.Position);
			if (w == null) { Zeiger = null; return; }
			zeigerFein = w.Value;
			Zeiger = FeldFuer(w.Value, Groesse);
			if (abrissZieht) Abriss();
		}
		else if (ev is InputEventMouseButton mb)
		{
			if (mb.ButtonIndex == MouseButton.Right)
			{
				if (mb.Pressed) rechtsStart = mb.Position;
				else if (mb.Position.DistanceTo(rechtsStart) < 6) { if (Werkzeug != null) WerkzeugSetzen(null); else AuswahlSetzen(null); }
				return;
			}
			if (mb.ButtonIndex != MouseButton.Left) return;
			var w = Treffer(mb.Position);
			if (w == null) return;
			var f = FeldFuer(w.Value, Groesse);
			if (mb.Pressed)
			{
				if (Werkzeug == "x" || Werkzeug == "fx") { abrissZieht = true; Zeiger = f; Abriss(); }
				else if (Werkzeug == "fundament" || Werkzeug == "kx" || IstLinie) { ziehStart = f; zieht = true; }
				else if (Werkzeug != null) { if (AufMir(Werkzeug, f.x, f.y)) sim.Toast("Hier stehst du gerade."); else sim.Place(Werkzeug, f.x, f.y, Rot); }
				else AuswahlSetzen(sim.At((int)Math.Floor(w.Value.X), (int)Math.Floor(w.Value.Y)));
			}
			else
			{
				abrissZieht = false;
				if (zieht && ziehStart != null)
				{
					if (Werkzeug == "fundament") sim.BuildFund(ziehStart.Value, f);
					else if (Werkzeug == "kx") { sim.KomplexNeu(ziehStart.Value, f); WerkzeugSetzen(null); spiel.Oberflaeche.Leitwarte.Zeigen(true); }
					else Linie(ziehStart.Value, f);
				}
				zieht = false; ziehStart = null;
			}
		}
		else if (ev is InputEventKey k && k.Pressed && !k.Echo)
		{
			switch (k.Keycode)
			{
				case Key.R: if (Werkzeug == "fundament") sim.FundUp = (sim.FundUp + 1) % 3; else Rot = (Rot + (k.ShiftPressed ? 3 : 1)) % 4; break;
				case Key.X: WerkzeugSetzen(Werkzeug == "x" ? null : "x"); break;
				case Key.F:
					if (Zeiger != null) { var e = sim.At(Zeiger.Value.x, Zeiger.Value.y); if (e != null && sim.Avail().Contains(e.k)) { WerkzeugSetzen(e.k); Rot = e.r; sim.RezeptvorwahlFuer = e.rez != null ? e.k : null; sim.Rezeptvorwahl = e.rez; } }
					break;
				case Key.Delete:
				case Key.Backspace:
					var ziel = Zeiger != null ? sim.At(Zeiger.Value.x, Zeiger.Value.y) : null; ziel ??= Auswahl;
					if (ziel != null) { sim.Remove(ziel); if (ziel == Auswahl) AuswahlSetzen(null); }
					break;
			}
		}
	}

	bool AufMir(string k, int x, int y)
	{
		if (!IchAktiv || Daten.K[k].Band || k is "strasse" or "gleis") return false;
		var i = spiel.Ich; int s = Daten.K[k].S;
		return i.X + Ich.R > x && i.X - Ich.R < x + s && i.Z + Ich.R > y && i.Z - Ich.R < y + s;
	}

	void Abriss()
	{
		if (Zeiger == null) return;
		var (x, y) = ((int)Math.Floor(zeigerFein.X), (int)Math.Floor(zeigerFein.Y));
		if (Werkzeug == "fx") { sim.RemoveFund(x, y); return; }
		var e = sim.At(x, y);
		if (e != null) { sim.Remove(e); if (e == Auswahl) AuswahlSetzen(null); }
	}

	/// <summary>Weg von a nach b: erst die längere Achse, dann die kürzere; Richtung je Feld (wie linePath im Original)</summary>
	public List<(int x, int y, int d)> LinienWeg((int x, int y) a, (int x, int y) b)
	{
		int dx = b.x - a.x, dy = b.y - a.y, x = a.x, y = a.y, sx = Math.Sign(dx), sy = Math.Sign(dy);
		var t = new List<(int, int)> { (x, y) };
		if (Math.Abs(dx) >= Math.Abs(dy)) { while (x != b.x) { x += sx; t.Add((x, y)); } while (y != b.y) { y += sy; t.Add((x, y)); } }
		else { while (y != b.y) { y += sy; t.Add((x, y)); } while (x != b.x) { x += sx; t.Add((x, y)); } }
		var o = new List<(int, int, int)>();
		for (int i = 0; i < t.Count; i++)
		{
			int d = Rot;
			if (i + 1 < t.Count) { var n = t[i + 1]; d = n.Item1 > t[i].Item1 ? 0 : n.Item1 < t[i].Item1 ? 2 : n.Item2 > t[i].Item2 ? 1 : 3; }
			else if (i > 0) d = o[i - 1].Item3;
			o.Add((t[i].Item1, t[i].Item2, d));
		}
		return o;
	}

	bool KreuzungHier(int x, int y, int d, bool erste, bool letzte)
	{
		if (erste || letzte) return false;
		var e = sim.At(x, y);
		return Sim.IsBelt(e) && e.cv == 0 && e.sl == 0 && e.r % 2 != d % 2 && sim.Avail().Contains("kreuzung");
	}

	void Linie((int x, int y) a, (int x, int y) b)
	{
		var l = LinienWeg(a, b); int n = 0;
		bool band = Daten.K[Werkzeug].Band;
		for (int i = 0; i < l.Count; i++)
		{
			var (x, y, d) = l[i];
			if (band && KreuzungHier(x, y, d, i == 0, i == l.Count - 1)) { if (sim.Place("kreuzung", x, y, d, true)) n++; continue; }
			if (sim.Place(Werkzeug, x, y, band ? d : 0, true)) n++;
			else if (!sim.Afford(Werkzeug)) { sim.Toast("Nicht genug Material: " + sim.KostenText(Werkzeug)); break; }
		}
		if (n == 0 && l.Count == 1 && sim.At(l[0].x, l[0].y) == null) sim.Toast(band ? "Hier kann kein Band liegen." : sim.PlatzGrund(Werkzeug, l[0].x, l[0].y));
	}

	// ---------- Vorschau ----------
	public override void _Process(double delta)
	{
		if (sim == null) return;
		if (IchAktiv && spiel.Ich.Gefangen)
		{
			var w = Treffer(Vector2.Zero);
			if (w != null) { zeigerFein = w.Value; Zeiger = FeldFuer(w.Value, Groesse); if (abrissZieht) Abriss(); } else Zeiger = null;
		}
		var mm = vorschau.Multimesh;
		flaeche.Visible = false; pfeil.Visible = false;
		if (Werkzeug == null || Zeiger == null || Werkzeug == "x" || Werkzeug == "fx") { mm.VisibleInstanceCount = 0; return; }
		var z = Zeiger.Value;
		if (Werkzeug == "fundament" || Werkzeug == "kx")
		{
			mm.VisibleInstanceCount = 0;
			var a = zieht && ziehStart != null ? ziehStart.Value : z;
			int x0 = Math.Min(a.x, z.x), x1 = Math.Max(a.x, z.x), y0 = Math.Min(a.y, z.y), y1 = Math.Max(a.y, z.y);
			int ht = Math.Min(7, sim.W.Lv(a.x, a.y) + sim.FundUp);
			flaeche.Visible = true;
			flaeche.MaterialOverride = Werkzeug == "kx" ? schlecht : gut;
			flaeche.Scale = new Vector3(x1 - x0 + 1, .06f, y1 - y0 + 1);
			flaeche.Position = new Vector3((x0 + x1 + 1) / 2f, YL(Math.Max(ht, sim.W.Lv(a.x, a.y) + (sim.FundUp == 0 ? 1 : 0))) + .03f, (y0 + y1 + 1) / 2f);
			return;
		}
		var liste = new List<(Transform3D t, bool ok, string netz)>();
		string Netz(string k, int x, int y, int d)
		{
			if (!Daten.K[k].Band) return k;
			return k == "leitung" ? "rohr_halb" : "band_s";
		}
		if (zieht && ziehStart != null && IstLinie)
		{
			foreach (var (x, y, d) in LinienWeg(ziehStart.Value, z).Take(400))
				liste.Add((new Transform3D(new Basis(Vector3.Up, -d * Mathf.Pi / 2), new Vector3(x + .5f, YL(sim.W.Lv(x, y)), y + .5f)), sim.CanPlace(Werkzeug, x, y), Netz(Werkzeug, x, y, d)));
		}
		else
		{
			int s = Daten.K[Werkzeug].S;
			if (s > 1 && Werkzeug != "zentrale")
			{
				var o = Sim.OutTile(Werkzeug, z.x, z.y, Rot);
				pfeil.Visible = true;
				// Prisma liegt flach, Spitze zeigt in Ausgangsrichtung
				pfeil.Transform = new Transform3D(new Basis(Vector3.Up, -Rot * Mathf.Pi / 2), new Vector3(o.x + .5f, YL(sim.W.Lv(z.x, z.y)) + .3f, o.y + .5f));
			}
			liste.Add((new Transform3D(new Basis(Vector3.Up, -Rot * Mathf.Pi / 2), new Vector3(z.x + s / 2f, YL(sim.W.Lv(z.x, z.y)), z.y + s / 2f)), sim.CanPlace(Werkzeug, z.x, z.y) && sim.Afford(Werkzeug), Netz(Werkzeug, z.x, z.y, Rot)));
		}
		var netz = spiel.Bauwerke.Netz(liste[0].netz);
		if (netz == null) { mm.VisibleInstanceCount = 0; return; }
		if (mm.Mesh != netz) { mm.VisibleInstanceCount = 0; mm.Mesh = netz; }
		mm.VisibleInstanceCount = Math.Min(liste.Count, mm.InstanceCount);
		for (int i = 0; i < mm.VisibleInstanceCount; i++) mm.SetInstanceTransform(i, liste[i].t);
		vorschau.MaterialOverride = liste.All(q => q.ok) ? gut : schlecht;
	}
}
