// Hauptknoten der Godot-Fassung: Simulation, Darstellung, Bedienung und Oberfläche.
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Collections.Generic;
using Godot;

namespace Schichtwerk;

public partial class Spiel : Node3D
{
	public Sim Sim;
	public Kamera Kamera;
	public Gelaende Gelaende;
	public Bauwerke Bauwerke;
	public Natur Natur;
	public Bedienung Bedienung;
	public Ich Ich;
	public Gras Gras;
	public Klang Klang;
	public Symbole Symbole;
	public Atmosphaere Atmosphaere;
	public Verschleiss Verschleiss;
	public float Nacht;
	public Oberflaeche Oberflaeche;
	double autoT;
	public int Platz = 1;
	string PFAD => $"user://spielstand_{Platz}.json";
	public bool PlatzBelegt(int n) => FileAccess.FileExists($"user://spielstand_{n}.json");
	public Titel Titel;
	DirectionalLight3D sonne, mond;
	ProceduralSkyMaterial himmel;
	public bool TagNacht = true;
	WorldEnvironment umgebung;
	double zeit;
	public string SchattenStufe = "hoch"; // hoch, niedrig, aus
	// Die Simulation rechnet auf einem eigenen Kern, während Godot das Bild zeichnet:
	// gestartet nach allen _Process-Aufrufen (FramePreDraw), abgewartet vor der nächsten Eingabe bzw. dem nächsten Bild.
	Task simTask;
	double simDt;
	public double SimMs;

	public void WarteSim() { if (simTask != null) { simTask.Wait(); simTask = null; } }

	void StarteSim()
	{
		if (Sim == null || simTask != null || simDt <= 0) return;
		double dt = simDt; simDt = 0;
		simTask = Task.Run(() => { var t0 = System.Diagnostics.Stopwatch.GetTimestamp(); Sim.Takt(dt); SimMs = SimMs * .9 + System.Diagnostics.Stopwatch.GetElapsedTime(t0).TotalMilliseconds * .1; });
	}

	(Vector3, float)? drohneVon;
	public override void _Input(InputEvent ev)
	{
		WarteSim();
		if (ev is InputEventKey k && k.Pressed && !k.Echo && k.Keycode == Key.P && !Kamera.Gesperrt && Titel == null)
		{
			if (Ich.An) Ich.Ausschalten(); else Ich.Einschalten();
			drohneVon = null;
			GetViewport().SetInputAsHandled();
		}
		// B: Bau-Drohne – vom Spieler aus schnell steil nach oben in eine nahe Bauübersicht und mit B wieder zurück an dieselbe Stelle
		if (ev is InputEventKey kb && kb.Pressed && !kb.Echo && kb.Keycode == Key.B && !Kamera.Gesperrt && Titel == null)
		{
			if (Ich.An) { drohneVon = (new Vector3(Ich.X, 0, Ich.Z), Ich.Gieren); Ich.Ausschalten(); Kamera.Setze(new Vector3(Ich.X - MathF.Sin(Ich.Gieren) * 6, 0, Ich.Z - MathF.Cos(Ich.Gieren) * 6), 34); Kamera.Neigung = 1.05f; }
			else if (drohneVon is var (ort, gw)) { Ich.Einschalten(ort); Ich.Gieren = gw; drohneVon = null; }
			else { Ich.Einschalten(); }
			GetViewport().SetInputAsHandled();
		}
	}

	public override void _Ready()
	{
		var args = OS.GetCmdlineUserArgs();
		// Kantenglättung: MSAA 2× für Geometriekanten (Träger, Geländer, Bänder) plus TAA gegen Flimmern feiner Details und Alpha-Kanten
		var vp = GetViewport(); vp.Msaa3D = Viewport.Msaa.Msaa2X; vp.UseTaa = true; vp.ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Disabled;
		if (args.Contains("--pruefung")) { int f = Pruefung.Lauf(); GetTree().Quit(f == 0 ? 0 : 1); return; }
		ProcessPriority = -100; // vor allen anderen Knoten: erst auf die Simulation warten, dann lesen
		RenderingServer.FramePreDraw += StarteSim;
		Daten.Laden(FileAccess.GetFileAsString("res://daten/spiel.json"));
		Sim = new Sim();
		// Alter Spielstand (vor den Plätzen) wird Platz 1
		if (FileAccess.FileExists("user://spielstand.json") && !PlatzBelegt(1)) DirAccess.RenameAbsolute(ProjectSettings.GlobalizePath("user://spielstand.json"), ProjectSettings.GlobalizePath("user://spielstand_1.json"));
		EinstellungenPlatz();
		string extra = args.FirstOrDefault(a => a.StartsWith("--stand="))?.Substring(8);
		if (args.Contains("--messen")) extra = "res://daten/schau4.json";
		if (extra != null) Sim.Laden(extra.StartsWith("res://") ? FileAccess.GetFileAsString(extra) : System.IO.File.ReadAllText(extra));
		else if (!(FileAccess.FileExists(PFAD) && !args.Contains("--neu") && LadeDatei())) Sim.Fresh();
		Welt();
		Gelaende = new Gelaende(); AddChild(Gelaende); Gelaende.Starte(Sim); Gelaende.Aktualisieren(true);
		Bauwerke = new Bauwerke(); AddChild(Bauwerke); Bauwerke.Starte(Sim);
		Natur = new Natur(); AddChild(Natur); Natur.Starte(Sim);
		Symbole = new Symbole(); AddChild(Symbole); Symbole.Starte(this, Bauwerke.Formen);
		Atmosphaere = new Atmosphaere(); AddChild(Atmosphaere); Atmosphaere.Starte(this);
		Verschleiss = new Verschleiss(); AddChild(Verschleiss); Verschleiss.Starte(this);
		var z = Sim.Zentrale;
		Kamera = new Kamera { Hoehe = Sim.W.Lv }; AddChild(Kamera);
		Kamera.Setze(new Vector3(z.x - 3, 0, z.y + 3), 44);
		Ich = new Ich(); AddChild(Ich); Ich.Starte(this);
		Gras = new Gras(); AddChild(Gras); Gras.Starte(Sim);
		Klang = new Klang(); AddChild(Klang); Klang.Starte(this);
		EinstellungenLaden();
		Bedienung = new Bedienung(); AddChild(Bedienung); Bedienung.Starte(this);
		Oberflaeche = new Oberflaeche(); AddChild(Oberflaeche); Oberflaeche.Starte(this, Bedienung);
		// Titelbildschirm, außer bei Prüfungen; danach startet das Spiel zu Fuß (Ich-Perspektive), Draufsicht über P
		bool automatisch = args.Contains("--messen") || (args.Contains("--bild") && !args.Contains("--titel")) || extra != null;
		if (!automatisch)
		{
			Titel = new Titel(); Oberflaeche.AddChild(Titel); Titel.Starte(this, Oberflaeche.Tafelbox());
			Kamera.Setze(new Vector3(z.x + 3, 0, z.y + 3), 70);
		}
		else if (!args.Contains("--messen") && !args.Contains("--oben")) IchAnDerZentrale();
		if (args.Contains("--bild")) BildFuerPruefung(args);
		if (!args.Contains("--bild")) { var vw = new Vorwaermen(); AddChild(vw); vw.Starte(this); }
		if (args.Contains("--zeiten")) GetTree().CreateTimer(12).Timeout += () => { GD.Print("ZEITEN ", RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1e6, " Mio. Dreiecke, ", RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame), " Aufrufe", " | ", string.Join(" · ", Zeiten.OrderByDescending(q => q.Value).Select(q => $"{q.Key} {q.Value:0.00}")), "\nSPITZEN ", string.Join(" · ", Spitzen.OrderByDescending(q => q.Value).Select(q => $"{q.Key} {q.Value:0.0}"))); GetTree().Quit(); };
		if (args.Contains("--ohne-tafeln")) { Oberflaeche.OhneOberflaeche = true; Oberflaeche.Einweisung.Visible = false; }
		// Videoaufnahmen (mit --write-movie): langsame Kamerafahrt von oben bzw. Rundgang zu Fuß
		if (args.Contains("--video-oben")) { var zv = Sim.Zentrale; if (Ich.An) Ich.Ausschalten(); Kamera.Setze(new Vector3(zv.x + 2, 0, zv.y + 2), 60); Kamera.Neigung = .8f; GetTree().ProcessFrame += () => { Kamera.GierenSoll += .004f; Kamera.AbstandSoll = Math.Max(26, Kamera.AbstandSoll - .1f); }; }
		if (args.Contains("--video-fuss")) GetTree().ProcessFrame += () => { if (!Ich.An) return; float v = 1.6f / 30; float nx = Ich.X - MathF.Sin(Ich.Gieren) * v, nz = Ich.Z - MathF.Cos(Ich.Gieren) * v; if (Ich.Begehbar(nx, nz)) { Ich.X = nx; Ich.Z = nz; } else Ich.Gieren += .05f; Ich.Gieren += .0025f; };
		if (args.Contains("--laufen")) GetTree().ProcessFrame += () => { if (Ich.An) { Ich.X = Math.Clamp(Ich.X + 4, 5, Schichtwerk.Welt.N - 5); } };
		if (args.Contains("--messen")) { DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); var m = new Messung(); AddChild(m); m.Starte(this); }
	}

	void Welt()
	{
		var env = new Godot.Environment
		{
			BackgroundMode = Godot.Environment.BGMode.Sky,
			Sky = new Sky { SkyMaterial = himmel = new ProceduralSkyMaterial { SkyTopColor = new Color(.16f, .36f, .74f), SkyHorizonColor = new Color(.56f, .68f, .84f), GroundHorizonColor = new Color(.6f, .65f, .68f), SkyCurve = .09f, SkyEnergyMultiplier = 1.15f } },
			AmbientLightSource = Godot.Environment.AmbientSource.Sky, AmbientLightEnergy = .7f,
			ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
			// AgX: Spitzlichter (Öfen, Lampen, Sonne auf Blech) laufen weich aus statt auszubrennen
			TonemapMode = Godot.Environment.ToneMapper.Agx, TonemapWhite = 6,
			// SSAO: Kontaktschatten an Mauern der Zentrale, Maschinenfüßen und Bändern
			SsaoEnabled = true, SsaoRadius = 1.4f, SsaoIntensity = 2.2f, SsaoPower = 1.6f, SsaoDetail = .6f, SsaoLightAffect = .15f,
			// dezentes Glühen nur für wirklich helle Stellen (Öfen, Statuslampen, Fenster bei Nacht)
			GlowEnabled = true, GlowIntensity = .55f, GlowStrength = .9f, GlowBloom = .02f, GlowHdrThreshold = 1.15f, GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Softlight,
			// leichter Raumnebel in der Ferne (nur zu Fuß und bei hoher Qualität eingeschaltet, siehe _Process)
			VolumetricFogDensity = .0011f, VolumetricFogAlbedo = new Color(.82f, .86f, .9f), VolumetricFogLength = 160, VolumetricFogDetailSpread = 2.2f,
			VolumetricFogAnisotropy = .45f, VolumetricFogAmbientInject = .25f, VolumetricFogSkyAffect = 0,
			FogEnabled = true, FogLightColor = new Color(.7f, .76f, .84f), FogDensity = .0006f, FogSkyAffect = .3f, FogAerialPerspective = .35f,
		};
		umgebung = new WorldEnvironment { Environment = env };
		AddChild(umgebung);
		// enge Schatten an schmalen Bauteilen: kleiner Versatz, Übergänge zwischen den PSSM-Stufen weich überblendet
		sonne = new DirectionalLight3D { Rotation = new Vector3(Mathf.DegToRad(-48), Mathf.DegToRad(-35), 0), LightEnergy = 1.4f, ShadowEnabled = true, ShadowBias = .04f, ShadowNormalBias = 1.1f, DirectionalShadowBlendSplits = true };
		AddChild(sonne);
		mond = new DirectionalLight3D { LightColor = new Color(.55f, .65f, 1f), LightEnergy = 0, ShadowEnabled = false };
		AddChild(mond);
	}

	/// <summary>Tagesverlauf: 24 Minuten Spielzeit je Tag. Nachts Mondlicht und gedämpfter Himmel, hell genug zum Weiterbauen.</summary>
	void Tageszeit()
	{
		double tag = TagNacht ? (Sim.G.t / 1440.0 + .3) % 1 : .3;
		float w = (float)(tag * Mathf.Tau);
		float hoehe = MathF.Sin(w);                    // > 0: Sonne über dem Horizont
		float tagH = Math.Clamp(hoehe * 3 + .5f, 0, 1); // 0 nachts, 1 tags, weicher Übergang
		float rot = Math.Clamp(1 - Math.Abs(hoehe) * 4, 0, 1) * (hoehe > -.15f ? 1 : 0);
		sonne.Rotation = new Vector3(-MathF.Max(.12f, MathF.Abs(hoehe)) * 1.1f - .15f, w * .5f - .6f, 0);
		sonne.LightEnergy = 1.4f * tagH;
		sonne.LightColor = new Color(1, 1, 1).Lerp(new Color(1f, .62f, .38f), rot);
		sonne.Visible = tagH > .01f;
		mond.LightEnergy = .35f * (1 - tagH);
		mond.Rotation = new Vector3(-.9f, w * .5f + 2.5f, 0);
		var env = umgebung.Environment;
		env.AmbientLightEnergy = .25f + .65f * tagH; // Schattenseiten bekommen tagsüber genug Himmelslicht
		var nachtOben = new Color(.02f, .04f, .09f); var nachtHor = new Color(.06f, .08f, .14f);
		himmel.SkyTopColor = nachtOben.Lerp(new Color(.16f, .36f, .74f), tagH);
		himmel.SkyHorizonColor = nachtHor.Lerp(new Color(.56f, .68f, .84f), tagH).Lerp(new Color(.95f, .55f, .35f), rot * .7f);
		env.FogLightColor = new Color(.08f, .1f, .16f).Lerp(new Color(.7f, .76f, .84f), tagH);
		Nacht = 1 - tagH;
	}

	// Zeitmessung je Abschnitt (F3 zeigt die teuersten)
	readonly System.Diagnostics.Stopwatch uhr = new();
	/// <summary>Ab diesem Kameraabstand (Draufsicht) werden Teile auf Bändern nicht mehr einzeln gezeichnet</summary>
	public float TeileFernAb = 90;
	public bool TeileFernKloetze; // statt ausblenden als Klötzchen zeigen (Menü → Grafik)
	public readonly Dictionary<string, double> Zeiten = new(), Spitzen = new(), Letzte = new();
	int haengerZahl;
	/// <summary>Bilder über 100 ms werden mit den Zeiten je Abschnitt in user://haenger.txt notiert (zur Fehlersuche)</summary>
	void HaengerMerken(double delta)
	{
		if (delta < .1 || zeit < 8 || haengerZahl > 300) return;
		haengerZahl++;
		using var f = FileAccess.FileExists("user://haenger.txt") && haengerZahl > 1 ? FileAccess.Open("user://haenger.txt", FileAccess.ModeFlags.ReadWrite) : FileAccess.Open("user://haenger.txt", FileAccess.ModeFlags.Write);
		if (f == null) return;
		f.SeekEnd();
		var ort = Ich.An ? $"zu Fuß {Ich.X:0},{Ich.Z:0} Blick {Mathf.RadToDeg(Ich.Gieren) % 360:0}°" : $"Draufsicht {Kamera.Ziel.X:0},{Kamera.Ziel.Z:0} Abstand {Kamera.Abstand:0}";
		f.StoreLine($"{zeit:0.0} s · Bild {delta * 1000:0} ms · {ort} · {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1e6:0.0} Mio. Dreiecke · eigener Code: " + string.Join(", ", Letzte.Where(q => q.Value > .5).OrderByDescending(q => q.Value).Select(q => $"{q.Key} {q.Value:0.0}")));
	}
	void Uhr(string name)
	{
		double ms = uhr.Elapsed.TotalMilliseconds; uhr.Restart();
		Zeiten[name] = Zeiten.GetValueOrDefault(name) * .9 + ms * .1;
		if (ms > Spitzen.GetValueOrDefault(name)) Spitzen[name] = ms;
		Letzte[name] = ms;
	}

	public override void _Process(double delta)
	{
		if (Sim == null) return;
		double dt = Math.Min(delta, .1);
		uhr.Restart();
		zeit += dt;
		HaengerMerken(delta);
		WarteSim();
		Uhr("WarteSim");
		simDt += dt;
		Gelaende.Aktualisieren();
		Uhr("Gelaende.Aktualisieren");
		foreach (int k in Sim.KachelnNatur) Natur.Neu.Add(k); Sim.KachelnNatur.Clear();
		Natur.Aktualisieren();
		Uhr("Natur.Aktualisieren");
		Bauwerke.Aktualisieren();
		Uhr("Bauwerke.Aktualisieren");
		Bauwerke.Leitungen();
		Uhr("Bauwerke.Leitungen");
		Tageszeit();
		Uhr("Tageszeit");
		bool ich = Ich.An;
		var mitte = ich ? new Vector3(Ich.X, 0, Ich.Z) : Kamera.Ziel;
		float weite = ich ? 90 : Math.Max(40, Kamera.Abstand * 1.6f);
		var auge = ich ? Ich.Cam.GlobalPosition : Kamera.GlobalPosition;
		Bauwerke.Drehen(zeit, auge);
		Uhr("Bauwerke.Drehen");
		// Teile auf Bändern: nah als Form, ab 90 (Draufsicht) als Klötzchen oder – Standard – gar nicht; die Bänder laufen dann nur mit ihren Pfeilen
		Bauwerke.TeileAlleFern = !ich && Kamera.Abstand > TeileFernAb;
		// Ferne Bänder: statt Teilen eine laufende Ladung im Gurt-Material (zu Fuß hinter der Teile-Weite, in der Draufsicht ab TeileFernAb überall)
		Bauwerke.Belegung(ich ? 95 : Bauwerke.TeileAlleFern && !TeileFernKloetze ? 0 : 1e6f);
		if (Bauwerke.TeileAlleFern && !TeileFernKloetze) Bauwerke.TeileAus();
		else Bauwerke.TeileZeichnen(mitte, !ich && Kamera.Abstand > 200 ? weite * 1.2f : weite, Sim.Rest, auge);
		Uhr("Bauwerke.TeileZeichnen");
		// Arbeiter: in der Ich-Perspektive in Menschengröße (ein Feld ≈ 2 m)
		Bauwerke.ArbeiterZeichnen(ich ? 2f : 1.3f);
		Uhr("Bauwerke.ArbeiterZeichnen");
		Gras.Sichtbar(ich || Kamera.Abstand < 22, mitte);
		Uhr("Gras.Sichtbar");
		Atmosphaere.NebelHoehe = ich ? 1 : Math.Clamp(1 - (Kamera.Abstand - 50) / 220f, .12f, 1);
		umgebung.Environment.FogAerialPerspective = ich ? .35f : .35f * Atmosphaere.NebelHoehe;
		Atmosphaere.Takt(dt, Nacht, ich ? Ich.Cam.GlobalPosition : Kamera.GlobalPosition, umgebung.Environment, himmel, sonne);
		Uhr("Atmosphaere.Takt");
		Verschleiss.Takt(zeit, (float)dt, auge, ich || Kamera.Abstand < 90);
		Uhr("Verschleiss.Takt");
		Symbole.Schilder(mitte, ich ? 22 : Kamera.Abstand < 90 ? Kamera.Abstand * .7f : 0);
		Uhr("Symbole.Schilder");
		if (Titel != null) Kamera.GierenSoll += (float)dt * .045f;
		else { autoT += delta; if (autoT > 60) { autoT = 0; Speichern(); } }
		// Schatten passen sich dem Zoom an: nah fein, fern nur bis zu einer begrenzten Weite (spart in der Fernansicht viel)
		sonne.ShadowEnabled = SchattenStufe != "aus";
		umgebung.Environment.VolumetricFogEnabled = ich && SchattenStufe == "hoch";
		// Fernansicht schützen: hoch oben reicht TAA ohne MSAA (nur bei Wechsel setzen, sonst werden Puffer neu angelegt)
		bool hochOben = !ich && Kamera.Abstand > 120;
		var msaa = hochOben ? Viewport.Msaa.Disabled : Viewport.Msaa.Msaa2X;
		if (GetViewport().Msaa3D != msaa) GetViewport().Msaa3D = msaa;
		if (ich)
		{
			// Augenhöhe: Schatten fein in der Nähe, nicht bis zum Horizont
			sonne.DirectionalShadowMaxDistance = SchattenStufe == "hoch" ? 80 : 45;
			sonne.DirectionalShadowMode = SchattenStufe == "hoch" ? DirectionalLight3D.ShadowMode.Parallel4Splits : DirectionalLight3D.ShadowMode.Parallel2Splits;
			sonne.DirectionalShadowSplit1 = .12f; sonne.DirectionalShadowSplit2 = .3f; sonne.DirectionalShadowSplit3 = .6f;
		}
		else
		{
			// an die Kamerahöhe gekoppelt: von weit oben reicht ein kurzer Schattenbereich um den Blickpunkt
			float h = Kamera.Abstand;
			sonne.DirectionalShadowMaxDistance = h <= 120 ? Math.Clamp(h * (SchattenStufe == "hoch" ? 2.2f : 1.4f), 40, 260) : Math.Max(90, (SchattenStufe == "hoch" ? 260 : 160) - (h - 120) * .3f);
			sonne.DirectionalShadowSplit1 = .1f; sonne.DirectionalShadowSplit2 = .2f; sonne.DirectionalShadowSplit3 = .5f;
			sonne.DirectionalShadowMode = SchattenStufe == "niedrig" || Kamera.Abstand > 120 ? DirectionalLight3D.ShadowMode.Parallel2Splits : DirectionalLight3D.ShadowMode.Parallel4Splits;
		}
	}

	const string EINST = "user://einstellungen.json";

	public void EinstellungenSpeichern()
	{
		var d = new Godot.Collections.Dictionary { ["maus"] = Ich.Empfindlichkeit, ["fov"] = Ich.Sichtfeld, ["umkehren"] = Ich.Umgekehrt, ["schatten"] = SchattenStufe,
			["wetter"] = Atmosphaere.WetterAn, ["teileKloetze"] = TeileFernKloetze, ["platz"] = Platz, ["tagnacht"] = TagNacht, ["gesamt"] = Klang.Gesamt, ["effekte"] = Klang.Effekte, ["musik"] = Klang.Musik, ["werkshalle"] = Klang.Werkshalle };
		using var f = FileAccess.Open(EINST, FileAccess.ModeFlags.Write); f?.StoreString(Json.Stringify(d));
	}

	void EinstellungenPlatz()
	{
		if (!FileAccess.FileExists(EINST)) return;
		var d = Json.ParseString(FileAccess.GetFileAsString(EINST)).AsGodotDictionary();
		if (d.ContainsKey("platz")) Platz = Math.Clamp((int)d["platz"], 1, 3);
	}

	void EinstellungenLaden()
	{
		if (!FileAccess.FileExists(EINST)) return;
		var d = Json.ParseString(FileAccess.GetFileAsString(EINST)).AsGodotDictionary();
		if (d.ContainsKey("maus")) Ich.Empfindlichkeit = (float)d["maus"];
		if (d.ContainsKey("fov")) Ich.Sichtfeld = (float)d["fov"];
		if (d.ContainsKey("umkehren")) Ich.Umgekehrt = (bool)d["umkehren"];
		if (d.ContainsKey("schatten")) SchattenStufe = (string)d["schatten"];
		if (d.ContainsKey("tagnacht")) TagNacht = (bool)d["tagnacht"];
		if (d.ContainsKey("wetter")) Atmosphaere.WetterAn = (bool)d["wetter"];
		if (d.ContainsKey("teileKloetze")) TeileFernKloetze = (bool)d["teileKloetze"];
		if (d.ContainsKey("gesamt")) { Klang.Gesamt = (float)d["gesamt"]; Klang.Effekte = (float)d["effekte"]; Klang.Musik = (float)d["musik"]; Klang.Werkshalle = (float)d["werkshalle"]; Klang.Lautstaerken(); }
	}

	bool LadeDatei()
	{
		try { Sim.Laden(FileAccess.GetFileAsString(PFAD)); return true; }
		catch (Exception ex) { GD.PrintErr("Spielstand nicht lesbar: ", ex.Message); return false; }
	}

	public string Speichern()
	{
		WarteSim();
		using var f = FileAccess.Open(PFAD, FileAccess.ModeFlags.Write);
		if (f == null) return "Speichern fehlgeschlagen.";
		f.StoreString(Sim.Speichern());
		return "Gespeichert.";
	}

	/// <summary>Vom Titelbildschirm: neues Spiel, Vorlage (Schau-Fabrik) oder den gewählten Platz laden, dann zu Fuß los</summary>
	public void TitelStart(NeuesSpiel neu, string vorlage = null)
	{
		WarteSim();
		if (vorlage != null) Sim.Laden(FileAccess.GetFileAsString(vorlage));
		else if (neu != null) Sim.Fresh(neu);
		else if (!LadeDatei()) Sim.Fresh();
		Titel.QueueFree(); Titel = null;
		EinstellungenSpeichern();
		NachWeltwechsel();
		Speichern();
		IchAnDerZentrale();
	}

	/// <summary>Zu Fuß schräg vor der Zentrale beginnen, mit Blick auf sie (der Platz der Arbeiter bleibt frei)</summary>
	public void IchAnDerZentrale()
	{
		var z = Sim.Zentrale; if (z == null) { Ich.Einschalten(); return; }
		float s = z.def.S / 2f; var p = new Vector3(z.x + s + 4.5f, 0, z.y + s + 7.5f);
		Ich.Einschalten(p);
		Ich.Gieren = Mathf.Atan2(-(z.x + s - Ich.X), -(z.y + s - Ich.Z)); Ich.Neigen = -.12f;
	}

	public string Laden()
	{
		WarteSim();
		if (!FileAccess.FileExists(PFAD)) return "Noch kein Spielstand gespeichert.";
		if (!LadeDatei()) return "Der Spielstand ließ sich nicht lesen.";
		NachWeltwechsel();
		return "Spielstand geladen.";
	}

	public void ZumTitel()
	{
		WarteSim(); Speichern();
		if (Ich.An) Ich.Ausschalten();
		Titel = new Titel(); Oberflaeche.AddChild(Titel); Titel.Starte(this, Oberflaeche.Tafelbox());
	}

	public void NeuesSpiel(NeuesSpiel opt)
	{
		WarteSim();
		Sim.Fresh(opt);
		NachWeltwechsel();
		Oberflaeche.Toast(opt.frei ? "Freies Bauen: Alles ist frei, Material kostet nichts." : "Neues Spiel.");
	}

	void NachWeltwechsel()
	{
		Bedienung.WerkzeugSetzen(null); Bedienung.AuswahlSetzen(null);
		Sim.dirtyF = true; Gelaende.Aktualisieren(true); Bauwerke.Aktualisieren(true);
		for (int i = 0; i < 256; i++) Natur.Neu.Add(i);
		var z = Sim.Zentrale; if (z != null) Kamera.Setze(new Vector3(z.x - 3, 0, z.y + 3), 44);
		if (Ich.An && z != null) IchAnDerZentrale();
	}

	// Für automatische Prüfungen: ein Bild rendern und speichern
	async void BildFuerPruefung(string[] args)
	{
		if (args.Contains("--fern")) Kamera.Setze(Kamera.Ziel, 300);
		if (args.Contains("--nah")) Kamera.Setze(Kamera.Ziel, 18);
		if (Ich.An && args.Contains("--zurueck")) { Ich.Gieren = Mathf.Pi; Ich.Neigen = -.08f; }
		if (args.Contains("--nacht")) Sim.G.t = 1440 * .45;
		if (args.Contains("--nebel")) { Atmosphaere.Typ = "nebel"; Atmosphaere.Bis = 1e9; Atmosphaere.Nebel = 1; Atmosphaere.Bewoelkt = .5f; }
		if (args.Contains("--regen")) { Atmosphaere.Typ = "regen"; Atmosphaere.Bis = 1e9; Atmosphaere.Regen = 1; Atmosphaere.Bewoelkt = .95f; }
		var wz = args.FirstOrDefault(a => a.StartsWith("--werkzeug="));
		if (wz != null) { var z0 = Sim.Zentrale; Bedienung.WerkzeugSetzen(wz.Substring(11)); Bedienung.Zeiger = (z0.x - 4, z0.y + 8); Kamera.Setze(new Vector3(z0.x - 3, 0, z0.y + 9), 16); }
		if (args.Contains("--abend")) Sim.G.t = 1440 * .18;
		// Nur für Vorführbilder: Maschinen um die Zentrale abgenutzt, ein Teil der Ladung auf den Bändern ist Ausschuss
		if (args.Contains("--verschleiss-schau"))
		{
			var z0 = Sim.Zentrale; int aus = Daten.Item["ausschuss"];
			foreach (var e in Sim.machines) if (Math.Abs(e.x - z0.x) < 60 && Math.Abs(e.y - z0.y) < 60 && Sim.Wears(e)) { e.hp = .08 + (e.id % 9) * .07; if (e.id % 11 == 0) e.kaputt = true; }
			foreach (var b in Sim.belts) if (Math.Abs(b.x - z0.x) < 60 && Math.Abs(b.y - z0.y) < 60) for (int i = 0; i < b.it.Count; i++) if ((b.id + i) % 4 == 0) b.it[i] = new Teil(b.it[i].t, aus);
		}
		// Nur für Vorführbilder: kleine Ausschuss-Sortierung neben der Zentrale (Band mit Ausschuss → Sortierer → Recycler, gute Teile zur Seite)
		if (args.Contains("--sortier-schau"))
		{
			if (!Ich.An) Ich.Einschalten();
			var z0 = Sim.Zentrale; int aus = Daten.Item["ausschuss"], ep = Daten.Item["eisenplatte"];
			for (int r = 8; r < 120; r++)
				for (int a = 0; a < 32; a++)
				{
					int x0 = z0.x + (int)(MathF.Cos(a / 32f * Mathf.Tau) * r), y0 = z0.y + (int)(MathF.Sin(a / 32f * Mathf.Tau) * r);
					bool frei = true; int lv = Sim.W.Lv(x0, y0);
					for (int y = y0 - 6; y <= y0 + 6 && frei; y++) for (int x = x0 - 2; x <= x0 + 12 && frei; x++)
						{ if (x < 1 || y < 1 || x >= Schichtwerk.Welt.N - 1 || y >= Schichtwerk.Welt.N - 1) { frei = false; break; } int i = y * Schichtwerk.Welt.N + x; if (Sim.grid[i] != 0 || Sim.W.Ore[i] != 0 || Sim.W.Lv(x, y) != lv || lv < 1) frei = false; }
					if (!frei) continue;
					for (int i = 0; i < 8; i++) { var b = Sim.Add("band", x0 + i, y0, 0); for (int q = 0; q < 3; q++) b.it.Add(new Teil(q * .34, (i + q) % 3 == 0 ? aus : ep)); }
					var so = Sim.Add("sortierer", x0 + 8, y0, 0); so.f = aus;
					Sim.Add("recycler", x0 + 9, y0 - 1, 0);
					for (int i = 1; i <= 4; i++) { Sim.Add("band", x0 + 8, y0 + i, 1); Sim.Add("band", x0 + 8, y0 - i, 3); }
					Ich.X = x0 + 5.2f; Ich.Z = y0 + 3.6f; Ich.Gieren = MathF.Atan2(-(x0 + 8.5f - Ich.X), -(y0 + .5f - Ich.Z)); Ich.Neigen = -.38f;
					goto fertig;
				}
			fertig:;
		}
		if (args.Contains("--klar")) { Atmosphaere.Typ = "klar"; Atmosphaere.Bis = 1e9; Atmosphaere.Regen = 0; Atmosphaere.Nebel = 0; Atmosphaere.Bewoelkt = .1f; Sim.G.t = 1440 * .05; }
		// --ich=x,z,gieren,neigen: zu Fuß an eine Stelle (für Bildvergleiche); --ich=wald: an den nächsten Waldrand
		var ia = args.FirstOrDefault(a => a.StartsWith("--ich="));
		if (ia != null)
		{
			if (!Ich.An) Ich.Einschalten();
			var z0 = Sim.Zentrale;
			if (ia == "--ich=fabrik")
			{
				// Maschinen mit Bändern daneben (kein Solarfeld) nach Nähe zur Zentrale; die erste, vor der ein freier Platz ohne Wald liegt
				var kand = new List<(double d, Ent e)>();
				foreach (var e in Sim.machines)
				{
					if (e.k is "solar" or "lagerkiste" or "traeger" or "generator" || e.def.S < 3) continue;
					int bn = 0; for (int dy = -3; dy <= e.def.S + 2; dy++) for (int dx = -3; dx <= e.def.S + 2; dx++) { var q = Sim.At(e.x + dx, e.y + dy); if (q != null && Sim.IsBelt(q) && q.it.Count > 0) bn++; }
					if (bn >= 6) kand.Add((Math.Abs(e.x - z0.x) + Math.Abs(e.y - z0.y), e));
				}
				kand.Sort((p, q) => p.d.CompareTo(q.d));
				foreach (var (_, best) in kand)
				{
					float mx = best.x + best.def.S / 2f, mz = best.y + best.def.S / 2f; bool ok = false;
					for (int a = 0; a < 24 && !ok; a++)
					{
						float w = a / 24f * Mathf.Tau, px = mx + MathF.Cos(w) * 5.5f, pz = mz + MathF.Sin(w) * 5.5f;
						if (!Ich.Begehbar(px, pz) || Natur.Wald((int)px, (int)pz) || Natur.Wald((int)mx, (int)mz)) continue;
						Ich.X = px; Ich.Z = pz; Ich.Gieren = MathF.Atan2(-(mx - px), -(mz - pz)); Ich.Neigen = -.12f; ok = true;
					}
					if (ok) break;
				}
			}
			else if (ia == "--ich=wald") { var (wx, wy, gw) = Natur.Waldrand(z0.x, z0.y); Ich.X = wx; Ich.Z = wy; Ich.Gieren = gw; Ich.Neigen = .02f; }
			else { var v = ia.Substring(6).Split(','); Ich.X = z0.x + float.Parse(v[0], System.Globalization.CultureInfo.InvariantCulture); Ich.Z = z0.y + float.Parse(v[1], System.Globalization.CultureInfo.InvariantCulture); Ich.Gieren = float.Parse(v[2], System.Globalization.CultureInfo.InvariantCulture); Ich.Neigen = v.Length > 3 ? float.Parse(v[3], System.Globalization.CultureInfo.InvariantCulture) : 0; }
		}
		for (int i = 0; i < (ia != null ? 70 : 30); i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		var dn = args.FirstOrDefault(a => a.StartsWith("--datei="));
		GetViewport().GetTexture().GetImage().SavePng(dn != null ? "user://" + dn.Substring(8) + ".png" : "user://bild" + (args.Contains("--fern") ? "_fern" : args.Contains("--nah") ? "_nah" : "") + ".png");
		GetTree().Quit();
	}
}
