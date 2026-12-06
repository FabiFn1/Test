// Technik (Taste T): Meilensteine mit Freischaltungen und alle Rezepte je Maschine – wie der Technikbaum der JavaScript-Fassung.
using System;
using System.Linq;
using Godot;

namespace Schichtwerk;

public partial class Technik : PanelContainer
{
	Spiel spiel;
	Sim sim => spiel.Sim;
	VBoxContainer inhalt;
	string tab = "ms";
	static readonly Color MATT = new(.62f, .67f, .7f), OK = new(.35f, .78f, .45f), SIGNAL = new(.94f, .71f, .16f);

	public void Starte(Spiel s, StyleBox box)
	{
		spiel = s;
		Visible = false; MouseFilter = MouseFilterEnum.Stop;
		AddThemeStyleboxOverride("panel", box);
		SetAnchorsPreset(LayoutPreset.Center); GrowHorizontal = GrowDirection.Both; GrowVertical = GrowDirection.Both;
		CustomMinimumSize = new Vector2(860, 560);
		var v = new VBoxContainer(); AddChild(v);
		var kopf = new HBoxContainer(); v.AddChild(kopf);
		var t = new Label { Text = "Technik", SizeFlagsHorizontal = SizeFlags.ExpandFill }; t.AddThemeFontSizeOverride("font_size", 22); kopf.AddChild(t);
		foreach (var (id, name) in new[] { ("ms", "Meilensteine"), ("rez", "Rezepte"), ("bau", "Bauwerke") })
		{
			var b = new Button { Text = name, FocusMode = FocusModeEnum.None }; b.Pressed += () => { tab = id; Zeichnen(); }; kopf.AddChild(b);
		}
		var zu = new Button { Text = "×", FocusMode = FocusModeEnum.None }; zu.Pressed += () => Zeigen(false); kopf.AddChild(zu);
		var sc = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 500) }; v.AddChild(sc);
		inhalt = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; sc.AddChild(inhalt);
	}

	public void Zeigen(bool an)
	{
		Visible = an; spiel.Kamera.Gesperrt = an;
		if (spiel.Ich.An) Input.MouseMode = an ? Input.MouseModeEnum.Visible : Input.MouseModeEnum.Captured;
		if (an) { Zeichnen(); spiel.Oberflaeche.Einweisung.TechnikGesehen = true; }
	}

	Label Zeile(string s, Color? c = null, int groesse = 0)
	{
		var l = new Label { Text = s, AutowrapMode = TextServer.AutowrapMode.WordSmart };
		if (c != null) l.Modulate = c.Value;
		if (groesse > 0) l.AddThemeFontSizeOverride("font_size", groesse);
		inhalt.AddChild(l); return l;
	}

	void Zeichnen()
	{
		foreach (var c in inhalt.GetChildren()) c.QueueFree();
		if (tab == "ms")
		{
			for (int i = 0; i < Daten.MS.Length; i++)
			{
				var m = Daten.MS[i];
				bool fertig = i < sim.G.ms, jetzt = i == sim.G.ms;
				Zeile($"{(fertig ? "✓" : jetzt ? "▶" : "·")}  {i + 1}. {m.Name}", fertig ? OK : jetzt ? SIGNAL : null, 17);
				Zeile("     Liefern: " + string.Join(", ", m.Need.Select(q => $"{sim.Need(i, q.item):N0} {Daten.ItemName[q.item]}")), MATT);
				if (m.Neu.Length > 0) Zeile("     Schaltet frei: " + string.Join(", ", m.Neu.Select(k => Daten.K[k].Name)) + (Daten.Fx.TryGetValue(m.Name, out var fx) ? " · " + fx : ""), MATT);
				else if (Daten.Fx.TryGetValue(m.Name, out var fx2)) Zeile("     Schaltet frei: " + fx2, MATT);
			}
		}
		else if (tab == "rez")
		{
			foreach (var g in Daten.Rez.Values.GroupBy(r => r.B))
			{
				Zeile(Daten.K[g.Key].Name + (Daten.K.Values.Any(k => k.As == g.Key) ? " (auch " + string.Join(", ", Daten.K.Values.Where(k => k.As == g.Key).Select(k => k.Name)) + ")" : ""), SIGNAL, 17);
				foreach (var r in g)
					Zeile($"     {r.OutN} {Daten.ItemName[r.Out]}  ←  {string.Join(" + ", r.In.Select(q => q.n + " " + Daten.ItemName[q.item]))}  ·  {r.T} s", sim.G.total[r.Out] > 0 ? OK : null);
			}
		}
		else
		{
			var frei = sim.Avail().ToHashSet();
			foreach (var k in Daten.Tools)
			{
				var d = Daten.K[k];
				Zeile($"{d.Name}  ·  {sim.KostenText(k)}" + (d.P > 0 ? $"  ·  {d.P} MW" : d.Gen > 0 ? $"  ·  liefert {d.Gen} MW" : "") + (frei.Contains(k) ? "" : "  ·  noch gesperrt"), frei.Contains(k) ? null : MATT, 16);
				Zeile("     " + d.Info, MATT);
			}
		}
	}
}
