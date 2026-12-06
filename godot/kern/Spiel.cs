// Hauptknoten der Godot-Fassung: Simulation, Darstellung, Bedienung und Oberfläche.
using System;
using System.Linq;
using Godot;

namespace Schichtwerk;

public partial class Spiel : Node3D
{
	public Sim Sim;
	public Kamera Kamera;
	public Gelaende Gelaende;
	public Bauwerke Bauwerke;
	public Bedienung Bedienung;
	public Oberflaeche Oberflaeche;
	double autoT;
	const string PFAD = "user://spielstand.json";
	DirectionalLight3D sonne;
	WorldEnvironment umgebung;
	double zeit;
	public string SchattenStufe = "hoch"; // hoch, niedrig, aus

	public override void _Ready()
	{
		var args = OS.GetCmdlineUserArgs();
		if (args.Contains("--pruefung")) { int f = Pruefung.Lauf(); GetTree().Quit(f == 0 ? 0 : 1); return; }
		Daten.Laden(FileAccess.GetFileAsString("res://daten/spiel.json"));
		Sim = new Sim();
		if (!(FileAccess.FileExists(PFAD) && !args.Contains("--neu") && LadeDatei())) Sim.Fresh();
		Welt();
		Gelaende = new Gelaende(); AddChild(Gelaende); Gelaende.Starte(Sim); Gelaende.Aktualisieren(true);
		Bauwerke = new Bauwerke(); AddChild(Bauwerke); Bauwerke.Starte(Sim);
		var z = Sim.Zentrale;
		Kamera = new Kamera { Hoehe = Sim.W.Lv }; AddChild(Kamera);
		Kamera.Setze(new Vector3(z.x - 3, 0, z.y + 3), 44);
		Bedienung = new Bedienung(); AddChild(Bedienung); Bedienung.Starte(this);
		Oberflaeche = new Oberflaeche(); AddChild(Oberflaeche); Oberflaeche.Starte(this, Bedienung);
		if (args.Contains("--bild")) BildFuerPruefung(args);
	}

	void Welt()
	{
		var env = new Godot.Environment
		{
			BackgroundMode = Godot.Environment.BGMode.Sky,
			Sky = new Sky { SkyMaterial = new ProceduralSkyMaterial { SkyTopColor = new Color(.25f, .45f, .75f), SkyHorizonColor = new Color(.68f, .76f, .85f), GroundHorizonColor = new Color(.6f, .65f, .68f) } },
			AmbientLightSource = Godot.Environment.AmbientSource.Sky, AmbientLightEnergy = .9f,
			ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,
			TonemapMode = Godot.Environment.ToneMapper.Filmic,
			SsaoEnabled = true, SsaoRadius = 1.2f,
			FogEnabled = true, FogLightColor = new Color(.7f, .76f, .84f), FogDensity = .0006f,
		};
		umgebung = new WorldEnvironment { Environment = env };
		AddChild(umgebung);
		sonne = new DirectionalLight3D { Rotation = new Vector3(Mathf.DegToRad(-48), Mathf.DegToRad(-35), 0), LightEnergy = 1.4f, ShadowEnabled = true };
		AddChild(sonne);
	}

	public override void _Process(double delta)
	{
		if (Sim == null) return;
		double dt = Math.Min(delta, .1);
		zeit += dt;
		Sim.Takt(dt);
		Gelaende.Aktualisieren();
		Bauwerke.Aktualisieren();
		var mitte = Kamera.Ziel; float weite = Math.Max(40, Kamera.Abstand * 1.6f);
		Bauwerke.Drehen(zeit, mitte, Math.Min(weite, 120));
		Bauwerke.TeileZeichnen(mitte, Kamera.Abstand > 200 ? weite * 1.2f : weite, Sim.Rest);
		Bauwerke.ArbeiterZeichnen(1.3f);
		autoT += delta; if (autoT > 60) { autoT = 0; Speichern(); }
		// Schatten passen sich dem Zoom an: nah fein, fern nur bis zu einer begrenzten Weite (spart in der Fernansicht viel)
		sonne.ShadowEnabled = SchattenStufe != "aus";
		sonne.DirectionalShadowMaxDistance = Math.Clamp(Kamera.Abstand * (SchattenStufe == "hoch" ? 2.2f : 1.4f), 40, SchattenStufe == "hoch" ? 320 : 180);
		sonne.DirectionalShadowMode = Kamera.Abstand > 220 || SchattenStufe == "niedrig" ? DirectionalLight3D.ShadowMode.Parallel2Splits : DirectionalLight3D.ShadowMode.Parallel4Splits;
	}

	bool LadeDatei()
	{
		try { Sim.Laden(FileAccess.GetFileAsString(PFAD)); return true; }
		catch (Exception ex) { GD.PrintErr("Spielstand nicht lesbar: ", ex.Message); return false; }
	}

	public string Speichern()
	{
		using var f = FileAccess.Open(PFAD, FileAccess.ModeFlags.Write);
		if (f == null) return "Speichern fehlgeschlagen.";
		f.StoreString(Sim.Speichern());
		return "Gespeichert.";
	}

	public string Laden()
	{
		if (!FileAccess.FileExists(PFAD)) return "Noch kein Spielstand gespeichert.";
		if (!LadeDatei()) return "Der Spielstand ließ sich nicht lesen.";
		NachWeltwechsel();
		return "Spielstand geladen.";
	}

	public void NeuesSpiel(NeuesSpiel opt)
	{
		Sim.Fresh(opt);
		NachWeltwechsel();
		Oberflaeche.Toast(opt.frei ? "Freies Bauen: Alles ist frei, Material kostet nichts." : "Neues Spiel.");
	}

	void NachWeltwechsel()
	{
		Bedienung.WerkzeugSetzen(null); Bedienung.AuswahlSetzen(null);
		Sim.dirtyF = true; Gelaende.Aktualisieren(true);
		var z = Sim.Zentrale; if (z != null) Kamera.Setze(new Vector3(z.x - 3, 0, z.y + 3), 44);
	}

	// Für automatische Prüfungen: ein Bild rendern und speichern
	async void BildFuerPruefung(string[] args)
	{
		if (args.Contains("--fern")) Kamera.Setze(Kamera.Ziel, 300);
		if (args.Contains("--nah")) Kamera.Setze(Kamera.Ziel, 18);
		for (int i = 0; i < 30; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		GetViewport().GetTexture().GetImage().SavePng("user://bild" + (args.Contains("--fern") ? "_fern" : args.Contains("--nah") ? "_nah" : "") + ".png");
		GetTree().Quit();
	}
}
