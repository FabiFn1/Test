// Einweisung für neue Spieler (wie src/ui/29-einweisung-fuer-neue-spieler.js), für die Steuerung zu Fuß umgeschrieben.
// Der Schritt steht im Spielstand (tut): −1 = fertig oder übersprungen.
using System;
using System.Linq;
using Godot;

namespace Schichtwerk;

public partial class Einweisung : PanelContainer
{
	Spiel spiel;
	Sim sim => spiel.Sim;
	Label nr, text;
	ProgressBar balken;
	Vector2 start = new(float.NaN, 0);
	public bool TechnikGesehen;

	(string text, Func<bool> fertig)[] Schritte => new (string, Func<bool>)[]
	{
		("Willkommen im Werk. Sieh dich mit der Maus um und lauf mit W A S D ein paar Schritte. Mit Umschalt rennst du, P wechselt zur Draufsicht.", () => !float.IsNaN(start.X) && Pos().DistanceTo(start) > 6),
		("Dein erster Strang läuft schon. Wähl mit Taste 3 den Bohrer, richte das Fadenkreuz auf das braune Eisenerz und klick.", () => sim.Art("bohrer").Count >= 2),
		("Der Bohrer braucht einen Abnehmer. Bau mit Taste 4 einen Ofen in die Nähe. Mausrad oder R dreht ihn: der gelbe Pfeil zeigt den Ausgang.", () => sim.Art("ofen").Count >= 2),
		("Verbinde alles mit Bändern (Taste 1): Maustaste halten und den Blick über die Felder führen, vom Ausgang des Bohrers zum Ofen und vom Ofen zur Zentrale.", () => sim.belts.Count >= 12),
		("Maschinen brauchen Strom. Setz Strommasten (Taste 2) in die Nähe der neuen Maschinen; Masten verbinden sich bis 9 Felder weit.", () => sim.Art("mast").Count >= 3 && sim.machines.Count(e => e.net != null) >= 4),
		("Wird der Strom knapp, hilft ein Generator (Taste 5). Versorge ihn mit Kohle, am einfachsten direkt vor einem Bohrer auf dem schwarzen Kohlefeld.", () => sim.Art("generator").Count >= 1),
		("Mit T öffnest du die Technik mit allen Meilensteinen und Rezepten, mit L die Leitwarte. Öffne jetzt die Technik.", () => TechnikGesehen),
		("Jetzt liefere 525 Eisenplatten an die Zentrale. Damit schaffst du den ersten Meilenstein und schaltest neue Bauwerke frei.", () => sim.G.ms >= 1),
	};

	Vector2 Pos() => spiel.Ich.An ? new Vector2(spiel.Ich.X, spiel.Ich.Z) : new Vector2(spiel.Kamera.Ziel.X, spiel.Kamera.Ziel.Z);

	public void Starte(Spiel s, StyleBox box)
	{
		spiel = s;
		AddThemeStyleboxOverride("panel", box);
		SetAnchorsPreset(LayoutPreset.TopLeft); Position = new Vector2(12, 330); CustomMinimumSize = new Vector2(330, 0);
		var v = new VBoxContainer(); AddChild(v);
		var k = new HBoxContainer(); v.AddChild(k);
		nr = new Label { Modulate = new Color(.94f, .71f, .16f), SizeFlagsHorizontal = SizeFlags.ExpandFill }; k.AddChild(nr);
		var weg = new Button { Text = "Überspringen", FocusMode = FocusModeEnum.None }; weg.Pressed += () => { sim.G.tut = -1; Visible = false; }; k.AddChild(weg);
		text = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(306, 0) }; v.AddChild(text);
		balken = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(0, 6) }; v.AddChild(balken);
	}

	double takt;
	public override void _Process(double delta)
	{
		if (sim == null) return;
		takt += delta; if (takt < .5) return; takt = 0;
		var g = sim.G;
		if (g.tut == -2) g.tut = g.ms > 0 || sim.E.Count > 9 ? -1 : 0;
		if (g.tut < 0 || spiel.Titel != null) { Visible = false; return; }
		if (float.IsNaN(start.X)) start = Pos();
		var st = Schritte;
		if (st[g.tut].fertig())
		{
			g.tut++; spiel.Klang.Spiele("kasse");
			if (g.tut >= st.Length) { g.tut = -1; Visible = false; spiel.Oberflaeche.Toast("Einweisung abgeschlossen. Viel Erfolg mit deinem Werk."); return; }
		}
		Visible = true;
		nr.Text = $"Einweisung · Schritt {g.tut + 1} von {st.Length}";
		text.Text = st[g.tut].text;
		balken.MaxValue = st.Length; balken.Value = g.tut;
	}
}
