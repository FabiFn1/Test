// Leitwarte (Taste L): Übersicht mit Kennzahlen je Komplex, Kundenaufträge, SPS-Logik und Personal – wie src/ui/21-leitwarte.js.
using System;
using System.Linq;
using Godot;

namespace Schichtwerk;

public partial class Leitwarte : PanelContainer
{
	Spiel spiel;
	Sim sim => spiel.Sim;
	string tab = "ov";
	VBoxContainer inhalt;
	double takt;
	static string P(double v) => Math.Round(v * 100) + " %";
	static string Z(double v) => Math.Round(v).ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("de-DE"));

	public void Starte(Spiel s, StyleBox box)
	{
		spiel = s;
		Visible = false; MouseFilter = MouseFilterEnum.Stop;
		AddThemeStyleboxOverride("panel", box);
		SetAnchorsPreset(LayoutPreset.Center); GrowHorizontal = GrowDirection.Both; GrowVertical = GrowDirection.Both;
		CustomMinimumSize = new Vector2(900, 520);
		var v = new VBoxContainer(); AddChild(v);
		var kopf = new HBoxContainer(); v.AddChild(kopf);
		var t = new Label { Text = "Leitwarte", SizeFlagsHorizontal = SizeFlags.ExpandFill }; t.AddThemeFontSizeOverride("font_size", 22); kopf.AddChild(t);
		foreach (var (id, name) in new[] { ("ov", "Übersicht"), ("auf", "Aufträge"), ("log", "SPS-Logik"), ("pers", "Personal") })
		{
			var b = new Button { Text = name, FocusMode = FocusModeEnum.None };
			b.Pressed += () => { tab = id; Zeichnen(); };
			kopf.AddChild(b);
		}
		var zu = new Button { Text = "×", FocusMode = FocusModeEnum.None }; zu.Pressed += () => Zeigen(false); kopf.AddChild(zu);
		var sc = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 460) }; v.AddChild(sc);
		inhalt = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; sc.AddChild(inhalt);
	}

	public void Zeigen(bool an)
	{
		Visible = an; spiel.Kamera.Gesperrt = an;
		if (spiel.Ich.An) Input.MouseMode = an ? Input.MouseModeEnum.Visible : Input.MouseModeEnum.Captured;
		if (an) Zeichnen();
	}

	public override void _Process(double delta)
	{
		if (!Visible) return;
		takt += delta;
		if (takt > 1 && tab is "ov" or "pers") { takt = 0; Zeichnen(); }
	}

	void Leeren() { foreach (var c in inhalt.GetChildren()) c.QueueFree(); }
	Label Text(string s, Color? c = null) { var l = new Label { Text = s, AutowrapMode = TextServer.AutowrapMode.WordSmart }; if (c != null) l.Modulate = c.Value; inhalt.AddChild(l); return l; }
	static Button Knopf(string t, Action a) { var b = new Button { Text = t, FocusMode = FocusModeEnum.None }; b.Pressed += a; return b; }

	void Zeichnen()
	{
		Leeren();
		switch (tab)
		{
			case "ov": Uebersicht(); break;
			case "auf": Auftraege(); break;
			case "log": Logik(); break;
			default: Personal(); break;
		}
	}

	void Uebersicht()
	{
		var r = new HBoxContainer(); inhalt.AddChild(r);
		r.AddChild(Knopf("Komplex auf der Karte markieren", () => { Zeigen(false); spiel.Bedienung.WerkzeugSetzen("kx"); spiel.Oberflaeche.Toast("Zieh ein Rechteck um deinen Komplex."); }));
		r.AddChild(new Label { Text = $"   Ausfälle bisher: {sim.G.ausf} · Ersatzteile: {Z(sim.G.stock[Daten.Item["ersatzteil"]])} · Ausschuss verloren: {sim.G.lost}" });
		var g = new GridContainer { Columns = 10 }; inhalt.AddChild(g);
		foreach (var h in new[] { "Komplex", "OEE", "Verfügbarkeit", "Leistung", "Qualität", "Zustand", "Ausschuss", "Störungen", "Ausstoß", "" }) g.AddChild(new Label { Text = h + "  ", Modulate = new Color(.62f, .67f, .7f) });
		void Zeile(string name, Komplex x)
		{
			var q = sim.Kennzahlen(sim.KomplexMaschinen(x));
			Color A(double v, double gut, double mit) => v >= gut ? new Color(.35f, .78f, .45f) : v >= mit ? new Color(.94f, .71f, .16f) : new Color(.86f, .27f, .2f);
			g.AddChild(new Label { Text = $"{name} ({q.n})  " });
			g.AddChild(new Label { Text = P(q.oee), Modulate = A(q.oee, .65, .4) });
			g.AddChild(new Label { Text = P(q.a) }); g.AddChild(new Label { Text = P(q.p) }); g.AddChild(new Label { Text = P(q.q) });
			g.AddChild(new Label { Text = P(q.hp), Modulate = A(q.hp, .5, .25) });
			g.AddChild(new Label { Text = (q.sc * 100).ToString("0.0") + " %" });
			g.AddChild(new Label { Text = q.df.ToString(), Modulate = q.df > 0 ? new Color(.86f, .27f, .2f) : Colors.White });
			g.AddChild(new Label { Text = Math.Round(q.aus) + "/min" });
			var akt = new HBoxContainer(); g.AddChild(akt);
			if (x != null)
			{
				akt.AddChild(Knopf(q.off > 0 && q.off == q.n ? "Ein" : "Aus", () => { sim.KomplexSchalten(x.id, !sim.KomplexMaschinen(x).All(e => e.off)); Zeichnen(); }));
				akt.AddChild(Knopf("Reparieren", () => { spiel.Oberflaeche.Toast(sim.Reparieren(sim.KomplexMaschinen(x)) + " Maschinen repariert."); Zeichnen(); }));
				akt.AddChild(Knopf("Zeigen", () => { Zeigen(false); if (spiel.Ich.An) spiel.Ich.Ausschalten(); spiel.Kamera.Setze(new Vector3((x.x0 + x.x1) / 2f, 0, (x.y0 + x.y1) / 2f), 60); }));
				akt.AddChild(Knopf("×", () => { sim.Komplexe.Remove(x); Zeichnen(); }));
			}
		}
		Zeile("Gesamtwerk", null);
		foreach (var x in sim.Komplexe) Zeile(x.name, x);
		Text("OEE = Verfügbarkeit × Leistung × Qualität. Verfügbarkeit sinkt durch Störungen und Strommangel, Leistung durch Warten auf Material, Qualität durch Ausschuss.", new Color(.62f, .67f, .7f));
	}

	void Auftraege()
	{
		if (!sim.Fx("Erste Teile")) { Text("Kundenaufträge starten nach dem Meilenstein „Erste Teile“."); return; }
		Text("Laufend (höchstens 3)", new Color(.62f, .67f, .7f));
		if (sim.Auftraege.Count == 0) Text("Kein Auftrag angenommen.");
		foreach (var a in sim.Auftraege.ToList())
		{
			var h = new HBoxContainer(); inhalt.AddChild(h);
			h.AddChild(new Label { Text = $"{a.kunde}: {Z(a.n)} {Daten.ItemName[a.k]} · Lager {Z(sim.G.stock[a.k])} · {Z(a.lohn)} Cr · noch {Math.Max(0, Math.Round((a.bis - sim.G.t) / 60))} min", SizeFlagsHorizontal = SizeFlags.ExpandFill });
			h.AddChild(Knopf("Ausliefern", () => { spiel.Oberflaeche.Toast(sim.AuftragAusliefern(a.id)); Zeichnen(); }));
			h.AddChild(Knopf("Abbrechen", () => { spiel.Oberflaeche.Toast(sim.AuftragAbbrechen(a.id)); Zeichnen(); }));
		}
		Text("Angebote", new Color(.62f, .67f, .7f));
		if (sim.Angebote.Count == 0) Text("Neue Angebote kommen laufend herein.");
		foreach (var a in sim.Angebote.ToList())
		{
			var h = new HBoxContainer(); inhalt.AddChild(h);
			h.AddChild(new Label { Text = $"{a.kunde}: {Z(a.n)} {Daten.ItemName[a.k]} · {Z(a.lohn)} Cr · {Math.Round(a.dauer / 60)} min Zeit", SizeFlagsHorizontal = SizeFlags.ExpandFill });
			h.AddChild(Knopf("Annehmen", () => { sim.AuftragAn(a.id); Zeichnen(); }));
		}
		Text("Ein Auftrag wird aus dem Lager der Zentrale erfüllt. Credits brauchst du für Aufrüstungen und Mitarbeiter.", new Color(.62f, .67f, .7f));
	}

	static readonly (string id, string name)[] SENS = { ("lager", "Lagerbestand"), ("last", "Netzlast %"), ("stoer", "Störungen im Komplex"), ("zustand", "Zustand % im Komplex"), ("oee", "OEE % im Komplex"), ("ausschuss", "Ausschuss im Komplex") };

	void Logik()
	{
		if (!sim.Fx("Kraftwerk")) { Text("Die SPS-Logik startet nach dem Meilenstein „Kraftwerk“."); return; }
		Text("Jede Zeile ist ein Strompfad: links die Bedingungen, rechts das Ziel. Ist die Bedingung wahr, wird der Komplex geschaltet, sonst gilt das Gegenteil.", new Color(.62f, .67f, .7f));
		var items = Enumerable.Range(0, Daten.ItemId.Length).Where(i => sim.G.total[i] > 0 || sim.G.stock[i] > 0).ToList();
		OptionButton Wahl<T>((T id, string name)[] l, T wert, Action<T> setzen)
		{
			var o = new OptionButton { FocusMode = FocusModeEnum.None };
			for (int i = 0; i < l.Length; i++) { o.AddItem(l[i].name); if (Equals(l[i].id, wert)) o.Select(i); }
			o.ItemSelected += i => { setzen(l[i].id); Zeichnen(); };
			return o;
		}
		var kl = sim.Komplexe.Select(x => (x.id, x.name)).ToArray();
		void Kond(HBoxContainer h, Bedingung c)
		{
			h.AddChild(Wahl(SENS, c.s, v => c.s = v));
			if (c.s == "lager") h.AddChild(Wahl(items.Select(i => (i, Daten.ItemName[i])).ToArray(), c.i, v => c.i = v));
			else if (c.s != "last") h.AddChild(Wahl(kl, c.x, v => c.x = v));
			h.AddChild(Wahl(new[] { ("<", "<"), (">", ">") }, c.op, v => c.op = v));
			var z = new SpinBox { MinValue = -1e9, MaxValue = 1e9, Value = c.v, CustomMinimumSize = new Vector2(90, 0) };
			z.ValueChanged += v => c.v = v; h.AddChild(z);
		}
		for (int n = 0; n < sim.Sps.Count; n++)
		{
			var r = sim.Sps[n]; int idx = n;
			var h = new HBoxContainer(); inhalt.AddChild(h);
			h.AddChild(new ColorRect { Color = r.q ? new Color(.94f, .71f, .16f) : new Color(.25f, .28f, .3f), CustomMinimumSize = new Vector2(12, 12) });
			Kond(h, r.a);
			h.AddChild(Wahl(new[] { (0, "—"), (1, "UND") }, r.b != null ? 1 : 0, v => r.b = v == 1 ? new Bedingung { i = Daten.Item["ersatzteil"] } : null));
			if (r.b != null) Kond(h, r.b);
			h.AddChild(new Label { Text = " → " });
			h.AddChild(Wahl(kl, r.x, v => r.x = v));
			h.AddChild(Wahl(new[] { ("ein", "EIN"), ("aus", "AUS"), ("vorrang", "RECYCLING-VORRANG") }, r.t, v => r.t = v));
			h.AddChild(Knopf("×", () => { sim.Sps.RemoveAt(idx); Zeichnen(); }));
		}
		inhalt.AddChild(Knopf("Regel hinzufügen", () => { sim.Sps.Add(new Regel { a = new Bedingung { i = Daten.Item["ersatzteil"] }, x = sim.Komplexe.FirstOrDefault()?.id ?? 0 }); Zeichnen(); }));
		if (kl.Length == 0) Text("Markiere zuerst einen Komplex in der Übersicht.", new Color(.62f, .67f, .7f));
	}

	void Personal()
	{
		var W = sim.Arb;
		int bau = W.Count(w => w.job != 0 && w.typ == "bau"), rep = W.Count(w => w.job != 0 && w.typ == "rep");
		var sites = sim.machines.Where(e => e.bau > 0).ToList();
		var h = new HBoxContainer(); inhalt.AddChild(h);
		h.AddChild(new Label { Text = $"Mitarbeiter: {sim.G.arb}   ", SizeFlagsHorizontal = SizeFlags.ExpandFill });
		h.AddChild(Knopf($"Einstellen · {Daten.ArbPreis} Cr", () => { spiel.Oberflaeche.Toast(sim.PersonalAendern(1)); Zeichnen(); }));
		h.AddChild(Knopf("Entlassen", () => { sim.PersonalAendern(-1); Zeichnen(); }));
		Text($"Lohn: {Z(sim.G.arb * Daten.ArbLohn)} Cr/min ({Daten.ArbLohn} Cr pro Kopf und Minute)");
		Text($"Kasse: {Z(sim.G.cr)} Cr" + (sim.G.cr < 0 ? " · Lohnrückstand: Alle arbeiten nur mit 40 % Tempo." : " · Löhne sind bezahlt."), sim.G.cr < 0 ? new Color(.86f, .27f, .2f) : null);
		Text($"Gerade beschäftigt: {bau + rep} / {sim.G.arb} · {bau} bauen · {rep} reparieren · {sim.G.arb - bau - rep} frei");
		Text($"Baustellen: {sites.Count}" + (sites.Any(e => e.unr > 0) ? $" · {sites.Count(e => e.unr > 0)} nicht erreichbar" : " · alle erreichbar"));
		foreach (var e in sites.Where(e => e.unr > 0))
			inhalt.AddChild(Knopf($"{e.def.Name} bei {e.x}, {e.y} zeigen", () => { Zeigen(false); if (spiel.Ich.An) spiel.Ich.Einschalten(new Vector3(e.x, 0, e.y + e.def.S + 2)); else spiel.Kamera.Setze(new Vector3(e.x, 0, e.y), 40); }));
		Text("Mitarbeiter bauen neue Gebäude und reparieren Maschinen. Sie laufen von der Zentrale zur Arbeit und brauchen einen Weg über Land: Wasser und Absätze von mehr als einer Ebene überbrückst du mit Fundamenten. Bänder, Greifarme, Verteiler, Masten und Gleise stehen sofort.", new Color(.62f, .67f, .7f));
	}
}
