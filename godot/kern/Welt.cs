// Karte: Höhenstufen (Ter), Fundamente (F), Erzfelder (Ore, Pur, Amt, Pid) – übertragen aus src/sim/11-karte.js.
// Gleicher Zufallsgenerator und gleiche Rechenschritte wie die JavaScript-Fassung, damit dieselbe Karte entsteht.
using System;
using System.Collections.Generic;

namespace Schichtwerk;

public sealed class Welt
{
	public const int N = 1024, CX = N / 2, OX = CX - 48;
	public static readonly int[] DX = { 1, 0, -1, 0 }, DY = { 0, 1, 0, -1 };
	public static readonly string[] ORES = { null, "eisenerz", "kupfererz", "stein", "kohle", "quarz", "bauxit", "rohoel", "schwefel", "uranerz" };

	public readonly byte[] Ter = new byte[N * N], F = new byte[N * N], Ore = new byte[N * N], Pur = new byte[N * N];
	public readonly int[] Amt = new int[N * N], Pid = new int[N * N];
	public int[] Amt0 = new int[N * N];
	/// <summary>Erzfelder: Sorte, Mitte x/y, Radius, Reinheit</summary>
	public readonly List<(int t, double x, double y, double r, int pur)> Patches = new();
	public readonly Dictionary<int, long> PT = new();
	public readonly Dictionary<int, int> PC = new();

	/// <summary>Zufall wie rnd(s) in 11-karte.js (32-Bit-Ganzzahlen)</summary>
	public sealed class Zufall
	{
		int s;
		public Zufall(long saat) { s = unchecked((int)saat); }
		public double F()
		{
			unchecked
			{
				uint su = (uint)s;
				s = (int)((uint)((int)(su ^ (su >> 15)) * (s | 1)) + 0x6D2B79F5u);
				su = (uint)s;
				return (su ^ (su >> 14)) / 4294967296.0;
			}
		}
	}

	public int Lv(int x, int y) { if (x < 0 || y < 0 || x >= N || y >= N) return 1; int i = y * N + x; return Math.Max(Ter[i], F[i]); }
	public static float YL(int l) => l - 1;

	static double Hyp(double a, double b) => Math.Sqrt(a * a + b * b);

	public void WeltErz(int seed, double ef)
	{
		Array.Clear(Ore); Array.Clear(Pur); Array.Clear(Amt); Array.Fill(Pid, -1); Patches.Clear(); PC.Clear();
		var R = new Zufall(1007 + seed * 7919L);
		var R0 = new Zufall(7 + seed * 104729L);
		var pat = new List<(int t, double x, double y, double r, int p)> {
			(1, 33 + OX, 47 + OX, 8, 2), (2, 64 + OX, 40 + OX, 7, 2), (3, 47 + OX, 30 + OX, 6, 2), (4, 57 + OX, 65 + OX, 7, 2),
			(1, 74 + OX, 70 + OX, 8, 2), (2, 22 + OX, 72 + OX, 8, 2), (4, 20 + OX, 22 + OX, 7, 2), (3, 76 + OX, 18 + OX, 6, 2), (1, 50 + OX, 84 + OX, 6, 1) };
		bool Frei(double x, double y, double r, double abst) { foreach (var p in pat) if (Hyp(p.x - x, p.y - y) < p.r + r + abst) return false; return true; }
		// add(t, ring, n, r0, r1) mit der Streckung aus dem Original: Ring ×2 / ×4,2, Anzahl ×4, Radius ×1,15 / ×1,25
		void Add(int t, double ra, double rb, int n, double r0, double r1)
		{
			double g0 = ra * 2, g1 = rb * 4.2; r0 *= 1.15; r1 *= 1.25;
			for (int i = 0; i < n * 4; i++)
				for (int tr = 0; tr < 40; tr++)
				{
					double a = R.F() * 6.283, d = g0 + R.F() * (g1 - g0), x = CX + Math.Cos(a) * d, y = CX + Math.Sin(a) * d, r = r0 + R.F() * (r1 - r0);
					if (x < r + 6 || y < r + 6 || x > N - r - 6 || y > N - r - 6) continue;
					if (!Frei(x, y, r, 5)) continue;
					double u = R.F();
					pat.Add((t, x, y, r, d > 250 ? (u < .45 ? 4 : 2) : (u < .25 ? 1 : u < .8 ? 2 : 4)));
					break;
				}
		}
		Add(1, 60, 110, 9, 8, 13); Add(2, 60, 110, 8, 7, 12); Add(4, 60, 110, 6, 7, 11); Add(3, 60, 110, 5, 6, 10); Add(5, 62, 112, 6, 5, 9);
		Add(6, 62, 112, 6, 7, 11); Add(7, 78, 116, 7, 3.5, 5); Add(8, 70, 116, 6, 6, 10); Add(9, 86, 118, 5, 6, 9); Add(6, 80, 116, 3, 8, 11);
		// Riesenfelder am Kartenrand
		void Riesig(int t, int n, double r0, double r1)
		{
			for (int i = 0; i < n; i++)
				for (int tr = 0; tr < 400; tr++)
				{
					double r = (r0 + R.F() * (r1 - r0)) * (tr < 200 ? 1 : .75), a = R.F() * 6.283, d = N / 2.0 - r - 14 - R.F() * (tr < 200 ? 40 : 110);
					double x = CX + Math.Cos(a) * d, y = CX + Math.Sin(a) * d;
					if (x < r + 8 || y < r + 8 || x > N - r - 8 || y > N - r - 8) continue;
					if (!Frei(x, y, r, 12)) continue;
					pat.Add((t, x, y, r, 4)); break;
				}
		}
		Riesig(1, 3, 30, 38); Riesig(2, 3, 28, 34); Riesig(4, 2, 24, 30); Riesig(6, 2, 26, 32); Riesig(3, 2, 20, 26);
		Riesig(5, 2, 18, 22); Riesig(8, 2, 20, 24); Riesig(9, 1, 18, 22); Riesig(7, 4, 16, 20);
		foreach (var p in pat)
		{
			Patches.Add(p);
			int id = Patches.Count - 1;
			var a = new double[5];
			for (int k = 0; k < 5; k++) a[k] = R0.F() * 6.28;
			double menge = p.p == 1 ? 420 : p.p == 2 ? 850 : 1700;
			for (int y = Math.Max(0, (int)Math.Floor(p.y - p.r * 1.3)); y < Math.Min(N, p.y + p.r * 1.3); y++)
				for (int x = Math.Max(0, (int)Math.Floor(p.x - p.r * 1.3)); x < Math.Min(N, p.x + p.r * 1.3); x++)
				{
					double d = Hyp(x + .5 - p.x, y + .5 - p.y), th = Math.Atan2(y - p.y, x - p.x);
					if (d < p.r * (.8 + .13 * Math.Sin(th * 2 + a[0]) + .09 * Math.Sin(th * 3 + a[1])))
					{
						int i = y * N + x;
						Ore[i] = (byte)p.t; Pur[i] = (byte)p.p; Pid[i] = id;
						Amt[i] = p.t == 7 ? 1 : (int)JsRound(menge * (1.5 - .9 * d / p.r) * (1 + Hyp(x - CX, y - CX) / 300) * ef * .25);
						PC[id] = PC.GetValueOrDefault(id) + 1;
					}
				}
		}
		Amt0 = (int[])Amt.Clone();
		PatchTotals();
	}

	/// <summary>Math.round aus JavaScript: x,5 rundet immer nach oben</summary>
	public static double JsRound(double v) => Math.Floor(v + 0.5);

	public void PatchTotals()
	{
		PT.Clear();
		for (int i = 0; i < Amt.Length; i++) if (Pid[i] >= 0 && Ore[i] != 7) PT[Pid[i]] = PT.GetValueOrDefault(Pid[i]) + Amt[i];
	}

	public void GenTer(int seed, IEnumerable<int> carve = null)
	{
		var R = new Zufall(4242 + seed * 31337L);
		var L = new List<(int c, double[] g)>();
		foreach (int c in new[] { 44, 92 }) { var g = new double[(c + 1) * (c + 1)]; for (int i = 0; i < g.Length; i++) g[i] = R.F(); L.Add((c, g)); }
		for (int y = 0; y < N; y++)
			for (int x = 0; x < N; x++)
			{
				double s = 0, w = 1, tw = 0;
				foreach (var (c, g) in L)
				{
					double fx = (double)x / N * c, fy = (double)y / N * c;
					int i = Math.Min((int)Math.Floor(fx), c - 1), j = Math.Min((int)Math.Floor(fy), c - 1), c1 = c + 1;
					double u = fx - i, v = fy - j, aa = u * u * (3 - 2 * u), bb = v * v * (3 - 2 * v);
					s += w * ((g[j * c1 + i] * (1 - aa) + g[j * c1 + i + 1] * aa) * (1 - bb) + (g[(j + 1) * c1 + i] * (1 - aa) + g[(j + 1) * c1 + i + 1] * aa) * bb);
					tw += w; w *= .5;
				}
				double n = s / tw, d = Hyp(x - CX, y - CX);
				int e = Math.Min(Math.Min(x, y), Math.Min(N - 1 - x, N - 1 - y));
				int l = n < .385 ? 0 : n > .615 ? 2 : 1;
				double q = Math.Min(Math.Max(0, d - 27), Math.Max(0, e - 1)) / 2.1;
				l = Math.Max((int)Math.Ceiling(1 - q), Math.Min(l, (int)Math.Floor(1 + q)));
				Ter[y * N + x] = (byte)l;
			}
		foreach (var p in Patches)
		{
			double r = p.r + 3;
			int l = Math.Max(1, (int)Ter[(int)Math.Floor(p.y) * N + (int)Math.Floor(p.x)]);
			for (int y = Math.Max(0, (int)Math.Floor(p.y - r)); y < Math.Min(N, p.y + r); y++)
				for (int x = Math.Max(0, (int)Math.Floor(p.x - r)); x < Math.Min(N, p.x + r); x++)
					if (Hyp(x - p.x, y - p.y) < r) Ter[y * N + x] = (byte)l;
		}
		Span<byte> m = stackalloc byte[4];
		for (int pass = 0; pass < 5; pass++)
			for (int y = 1; y < N - 1; y++)
				for (int x = 1; x < N - 1; x++)
				{
					int i = y * N + x; byte t = Ter[i];
					m[0] = Ter[i + 1]; m[1] = Ter[i - 1]; m[2] = Ter[i + N]; m[3] = Ter[i - N];
					int eq = (m[0] == t ? 1 : 0) + (m[1] == t ? 1 : 0) + (m[2] == t ? 1 : 0) + (m[3] == t ? 1 : 0);
					if (eq < 2) { m.Sort(); Ter[i] = m[1]; }
				}
		for (int pass = 0; pass < 40; pass++)
		{
			bool ch = false;
			for (int y = 0; y < N; y++)
				for (int x = 0; x < N; x++)
				{
					int i = y * N + x;
					for (int k = 0; k < 4; k++)
					{
						int q = x + DX[k], r = y + DY[k];
						if (q < 0 || r < 0 || q >= N || r >= N) continue;
						int o = Ter[r * N + q];
						if (Ter[i] > o + 1) { Ter[i] = (byte)(o + 1); ch = true; }
					}
				}
			if (!ch) break;
		}
		for (int i = 0; i < Ter.Length; i++) if (Ore[i] != 0 && Ter[i] == 0) Ter[i] = 1;
		if (carve != null) foreach (int i in carve) Ter[i] = 1;
	}
}
