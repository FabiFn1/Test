// Oberfläche: Strom und Lager (rechts oben), Meilenstein (links oben), Bauleiste (unten), Maschinenfenster (rechts),
// Meldungen (Mitte oben) und Menü (Esc). Aufbau und Texte wie in der JavaScript-Fassung.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Schichtwerk;

public partial class Oberflaeche : CanvasLayer
{
	Spiel spiel;
	Sim sim => spiel.Sim;
	Bedienung bed;
	ColorRect kreuz;
	bool tafelnAus;
	public bool OhneOberflaeche; // für Aufnahmen: nur das Bild
	PanelContainer tafelRechts, tafelLinks;
	Control wurzel;
	Label ichHilfe, info, leistung, stromText, kasse, personal, msKopf, msName, msHinweis, inspTitel, inspText;
	ProgressBar stromBalken;
	VBoxContainer lager, msListe, inspBox, meldungen;
	HBoxContainer leiste;
	PanelContainer insp, menue;
	public Leitwarte Leitwarte;
	public Technik Technik;
	public Einweisung Einweisung;
	OptionButton rezeptWahl, filterWahl, zielWahl;
	Button tierKnopf, repKnopf, startKnopf, ausKnopf;
	readonly List<(Label l, double bis)> toasts = new();
	double takt;
	string leisteSig = "";
	List<string> slots = new();
	static readonly Color TAFEL = new(.09f, .12f, .14f, .93f), SIGNAL = new(.94f, .71f, .16f), MATT = new(.62f, .67f, .7f), STOER = new(.86f, .27f, .2f), OK = new(.35f, .78f, .45f);

	public void Starte(Spiel s, Bedienung b)
	{
		spiel = s; bed = b;
		bed.Geaendert += () => { leisteSig = ""; InspAufbauen(); };
		wurzel = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
		wurzel.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		AddChild(wurzel);
		wurzel.Theme = Thema();

		// Rechts oben: Strom, Lager, Kasse, Personal, Tempo
		var rechts = tafelRechts = Tafel(wurzel, Control.LayoutPreset.TopRight, new Vector2(-292, 12), 280);
		var rb = new VBoxContainer(); rechts.AddChild(rb);
		rb.AddChild(Etikett("STROM", MATT));
		stromText = new Label(); rb.AddChild(stromText);
		stromBalken = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(0, 8) }; rb.AddChild(stromBalken);
		var kopf = new HBoxContainer(); rb.AddChild(kopf);
		kopf.AddChild(new Label { Text = "LAGER ZENTRALE", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Modulate = MATT });
		kasse = new Label { Modulate = SIGNAL }; kopf.AddChild(kasse);
		lager = new VBoxContainer(); rb.AddChild(lager);
		var ph = new HBoxContainer(); rb.AddChild(ph);
		personal = new Label { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }; ph.AddChild(personal);
		ph.AddChild(Knopf("+", () => Toast(sim.PersonalAendern(1)), "Mitarbeiter einstellen (" + Daten.ArbPreis + " Cr)"));
		ph.AddChild(Knopf("−", () => sim.PersonalAendern(-1), "Mitarbeiter entlassen"));
		var tempo = new HBoxContainer(); rb.AddChild(tempo);
		tempo.AddChild(Knopf("❚❚", () => sim.G.speed = sim.G.speed > 0 ? 0 : 1, "Pause (Leertaste)"));
		tempo.AddChild(Knopf("1×", () => sim.G.speed = 1));
		tempo.AddChild(Knopf("3×", () => sim.G.speed = 3));
		var fenster = new HBoxContainer(); rb.AddChild(fenster);
		fenster.AddChild(Knopf("Leitwarte", () => Leitwarte.Zeigen(true), "Leitwarte (L)"));
		fenster.AddChild(Knopf("Technik", () => Technik.Zeigen(true), "Meilensteine, Rezepte und Bauwerke (T)"));
		fenster.AddChild(Knopf("Menü", () => MenueZeigen(true), "Menü (Esc)"));

		// Links oben: Meilenstein
		var links = tafelLinks = Tafel(wurzel, Control.LayoutPreset.TopLeft, new Vector2(12, 12), 330);
		var lb = new VBoxContainer(); links.AddChild(lb);
		msKopf = Etikett("", MATT); lb.AddChild(msKopf);
		msName = new Label(); msName.AddThemeFontSizeOverride("font_size", 22); lb.AddChild(msName);
		msListe = new VBoxContainer(); lb.AddChild(msListe);
		msHinweis = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(306, 0) }; lb.AddChild(msHinweis);

		// Unten: Bauleiste
		var unten = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop };
		unten.AddThemeStyleboxOverride("panel", Box(TAFEL));
		unten.SetAnchorsPreset(Control.LayoutPreset.CenterBottom);
		unten.GrowHorizontal = Control.GrowDirection.Both; unten.GrowVertical = Control.GrowDirection.Begin;
		unten.Position = new Vector2(0, -12);
		wurzel.AddChild(unten);
		leiste = new HBoxContainer(); leiste.AddThemeConstantOverride("separation", 3); unten.AddChild(leiste);
		leiste.Theme = new Theme { DefaultFontSize = 14 };

		// Rechts: Maschinenfenster
		insp = Tafel(wurzel, Control.LayoutPreset.TopRight, new Vector2(-292, 420), 280);
		insp.Visible = false;
		inspBox = new VBoxContainer(); insp.AddChild(inspBox);
		inspTitel = new Label(); inspTitel.AddThemeFontSizeOverride("font_size", 20); inspBox.AddChild(inspTitel);
		inspText = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(256, 0) }; inspBox.AddChild(inspText);
		rezeptWahl = new OptionButton(); inspBox.AddChild(rezeptWahl);
		rezeptWahl.ItemSelected += i => { var e = bed.Auswahl; if (e == null) return; var id = rezeptWahl.GetItemMetadata((int)i).AsString(); RezeptSetzen(e, id); };
		filterWahl = new OptionButton(); inspBox.AddChild(filterWahl);
		filterWahl.ItemSelected += i => { var e = bed.Auswahl; if (e != null) e.f = filterWahl.GetItemMetadata((int)i).AsInt32(); };
		zielWahl = new OptionButton(); inspBox.AddChild(zielWahl);
		zielWahl.ItemSelected += i => { var e = bed.Auswahl; if (e != null) { e.link = zielWahl.GetItemMetadata((int)i).AsInt32(); e.pfadV = -1; } };
		var kn = new HFlowContainer(); inspBox.AddChild(kn);
		tierKnopf = Knopf("Aufrüsten", () => { if (bed.Auswahl != null) sim.TierUp(bed.Auswahl); InspAufbauen(); }); kn.AddChild(tierKnopf);
		repKnopf = Knopf("Reparieren", () => { if (bed.Auswahl != null) { sim.Reparieren(new[] { bed.Auswahl }); } }); kn.AddChild(repKnopf);
		startKnopf = Knopf("Rakete starten", () => sim.RaketeStarten(bed.Auswahl)); kn.AddChild(startKnopf);
		ausKnopf = Knopf("Aus", () => { if (bed.Auswahl != null) bed.Auswahl.off = !bed.Auswahl.off; }); kn.AddChild(ausKnopf);
		kn.AddChild(Knopf("Abreißen", () => { if (bed.Auswahl != null) { sim.Remove(bed.Auswahl); bed.AuswahlSetzen(null); } }));
		kn.AddChild(Knopf("Schließen", () => bed.AuswahlSetzen(null)));

		// Meldungen
		meldungen = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
		meldungen.SetAnchorsPreset(Control.LayoutPreset.CenterTop);
		meldungen.GrowHorizontal = Control.GrowDirection.Both;
		meldungen.Position = new Vector2(0, 14);
		wurzel.AddChild(meldungen);

		menue = MenueBauen(wurzel);
		Leitwarte = new Leitwarte(); wurzel.AddChild(Leitwarte); Leitwarte.Starte(spiel, Box(TAFEL));
		Technik = new Technik(); wurzel.AddChild(Technik); Technik.Starte(spiel, Box(TAFEL));
		Einweisung = new Einweisung(); wurzel.AddChild(Einweisung); Einweisung.Starte(spiel, Box(TAFEL));
		leistung = new Label { Visible = false, Position = new Vector2(12, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
		leistung.SetAnchorsPreset(Control.LayoutPreset.CenterTop); leistung.GrowHorizontal = Control.GrowDirection.Both; leistung.HorizontalAlignment = HorizontalAlignment.Center; leistung.Position = new Vector2(-420, 8); leistung.Size = new Vector2(840, 0);
		leistung.AddThemeColorOverride("font_outline_color", Colors.Black); leistung.AddThemeConstantOverride("outline_size", 4);
		wurzel.AddChild(leistung);
		// Fadenkreuz und Tastenhinweis der Ich-Perspektive
		kreuz = new ColorRect { Color = Colors.White, Size = new Vector2(6, 6), MouseFilter = Control.MouseFilterEnum.Ignore };
		kreuz.SetAnchorsPreset(Control.LayoutPreset.Center); kreuz.Position -= new Vector2(3, 3);
		wurzel.AddChild(kreuz);
		ichHilfe = new Label { MouseFilter = Control.MouseFilterEnum.Ignore, HorizontalAlignment = HorizontalAlignment.Center };
		ichHilfe.SetAnchorsPreset(Control.LayoutPreset.CenterBottom); ichHilfe.GrowHorizontal = Control.GrowDirection.Both; ichHilfe.Position = new Vector2(0, -74);
		ichHilfe.AddThemeColorOverride("font_outline_color", Colors.Black); ichHilfe.AddThemeConstantOverride("outline_size", 5);
		wurzel.AddChild(ichHilfe);
		info = new Label { MouseFilter = Control.MouseFilterEnum.Ignore, Visible = false };
		info.AddThemeColorOverride("font_outline_color", Colors.Black); info.AddThemeConstantOverride("outline_size", 5);
		wurzel.AddChild(info);
	}

	public StyleBox Tafelbox() => Box(TAFEL);

	// ---------- Bausteine ----------
	static StyleBoxFlat Box(Color c) => new() { BgColor = c, ContentMarginLeft = 12, ContentMarginRight = 12, ContentMarginTop = 10, ContentMarginBottom = 10, CornerRadiusBottomLeft = 4, CornerRadiusBottomRight = 4, CornerRadiusTopLeft = 4, CornerRadiusTopRight = 4 };

	static Theme Thema()
	{
		var t = new Theme();
		t.DefaultFontSize = 15;
		var k = new StyleBoxFlat { BgColor = new Color(.16f, .2f, .23f), ContentMarginLeft = 8, ContentMarginRight = 8, ContentMarginTop = 4, ContentMarginBottom = 4 };
		var kh = (StyleBoxFlat)k.Duplicate(); kh.BgColor = new Color(.25f, .3f, .34f);
		var ka = (StyleBoxFlat)k.Duplicate(); ka.BgColor = SIGNAL;
		t.SetStylebox("normal", "Button", k); t.SetStylebox("hover", "Button", kh); t.SetStylebox("pressed", "Button", ka);
		t.SetColor("font_pressed_color", "Button", Colors.Black);
		t.SetStylebox("background", "ProgressBar", new StyleBoxFlat { BgColor = new Color(.2f, .24f, .27f) });
		t.SetStylebox("fill", "ProgressBar", new StyleBoxFlat { BgColor = SIGNAL });
		return t;
	}

	PanelContainer Tafel(Control eltern, Control.LayoutPreset ecke, Vector2 versatz, float breite)
	{
		var p = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop, CustomMinimumSize = new Vector2(breite, 0) };
		p.AddThemeStyleboxOverride("panel", Box(TAFEL));
		p.SetAnchorsPreset(ecke);
		p.Position = (ecke == Control.LayoutPreset.TopRight ? new Vector2(eltern.GetViewportRect().Size.X, 0) : Vector2.Zero) + versatz;
		if (ecke == Control.LayoutPreset.TopRight) { p.AnchorLeft = 1; p.AnchorRight = 1; p.OffsetLeft = versatz.X; p.OffsetRight = versatz.X + breite; p.OffsetTop = versatz.Y; }
		eltern.AddChild(p);
		return p;
	}

	static Label Etikett(string t, Color c) => new() { Text = t, Modulate = c };

	static Button Knopf(string t, Action a, string tip = null)
	{
		var b = new Button { Text = t, TooltipText = tip ?? "", FocusMode = Control.FocusModeEnum.None };
		b.Pressed += a;
		return b;
	}

	public void Toast(string s)
	{
		if (string.IsNullOrEmpty(s)) return;
		var p = new PanelContainer(); p.AddThemeStyleboxOverride("panel", Box(TAFEL));
		var l = new Label { Text = s, HorizontalAlignment = HorizontalAlignment.Center }; p.AddChild(l);
		meldungen.AddChild(p);
		toasts.Add((l, Time.GetTicksMsec() / 1000.0 + 4.5));
		while (toasts.Count > 4) { toasts[0].l.GetParent().QueueFree(); toasts.RemoveAt(0); }
	}

	static string Zahl(double v) => Math.Round(v).ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("de-DE"));

	// ---------- Laufend auffrischen ----------
	public override void _Process(double delta)
	{
		if (sim == null) return;
		wurzel.Visible = spiel.Titel == null && !OhneOberflaeche;
		tafelRechts.Visible = tafelLinks.Visible = !tafelnAus;
		Einweisung.Modulate = tafelnAus ? new Color(1, 1, 1, 0) : Colors.White;
		foreach (var (art, text) in sim.Meldungen) { if (art == "toast") Toast(text); else if (art == "sfx") spiel.Klang.Spiele(text); else if (art == "meilenstein") { leisteSig = ""; spiel.Klang.Spiele("meilenstein"); } }
		sim.Meldungen.Clear();
		double jetzt = Time.GetTicksMsec() / 1000.0;
		for (int i = toasts.Count - 1; i >= 0; i--) if (toasts[i].bis < jetzt) { toasts[i].l.GetParent().QueueFree(); toasts.RemoveAt(i); }
		LeisteAufbauen();
		InfoAmZeiger();
		bool ich = spiel.Ich.An, gef = spiel.Ich.Gefangen;
		kreuz.Visible = ich && gef;
		ichHilfe.Visible = ich && !menue.Visible;
		if (ich) ichHilfe.Text = gef ? "P: Draufsicht · B: Bau-Drohne · Alt: Mauszeiger · Umschalt: rennen · Leertaste: springen · Mausrad/R: drehen · Rechtsklick: Werkzeug weg" : "Mauszeiger frei – Klick ins Bild zum Umsehen · P: Draufsicht";
		if (leistung.Visible) leistung.Text = $"{Engine.GetFramesPerSecond()} FPS · Bild {1000.0 / Math.Max(1, Engine.GetFramesPerSecond()):0.0} ms · Spiellogik {spiel.Zeiten.Values.Sum():0.0} ms · Simulation {spiel.SimMs:0.0} ms · {sim.E.Count:N0} Bauwerke · {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)} Zeichenaufrufe · {RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalPrimitivesInFrame) / 1e6:0.0} Mio. Dreiecke\n" + string.Join(" · ", spiel.Zeiten.OrderByDescending(z => z.Value).Take(6).Select(z => $"{z.Key} {z.Value:0.0}")) + "\nSpitzen: " + string.Join(" · ", spiel.Spitzen.OrderByDescending(z => z.Value).Take(4).Select(z => $"{z.Key} {z.Value:0}"));
		takt += delta;
		if (takt < .25) return;
		takt = 0;
		// Strom des Netzes der Zentrale
		var z = sim.Zentrale; var n = z?.net;
		double gen = n?.gen ?? 0, dem = n?.dem ?? 0;
		stromText.Text = $"{Zahl(dem)} / {Zahl(gen)} MW   ·   {Atmosphaere.NAME.GetValueOrDefault(spiel.Atmosphaere.Typ)}";
		stromBalken.MaxValue = Math.Max(1, gen); stromBalken.Value = Math.Min(dem, gen);
		stromBalken.Modulate = dem > gen ? STOER : Colors.White;
		kasse.Text = Zahl(sim.G.cr) + " CR";
		kasse.Modulate = sim.G.cr < 0 ? STOER : SIGNAL;
		personal.Text = $"Personal  {sim.Arb.Count(w => w.job == 0)} frei / {sim.G.arb}";
		// Lager: was vorrätig ist, mit Liefermenge je Minute
		var zeilen = Enumerable.Range(0, Daten.ItemId.Length).Where(i => sim.G.stock[i] >= 1 || sim.rateShow[i] > 0).OrderByDescending(i => sim.rateShow[i]).ThenByDescending(i => sim.G.stock[i]).Take(14).ToList();
		while (lager.GetChildCount() < zeilen.Count) { var h = new HBoxContainer(); h.AddChild(new TextureRect { CustomMinimumSize = new Vector2(22, 22), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered }); h.AddChild(new Label { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }); h.AddChild(new Label { Modulate = OK }); h.AddChild(new Label()); lager.AddChild(h); }
		for (int i = 0; i < lager.GetChildCount(); i++)
		{
			var h = (HBoxContainer)lager.GetChild(i); h.Visible = i < zeilen.Count;
			if (!h.Visible) continue;
			int k = zeilen[i];
			((TextureRect)h.GetChild(0)).Texture = Symbole.Bild?[k];
			((Label)h.GetChild(1)).Text = Daten.ItemName[k];
			((Label)h.GetChild(2)).Text = sim.rateShow[k] > 0 ? $"+{Zahl(sim.rateShow[k])}/min " : "";
			((Label)h.GetChild(3)).Text = Zahl(sim.G.stock[k]);
		}
		// Meilenstein
		int ms = sim.G.ms;
		if (sim.G.frei)
		{
			msKopf.Text = "FREIES BAUEN"; msName.Text = $"{sim.E.Count:N0} Bauwerke";
			foreach (var c in msListe.GetChildren()) ((Control)c).Visible = false;
			msHinweis.Text = "Alle Bauwerke sind freigeschaltet, Meilensteine gibt es hier nicht. Tab zeigt alle Bauwerke, H blendet die Tafeln aus.";
		}
		else if (ms < Daten.MS.Length)
		{
			var m = Daten.MS[ms];
			msKopf.Text = $"MEILENSTEIN {ms + 1} VON {Daten.MS.Length}";
			msName.Text = m.Name;
			while (msListe.GetChildCount() < m.Need.Length) { var v = new VBoxContainer(); var h = new HBoxContainer(); h.AddChild(new Label { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill }); h.AddChild(new Label { Modulate = MATT }); v.AddChild(h); v.AddChild(new ProgressBar { ShowPercentage = false, CustomMinimumSize = new Vector2(0, 6) }); msListe.AddChild(v); }
			for (int i = 0; i < msListe.GetChildCount(); i++)
			{
				var v = (VBoxContainer)msListe.GetChild(i); v.Visible = i < m.Need.Length;
				if (!v.Visible) continue;
				int it = m.Need[i].item; double need = sim.Need(ms, it), got = Math.Min(need, sim.G.del[it]);
				var h = (HBoxContainer)v.GetChild(0);
				((Label)h.GetChild(0)).Text = Daten.ItemName[it];
				((Label)h.GetChild(1)).Text = $"{Zahl(got)} / {Zahl(need)}";
				var pb = (ProgressBar)v.GetChild(1); pb.MaxValue = need; pb.Value = got;
			}
			msHinweis.Text = m.Hint;
		}
		else { msKopf.Text = "ALLE MEILENSTEINE GESCHAFFT"; msName.Text = "Raketen: " + sim.G.rockets; msHinweis.Text = "Baue weiter aus – jede Rakete zählt."; }
		InspLive();
	}

	PopupMenu alleMenue;

	void InfoAmZeiger()
	{
		var z = bed.Zeiger;
		string t = null;
		if (z != null && bed.Werkzeug == null && !menue.Visible)
		{
			var (x, y) = bed.FeinFeld;
			var e = sim.At(x, y);
			if (e != null) t = e.def.Name + (e.bau > 0 ? " · Baustelle" : e.Maschine ? " · " + ST.GetValueOrDefault(e.st, e.st) : "");
			else if (x >= 0 && y >= 0 && x < Welt.N && y < Welt.N)
			{
				int i = y * Welt.N + x, o = sim.W.Ore[i];
				if (o != 0 && sim.W.Amt[i] > 0)
				{
					int p = sim.W.Pid[i];
					t = o == 7 ? "Ölquelle" : $"{Daten.ItemName[Daten.Item[Welt.ORES[o]]]} · Dieses Feld: {Zahl(sim.W.Amt[i])}\nVorkommen gesamt: {Zahl(sim.W.PT.GetValueOrDefault(p))} · Größe: {sim.W.PC.GetValueOrDefault(p)} Felder";
				}
			}
		}
		info.Visible = t != null;
		if (t != null) { info.Text = t; info.Position = (spiel.Ich.An && spiel.Ich.Gefangen ? GetViewport().GetVisibleRect().Size / 2 : GetViewport().GetMousePosition()) + new Vector2(18, 14); }
	}

	void LeisteAufbauen()
	{
		var av = sim.Avail();
		string sig = string.Join(",", av) + "|" + bed.Werkzeug;
		if (sig == leisteSig) return;
		leisteSig = sig;
		// Zehn Plätze wie im Original: die ersten freigeschalteten Bauwerke; alle übrigen über „Alle Bauwerke“ (Tab)
		slots = av.Take(10).ToList();
		foreach (var c in leiste.GetChildren()) c.QueueFree();
		for (int i = 0; i < slots.Count; i++)
		{
			string k = slots[i]; var d = Daten.K[k];
			var b = Knopf((i == 9 ? "0" : (i + 1).ToString()) + " " + d.Name, () => bed.WerkzeugSetzen(bed.Werkzeug == k ? null : k), d.Name + "\n" + sim.KostenText(k) + "\n\n" + d.Info);
			b.ToggleMode = true; b.ButtonPressed = bed.Werkzeug == k;
			leiste.AddChild(b);
		}
		if (av.Count > 10)
		{
			var alle = Knopf("Tab  Alle", AlleZeigen, "Alle freigeschalteten Bauwerke");
			alle.ToggleMode = true; alle.ButtonPressed = bed.Werkzeug != null && !slots.Contains(bed.Werkzeug) && Daten.K.ContainsKey(bed.Werkzeug) && bed.Werkzeug != "x" && bed.Werkzeug != "fx";
			leiste.AddChild(alle);
		}
		var x = Knopf("X Abriss", () => bed.WerkzeugSetzen(bed.Werkzeug == "x" ? null : "x"), "Abreißen: klicken oder ziehen. Das Material kommt zurück.");
		x.ToggleMode = true; x.ButtonPressed = bed.Werkzeug == "x"; leiste.AddChild(x);
		if (!slots.Contains("fundament")) return;
		var fx = Knopf("Fund. weg", () => bed.WerkzeugSetzen(bed.Werkzeug == "fx" ? null : "fx"), "Fundament abreißen: " + Daten.K["fx"].Info);
		fx.ToggleMode = true; fx.ButtonPressed = bed.Werkzeug == "fx"; leiste.AddChild(fx);
	}

	void AlleZeigen()
	{
		if (alleMenue == null)
		{
			alleMenue = new PopupMenu();
			AddChild(alleMenue);
			alleMenue.IndexPressed += i => bed.WerkzeugSetzen(alleMenue.GetItemMetadata((int)i).AsString());
		}
		alleMenue.Clear();
		foreach (var k in sim.Avail())
		{
			alleMenue.AddItem(Daten.K[k].Name + "   ·   " + sim.KostenText(k));
			alleMenue.SetItemMetadata(alleMenue.ItemCount - 1, k);
			alleMenue.SetItemTooltip(alleMenue.ItemCount - 1, Daten.K[k].Info);
		}
		var groesse = GetViewport().GetVisibleRect().Size;
		alleMenue.Popup(new Rect2I((int)(groesse.X / 2 - 220), (int)(groesse.Y - 520), 440, 460));
	}

	public override void _UnhandledKeyInput(InputEvent ev)
	{
		if (ev is not InputEventKey k || !k.Pressed || k.Echo || spiel.Titel != null) return;
		if (k.Keycode >= Key.Key0 && k.Keycode <= Key.Key9)
		{
			int i = k.Keycode == Key.Key0 ? 9 : (int)(k.Keycode - Key.Key1);
			if (i < slots.Count) bed.WerkzeugSetzen(bed.Werkzeug == slots[i] ? null : slots[i]);
		}
		else if (k.Keycode == Key.Space && !spiel.Ich.An) sim.G.speed = sim.G.speed > 0 ? 0 : 1;
		else if (k.Keycode == Key.Pause) sim.G.speed = sim.G.speed > 0 ? 0 : 1;
		else if (k.Keycode == Key.F3) leistung.Visible = !leistung.Visible;
		else if (k.Keycode == Key.H) { tafelnAus = !tafelnAus; Toast(tafelnAus ? "Tafeln ausgeblendet (H blendet sie wieder ein)." : ""); }
		else if (k.Keycode == Key.Tab) AlleZeigen();
		else if (k.Keycode == Key.L) Leitwarte.Zeigen(!Leitwarte.Visible);
		else if (k.Keycode == Key.T) Technik.Zeigen(!Technik.Visible);
		else if (k.Keycode == Key.Escape)
		{
			if (Leitwarte.Visible) Leitwarte.Zeigen(false);
			else if (Technik.Visible) Technik.Zeigen(false);
			else if (menue.Visible) MenueZeigen(false);
			else if (bed.Werkzeug != null) bed.WerkzeugSetzen(null);
			else if (bed.Auswahl != null) bed.AuswahlSetzen(null);
			else MenueZeigen(true);
		}
	}

	// ---------- Maschinenfenster ----------
	static readonly Dictionary<string, string> ST = new() { ["ok"] = "läuft", ["wait"] = "wartet", ["blocked"] = "Ausgang voll", ["noPower"] = "kein Strom", ["defekt"] = "defekt", ["off"] = "ausgeschaltet" };

	void RezeptSetzen(Ent e, string id)
	{
		if (e.rez == id || e.inv == null) return;
		// Wie im Maschinenfenster des Originals: Inhalt geht zurück ins Lager
		for (int i = 0; i < e.inv.Length; i++) if (e.inv[i] > 0) sim.G.stock[i] += e.inv[i];
		Array.Clear(e.inv); e.prog = 0; e.outq.Clear(); e.rez = id;
	}

	void InspAufbauen()
	{
		var e = bed.Auswahl;
		insp.Visible = e != null;
		if (e == null) return;
		inspTitel.Text = e.def.Name;
		string bas = Daten.Basis(e.k);
		var rz = Daten.Rez.Values.Where(r => r.B == bas).ToList();
		rezeptWahl.Visible = rz.Count > 0;
		rezeptWahl.Clear();
		if (rz.Count > 0)
		{
			rezeptWahl.AddItem("Rezept wählen …"); rezeptWahl.SetItemMetadata(0, "");
			foreach (var r in rz)
			{
				rezeptWahl.AddItem($"{Daten.ItemName[r.Out]} ×{r.OutN} ← {string.Join(" + ", r.In.Select(q => q.n + " " + Daten.ItemName[q.item]))} · {r.T} s");
				rezeptWahl.SetItemMetadata(rezeptWahl.ItemCount - 1, r.Id);
				if (e.rez == r.Id) rezeptWahl.Select(rezeptWahl.ItemCount - 1);
			}
		}
		bool filter = e.k is "sortierer" or "greifer" or "langgreifer" or "versand";
		filterWahl.Visible = filter; filterWahl.Clear();
		if (filter)
		{
			filterWahl.AddItem(e.k == "versand" ? "Ins Lager schicken" : "Kein Filter"); filterWahl.SetItemMetadata(0, -1);
			for (int i = 0; i < Daten.ItemId.Length; i++)
			{
				if (sim.G.total[i] <= 0 && sim.G.stock[i] <= 0 && e.f != i) continue;
				filterWahl.AddItem((e.k == "versand" ? "Liefern: " : "Nur ") + Daten.ItemName[i]); filterWahl.SetItemMetadata(filterWahl.ItemCount - 1, i);
				if (e.f == i) filterWahl.Select(filterWahl.ItemCount - 1);
			}
		}
		bool ziel = e.k is "bahnhof" or "drohnenhafen";
		zielWahl.Visible = ziel; zielWahl.Clear();
		if (ziel)
		{
			zielWahl.AddItem("Ziel wählen …"); zielWahl.SetItemMetadata(0, 0);
			foreach (var z in sim.Art(e.k).Where(q => q != e))
			{
				zielWahl.AddItem($"{e.def.Name} bei {z.x}, {z.y}"); zielWahl.SetItemMetadata(zielWahl.ItemCount - 1, z.id);
				if (e.link == z.id) zielWahl.Select(zielWahl.ItemCount - 1);
			}
		}
		tierKnopf.Visible = e.Maschine && sim.Wears(e) && e.tier < 2;
		if (tierKnopf.Visible) { int n = e.tier + 1; tierKnopf.Text = $"Aufrüsten auf Stufe {n + 1} · {string.Join(", ", Daten.TierKosten[n].Select(q => q.n + " " + Daten.ItemName[q.item]))} · {Daten.TierCr[n]} Cr"; tierKnopf.Disabled = !sim.TierFrei(n); }
		startKnopf.Visible = e.k == "raketensilo";
		InspLive();
	}

	void InspLive()
	{
		var e = bed.Auswahl;
		if (e == null || !insp.Visible) return;
		if (!sim.E.ContainsKey(e.id)) { bed.AuswahlSetzen(null); return; }
		var t = new System.Text.StringBuilder();
		if (e.bau > 0) t.AppendLine(e.unr > 0 ? "Baustelle · nicht erreichbar: Wasser oder ein zu hoher Absatz versperrt den Weg." : $"Baustelle · {Math.Round((1 - e.bau / e.bau0) * 100)} %");
		else if (e.Maschine) t.AppendLine("Zustand: " + ST.GetValueOrDefault(e.st, e.st) + (e.tier > 0 ? $" · Stufe {e.tier + 1}" : ""));
		if (e.Maschine && sim.Wears(e)) t.AppendLine($"Verschleiß: {Math.Round(e.hp * 100)} % in Ordnung");
		if (e.k is "bohrer" or "schnellbohrer" or "oelpumpe") t.AppendLine(e.ore > 0 ? $"Fördert {Daten.ItemName[Daten.Item[Welt.ORES[e.ore]]]} · {e.oreN} Felder in Reichweite" : "Kein Vorkommen mehr in Reichweite.");
		if (e.def.Gen > 0) t.AppendLine($"Erzeugt {e.def.Gen} MW" + (e.def.Burn > 0 ? (e.burn > 0 ? " · brennt" : " · braucht " + Daten.ItemName[Daten.Item[e.def.Fuel ?? "kohle"]]) : ""));
		else if (e.def.P > 0) t.AppendLine($"Braucht {e.def.P * e.oc * e.oc * Daten.Tier[e.tier].pw:0.#} MW");
		if (e.rez != null && e.prog > 0) t.AppendLine($"Fortschritt {Math.Round(e.prog / Daten.Rez[e.rez].T * 100)} %");
		if (e.inv != null)
		{
			var inh = Enumerable.Range(0, e.inv.Length).Where(i => e.inv[i] > 0).Select(i => e.inv[i] + " " + Daten.ItemName[i]).ToList();
			if (inh.Count > 0) t.AppendLine("Inhalt: " + string.Join(", ", inh));
			if (e.outq.Count > 0) t.AppendLine("Ausgang: " + string.Join(", ", e.outq.GroupBy(q => q).Select(g => g.Count() + " " + Daten.ItemName[g.Key])));
		}
		if (e.k == "raketensilo") t.AppendLine($"Raketenteile: {e.inv[Daten.Item["raketenteil"]]} / {Daten.Silo}" + (e.launch != null ? " · Start läuft" : ""));
		if (e.def.Band) t.AppendLine($"{e.it.Count} Teile auf dem Feld");
		if (t.Length == 0) t.AppendLine(e.def.Info);
		inspText.Text = t.ToString().TrimEnd();
		repKnopf.Visible = e.Maschine && sim.Wears(e) && e.hp <= .9;
		ausKnopf.Visible = e.Maschine && e.def.P > 0;
		ausKnopf.Text = e.off ? "Einschalten" : "Ausschalten";
	}

	// ---------- Menü ----------
	PanelContainer MenueBauen(Control wurzel)
	{
		var p = new PanelContainer { Visible = false, MouseFilter = Control.MouseFilterEnum.Stop };
		p.AddThemeStyleboxOverride("panel", Box(TAFEL));
		p.SetAnchorsPreset(Control.LayoutPreset.Center);
		p.GrowHorizontal = Control.GrowDirection.Both; p.GrowVertical = Control.GrowDirection.Both;
		wurzel.AddChild(p);
		var v = new VBoxContainer { CustomMinimumSize = new Vector2(360, 0) }; p.AddChild(v);
		var t = new Label { Text = "Schichtwerk", HorizontalAlignment = HorizontalAlignment.Center }; t.AddThemeFontSizeOverride("font_size", 28); v.AddChild(t);
		v.AddChild(Knopf("Weiterspielen", () => MenueZeigen(false)));
		v.AddChild(Knopf("Speichern", () => { Toast(spiel.Speichern()); MenueZeigen(false); }));
		v.AddChild(Knopf("Laden", () => { Toast(spiel.Laden()); MenueZeigen(false); }));
		v.AddChild(new HSeparator());
		v.AddChild(Knopf("Hauptmenü (Neues Spiel, Plätze)", () => { MenueZeigen(false); spiel.ZumTitel(); }));
		v.AddChild(new HSeparator());
		v.AddChild(Etikett("Grafik", MATT));
		var sch = new HBoxContainer(); v.AddChild(sch);
		sch.AddChild(new Label { Text = "Schatten", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
		foreach (var s in new[] { "hoch", "niedrig", "aus" }) sch.AddChild(Knopf(s, () => { spiel.SchattenStufe = s; spiel.EinstellungenSpeichern(); }));
		var tk = new CheckButton { Text = "Teile auf Bändern aus der Ferne zeigen", ButtonPressed = spiel.TeileFernKloetze, FocusMode = Control.FocusModeEnum.None };
		tk.Toggled += b => { spiel.TeileFernKloetze = b; spiel.EinstellungenSpeichern(); };
		v.AddChild(tk);
		var we = new CheckButton { Text = "Wetter", ButtonPressed = spiel.Atmosphaere.WetterAn, FocusMode = Control.FocusModeEnum.None };
		we.Toggled += b => { spiel.Atmosphaere.WetterAn = b; spiel.EinstellungenSpeichern(); };
		v.AddChild(we);
		var tn = new CheckButton { Text = "Tag und Nacht", ButtonPressed = spiel.TagNacht, FocusMode = Control.FocusModeEnum.None };
		tn.Toggled += b => { spiel.TagNacht = b; spiel.EinstellungenSpeichern(); };
		v.AddChild(tn);
		var vs = new HBoxContainer(); v.AddChild(vs);
		vs.AddChild(new Label { Text = "V-Sync", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
		vs.AddChild(Knopf("an", () => DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Enabled)));
		vs.AddChild(Knopf("aus", () => DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled)));
		v.AddChild(Etikett("Klang", MATT));
		var kl = spiel.Klang;
		v.AddChild(Regler("Gesamt", 0, 1, .05, kl.Gesamt, x => { kl.Gesamt = (float)x; kl.Lautstaerken(); spiel.EinstellungenSpeichern(); }, x => Math.Round(x * 100) + " %"));
		v.AddChild(Regler("Effekte", 0, 1, .05, kl.Effekte, x => { kl.Effekte = (float)x; kl.Lautstaerken(); spiel.EinstellungenSpeichern(); }, x => Math.Round(x * 100) + " %"));
		v.AddChild(Regler("Musik", 0, 1, .05, kl.Musik, x => { kl.Musik = (float)x; kl.Lautstaerken(); spiel.EinstellungenSpeichern(); }, x => Math.Round(x * 100) + " %"));
		v.AddChild(Regler("Werkshalle", 0, 1, .05, kl.Werkshalle, x => { kl.Werkshalle = (float)x; kl.Lautstaerken(); spiel.EinstellungenSpeichern(); }, x => Math.Round(x * 100) + " %"));
		v.AddChild(Etikett("Ich-Perspektive", MATT));
		v.AddChild(Regler("Maus-Empfindlichkeit", .2, 3, .05, spiel.Ich.Empfindlichkeit, x => { spiel.Ich.Empfindlichkeit = (float)x; spiel.EinstellungenSpeichern(); }, x => Math.Round(x * 100) + " %"));
		v.AddChild(Regler("Sichtfeld", 55, 100, 1, spiel.Ich.Sichtfeld, x => { spiel.Ich.Sichtfeld = (float)x; spiel.EinstellungenSpeichern(); }, x => Math.Round(x) + "°"));
		var um = new CheckButton { Text = "Maus umkehren", ButtonPressed = spiel.Ich.Umgekehrt, FocusMode = Control.FocusModeEnum.None };
		um.Toggled += b => { spiel.Ich.Umgekehrt = b; spiel.EinstellungenSpeichern(); };
		v.AddChild(um);
		v.AddChild(Knopf("Vollbild an/aus", () => DisplayServer.WindowSetMode(DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen ? DisplayServer.WindowMode.Windowed : DisplayServer.WindowMode.Fullscreen)));
		v.AddChild(new HSeparator());
		v.AddChild(Knopf("Beenden", () => { spiel.Speichern(); spiel.GetTree().Quit(); }));
		return p;
	}

	static HBoxContainer Regler(string name, double min, double max, double schritt, double wert, Action<double> setzen, Func<double, string> fmt)
	{
		var h = new HBoxContainer();
		h.AddChild(new Label { Text = name, CustomMinimumSize = new Vector2(150, 0) });
		var r = new HSlider { MinValue = min, MaxValue = max, Step = schritt, Value = wert, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, FocusMode = Control.FocusModeEnum.None };
		var l = new Label { Text = fmt(wert), CustomMinimumSize = new Vector2(52, 0) };
		r.ValueChanged += x => { setzen(x); l.Text = fmt(x); };
		h.AddChild(r); h.AddChild(l);
		return h;
	}

	public void MenueZeigen(bool an)
	{
		menue.Visible = an; spiel.Kamera.Gesperrt = an;
		if (spiel.Ich.An) Input.MouseMode = an ? Input.MouseModeEnum.Visible : Input.MouseModeEnum.Captured;
	}
}
