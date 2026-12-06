// Spieldaten (Bauwerke, Materialien, Rezepte, Meilensteine …), erzeugt von scripts/godot-daten.js aus der JavaScript-Simulation.
// Materialien bekommen intern Nummern (Daten.Item[name]); Namen gibt es nur für Spielstand und Oberfläche.
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Schichtwerk;

public sealed class Bauwerk
{
	public string Id, Name, Info, As, Fuel;
	public int S = 1;
	public double V, P, T, Gen, Burn, Sp = 1;
	public (int item, int n)[] Kosten = System.Array.Empty<(int, int)>();
	public bool Band => Id == "band" || Id == "schnellband" || Id == "expressband" || Id == "leitung";
}

public sealed class Rezept
{
	public string Id, B;
	public (int item, int n)[] In;
	public int Out, OutN;
	public double T;
	public int InMenge(int item) { foreach (var q in In) if (q.item == item) return q.n; return 0; }
}

public sealed class Meilenstein
{
	public string Name, Hint;
	public (int item, int n)[] Need;
	public string[] Neu;
}

public static class Daten
{
	public static readonly Dictionary<string, Bauwerk> K = new();
	public static readonly Dictionary<string, int> Item = new();
	public static string[] ItemId, ItemName, ItemForm;
	public static uint[] ItemFarbe;
	public static bool[] Fluessig;
	public static readonly Dictionary<string, Rezept> Rez = new();
	public static Meilenstein[] MS;
	public static string[] Tools;
	public static (int item, int n)[] StartLager;
	public static double[] Val;
	public static (double sp, double life, double sc, double pw)[] Tier;
	public static (int item, int n)[][] TierKosten;
	public static double[] TierCr;
	public static readonly Dictionary<string, double> Scr = new();
	public static HashSet<string> NoWear;
	public static readonly Dictionary<string, string> Fx = new();
	public static int Silo;
	public static double Life, Gap;
	public static double ArbLohn, ArbPreis;
	public static int ArbMax;
	public static HashSet<string> RezeptBauwerke;

	static bool geladen;

	public static void Laden(string json)
	{
		if (geladen) return;
		geladen = true;
		var d = JsonDocument.Parse(json).RootElement;
		// Materialien
		var items = d.GetProperty("ITEMS").EnumerateObject().ToList();
		ItemId = items.Select(p => p.Name).ToArray();
		ItemName = items.Select(p => p.Value[0].GetString()).ToArray();
		ItemFarbe = items.Select(p => (uint)p.Value[1].GetInt64()).ToArray();
		ItemForm = items.Select(p => p.Value[2].GetString()).ToArray();
		for (int i = 0; i < ItemId.Length; i++) Item[ItemId[i]] = i;
		var fl = new HashSet<string> { "rohoel", "schmierstoff", "treibstoff", "schwefelsaeure" };
		Fluessig = ItemId.Select(fl.Contains).ToArray();
		(int, int)[] Menge(JsonElement o) => o.EnumerateObject().Select(p => (Item[p.Name], (int)p.Value.GetDouble())).ToArray();
		// Bauwerke
		foreach (var p in d.GetProperty("K").EnumerateObject())
		{
			var v = p.Value;
			double Zahl(string n, double std = 0) => v.TryGetProperty(n, out var x) && x.ValueKind == JsonValueKind.Number ? x.GetDouble() : std;
			string Text(string n) => v.TryGetProperty(n, out var x) && x.ValueKind == JsonValueKind.String ? x.GetString() : null;
			K[p.Name] = new Bauwerk
			{
				Id = p.Name, Name = Text("n"), Info = Text("info"), As = Text("as"), Fuel = Text("fuel"), S = (int)Zahl("s", 1),
				V = Zahl("v"), P = Zahl("p"), T = Zahl("t"), Gen = Zahl("gen"), Burn = Zahl("burn"), Sp = Zahl("sp", 1),
				Kosten = v.TryGetProperty("c", out var c) ? Menge(c) : System.Array.Empty<(int, int)>(),
			};
		}
		// Straße kommt in der JavaScript-Fassung erst mit dem Werksgelände (render/50-werksgelaende.js) dazu
		if (!K.ContainsKey("strasse")) K["strasse"] = new Bauwerk { Id = "strasse", Name = "Straße", S = 1, Kosten = new[] { (Item["stein"], 1) }, Info = "Schneller Weg für Mitarbeiter." };
		// Rezepte
		foreach (var p in d.GetProperty("REZ").EnumerateObject())
		{
			var v = p.Value;
			var o = v.GetProperty("out");
			Rez[p.Name] = new Rezept { Id = p.Name, B = v.GetProperty("b").GetString(), In = Menge(v.GetProperty("in")), Out = Item[o[0].GetString()], OutN = o[1].GetInt32(), T = v.GetProperty("t").GetDouble() };
		}
		RezeptBauwerke = Rez.Values.Select(r => r.B).ToHashSet();
		MS = d.GetProperty("MS").EnumerateArray().Select(m => new Meilenstein
		{
			Name = m.GetProperty("n").GetString(), Hint = m.GetProperty("hint").GetString(), Need = Menge(m.GetProperty("need")),
			Neu = m.GetProperty("un").EnumerateArray().Select(x => x.GetString()).ToArray(),
		}).ToArray();
		Tools = d.GetProperty("TOOLS").EnumerateArray().Select(x => x.GetString()).ToArray();
		StartLager = Menge(d.GetProperty("START_STOCK"));
		Val = new double[ItemId.Length];
		foreach (var p in d.GetProperty("VAL").EnumerateObject()) if (Item.TryGetValue(p.Name, out int i)) Val[i] = p.Value.GetDouble();
		Tier = d.GetProperty("TIER").EnumerateArray().Select(t => (t.GetProperty("sp").GetDouble(), t.GetProperty("life").GetDouble(), t.GetProperty("sc").GetDouble(), t.GetProperty("pw").GetDouble())).ToArray();
		TierKosten = d.GetProperty("TIERCOST").EnumerateArray().Select(t => t.ValueKind == JsonValueKind.Object ? Menge(t) : null).ToArray();
		TierCr = d.GetProperty("TIERCR").EnumerateArray().Select(t => t.GetDouble()).ToArray();
		foreach (var p in d.GetProperty("SCR").EnumerateObject()) Scr[p.Name] = p.Value.GetDouble();
		NoWear = d.GetProperty("NOWEAR").EnumerateArray().Select(x => x.GetString()).ToHashSet();
		foreach (var p in d.GetProperty("FX").EnumerateObject()) Fx[p.Name] = p.Value.GetString();
		Silo = d.GetProperty("SILO").GetInt32();
		Life = d.GetProperty("LIFE").GetDouble();
		Gap = d.GetProperty("GAP").GetDouble();
		var arb = d.GetProperty("ARB");
		ArbLohn = arb.GetProperty("lohn").GetDouble(); ArbPreis = arb.GetProperty("preis").GetDouble(); ArbMax = arb.GetProperty("max").GetInt32();
	}

	/// <summary>Grundtyp für Rezepte: Elektroofen arbeitet wie ein Ofen, Montagewerk wie ein Fertiger</summary>
	public static string Basis(string k) => K[k].As ?? k;
	public static int MsIndex(string name) { for (int i = 0; i < MS.Length; i++) if (MS[i].Name == name) return i; return -1; }
}
