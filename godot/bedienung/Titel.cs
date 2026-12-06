// Titelbildschirm: Weiterspielen, Neues Spiel (Karte, Schwierigkeit, freies Bauen, Schau-Fabriken), drei Spielstand-Plätze.
// Im Hintergrund kreist die Kamera langsam über dem Werk.
using System;
using Godot;

namespace Schichtwerk;

public partial class Titel : Control
{
	Spiel spiel;
	VBoxContainer v;
	string karte = "standard", schw = "normal", modus = "normal";
	int platz = 1;
	static readonly Color TAFEL = new(.09f, .12f, .14f, .93f), MATT = new(.62f, .67f, .7f), SIGNAL = new(.94f, .71f, .16f);

	public void Starte(Spiel s, StyleBox box)
	{
		spiel = s;
		SetAnchorsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Stop;
		var p = new PanelContainer(); p.AddThemeStyleboxOverride("panel", box);
		p.SetAnchorsPreset(LayoutPreset.TopLeft); p.Position = new Vector2(48, 32); p.CustomMinimumSize = new Vector2(420, 0);
		AddChild(p);
		v = new VBoxContainer(); p.AddChild(v);
		Zeichnen();
	}

	Button K(string t, Action a, bool an = false) { var b = new Button { Text = t, FocusMode = FocusModeEnum.None, ToggleMode = an, ButtonPressed = an }; b.Pressed += a; return b; }

	void Wahl(string name, (string id, string text)[] l, string wert, Action<string> setzen)
	{
		v.AddChild(new Label { Text = name, Modulate = MATT });
		var h = new HBoxContainer(); v.AddChild(h);
		foreach (var (id, text) in l) h.AddChild(K(text, () => { setzen(id); Zeichnen(); }, id == wert));
	}

	public void Zeichnen()
	{
		foreach (var c in v.GetChildren()) c.QueueFree();
		var t = new Label { Text = "SCHICHTWERK", HorizontalAlignment = HorizontalAlignment.Left }; t.AddThemeFontSizeOverride("font_size", 40); t.Modulate = SIGNAL; v.AddChild(t);
		v.AddChild(new Label { Text = "Eine Fabrik, Schicht für Schicht – zu Fuß gebaut.", Modulate = MATT });
		v.AddChild(new HSeparator());
		if (spiel.PlatzBelegt(spiel.Platz)) v.AddChild(K($"Weiterspielen (Platz {spiel.Platz})", () => spiel.TitelStart(null)));
		v.AddChild(new Label { Text = "Spielstand-Plätze", Modulate = MATT });
		var pl = new HBoxContainer(); v.AddChild(pl);
		for (int i = 1; i <= 3; i++) { int n = i; pl.AddChild(K($"Platz {i}" + (spiel.PlatzBelegt(i) ? " · belegt" : " · frei"), () => { platz = n; spiel.Platz = n; Zeichnen(); }, spiel.Platz == i)); }
		if (spiel.PlatzBelegt(spiel.Platz)) v.AddChild(K($"Platz {spiel.Platz} laden", () => spiel.TitelStart(null)));
		v.AddChild(new HSeparator());
		v.AddChild(new Label { Text = $"Neues Spiel auf Platz {spiel.Platz}" + (spiel.PlatzBelegt(spiel.Platz) ? " (überschreibt ihn)" : ""), Modulate = MATT });
		Wahl("Modus", new[] { ("normal", "Normal"), ("frei", "Freies Bauen"), ("schau", "Schau-Fabrik"), ("schau4", "Schau-Fabrik ×16") }, modus, x => modus = x);
		if (modus is "normal" or "frei")
		{
			Wahl("Karte", new[] { ("standard", "Standard"), ("zufall", "Zufällig") }, karte, x => karte = x);
			Wahl("Schwierigkeit", new[] { ("leicht", "Leicht"), ("normal", "Normal"), ("schwer", "Schwer") }, schw, x => schw = x);
		}
		v.AddChild(new Label
		{
			Text = modus switch
			{
				"frei" => "Alles ist freigeschaltet, Material kostet nichts.",
				"schau" => "Ein laufendes Werk bis zur Rakete, freies Bauen. Das Lager ist vorgefüllt.",
				"schau4" => "16 Werke mit aufgerüsteten, übertakteten Maschinen, rund 1 Rakete je Minute. Sehr groß.",
				_ => "Vom ersten Bohrer bis zur Rakete. 31 Meilensteine.",
			},
			AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(396, 0), Modulate = MATT,
		});
		v.AddChild(K("Neues Spiel starten", () =>
		{
			if (modus.StartsWith("schau")) spiel.TitelStart(null, modus == "schau4" ? "res://daten/schau4.json" : "res://daten/schau1.json");
			else spiel.TitelStart(new NeuesSpiel { frei = modus == "frei", schw = schw, seed = karte == "zufall" ? (int)(GD.Randi() % 100000) + 1 : 0 });
		}));
		v.AddChild(new HSeparator());
		v.AddChild(K("Beenden", () => spiel.GetTree().Quit()));
	}
}
