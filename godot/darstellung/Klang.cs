// Klang: alle Geräusche werden beim Start erzeugt (keine Audiodateien), wie die Synthese der JavaScript-Fassung.
// Einzelgeräusche (Bau, Abriss, Klick, Meilenstein, Kasse, Pfiff …), Maschinengeräusche räumlich an den nächsten Maschinen,
// Schritte zu Fuß und eine ruhige Musikschleife. Lautstärken: Gesamt, Effekte, Musik, Werkshalle.
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Schichtwerk;

public partial class Klang : Node3D
{
	const int RATE = 22050;
	readonly Dictionary<string, AudioStreamWav> toene = new();
	readonly Dictionary<string, double> zuletzt = new();
	readonly List<AudioStreamPlayer> spieler = new();
	readonly List<AudioStreamPlayer3D> maschinen = new();
	AudioStreamPlayer musik;
	AudioStreamWav brummen, schritt;
	public float Gesamt = .8f, Effekte = .8f, Musik = .5f, Werkshalle = .5f;
	readonly Random R = new(5);
	Spiel spiel;
	double schrittT;

	static AudioStreamWav Wav(float[] s, bool schleife = false)
	{
		var b = new byte[s.Length * 2];
		for (int i = 0; i < s.Length; i++) { short v = (short)Math.Clamp(s[i] * 32000, -32767, 32767); b[i * 2] = (byte)(v & 0xff); b[i * 2 + 1] = (byte)(v >> 8); }
		var w = new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = RATE, Stereo = false, Data = b };
		if (schleife) { w.LoopMode = AudioStreamWav.LoopModeEnum.Forward; w.LoopBegin = 0; w.LoopEnd = s.Length; }
		return w;
	}

	float[] Puffer(double sek) => new float[(int)(sek * RATE)];
	float Rausch() => (float)(R.NextDouble() * 2 - 1);

	public void Starte(Spiel s)
	{
		spiel = s;
		// Klick: kurzer heller Ton
		var k = Puffer(.04); for (int i = 0; i < k.Length; i++) { float t = i / (float)RATE; k[i] = MathF.Sin(t * 2200 * Mathf.Tau) * MathF.Exp(-t * 90) * .5f; }
		toene["klick"] = Wav(k);
		// Bau: dumpfer Schlag mit Staub
		var bau = Puffer(.35); for (int i = 0; i < bau.Length; i++) { float t = i / (float)RATE; bau[i] = (MathF.Sin(t * Mathf.Tau * (95 - 40 * t)) * MathF.Exp(-t * 14) * .8f + Rausch() * MathF.Exp(-t * 25) * .25f); }
		toene["bau"] = Wav(bau);
		// Abriss: Rauschen, das tiefer wird
		var ab = Puffer(.3); float tief = 0; for (int i = 0; i < ab.Length; i++) { float t = i / (float)RATE, a = .02f + t * .25f; tief += (Rausch() - tief) * MathF.Max(.02f, .35f - t); ab[i] = tief * MathF.Exp(-t * 9) * 1.4f; }
		toene["abriss"] = Wav(ab);
		// Meilenstein: aufsteigender Dur-Akkord
		var ms = Puffer(1.4); float[] fr = { 523.25f, 659.25f, 783.99f, 1046.5f };
		for (int i = 0; i < ms.Length; i++) { float t = i / (float)RATE; float v = 0; for (int n = 0; n < 4; n++) { float tn = t - n * .11f; if (tn > 0) v += MathF.Sin(tn * fr[n] * Mathf.Tau) * MathF.Exp(-tn * 2.4f) * .22f; } ms[i] = v; }
		toene["meilenstein"] = Wav(ms);
		// Kasse: zwei Glöckchen
		var ka = Puffer(.5); for (int i = 0; i < ka.Length; i++) { float t = i / (float)RATE; ka[i] = (MathF.Sin(t * 1760 * Mathf.Tau) * MathF.Exp(-t * 9) + (t > .09f ? MathF.Sin((t - .09f) * 2349 * Mathf.Tau) * MathF.Exp(-(t - .09f) * 9) : 0)) * .25f; }
		toene["kasse"] = Wav(ka);
		// Fehler: kurzes tiefes Brummen
		var fe = Puffer(.22); for (int i = 0; i < fe.Length; i++) { float t = i / (float)RATE; fe[i] = MathF.Sign(MathF.Sin(t * 140 * Mathf.Tau)) * .18f * MathF.Exp(-t * 8); }
		toene["fehler"] = Wav(fe);
		// Zugpfiff
		var pf = Puffer(.8); for (int i = 0; i < pf.Length; i++) { float t = i / (float)RATE, vib = 1 + .01f * MathF.Sin(t * 30); float hk = MathF.Min(1, t * 20) * MathF.Min(1, (.8f - t) * 8); pf[i] = (MathF.Sin(t * 520 * vib * Mathf.Tau) + MathF.Sin(t * 690 * vib * Mathf.Tau) * .7f + Rausch() * .15f) * hk * .2f; }
		toene["pfiff"] = Wav(pf);
		// Rakete: langes Grollen
		var ra = Puffer(4); float lp = 0; for (int i = 0; i < ra.Length; i++) { float t = i / (float)RATE; lp += (Rausch() - lp) * .04f; ra[i] = lp * 2.2f * MathF.Min(1, t * 2) * MathF.Min(1, (4 - t) * .8f); }
		toene["rakete"] = Wav(ra);
		toene["donner"] = toene["rakete"];
		// Schritt: kurzes gedämpftes Knirschen
		var sc = Puffer(.09); float sl = 0; for (int i = 0; i < sc.Length; i++) { float t = i / (float)RATE; sl += (Rausch() - sl) * .3f; sc[i] = sl * MathF.Exp(-t * 45) * .9f; }
		schritt = Wav(sc);
		// Maschinengeräusch (Schleife): Netzbrummen, Lager-Rauschen, leichtes Klopfen
		var br = Puffer(2); float bl = 0;
		for (int i = 0; i < br.Length; i++) { float t = i / (float)RATE; bl += (Rausch() - bl) * .08f; br[i] = MathF.Sin(t * 100 * Mathf.Tau) * .22f + MathF.Sin(t * 50 * Mathf.Tau) * .18f + bl * .5f + (MathF.Sin(t * Mathf.Tau * 4) > .97f ? Rausch() * .3f : 0); }
		brummen = Wav(br, true);
		for (int i = 0; i < 6; i++) { var p = new AudioStreamPlayer3D { Stream = brummen, UnitSize = 4, MaxDistance = 40, Autoplay = false }; AddChild(p); maschinen.Add(p); }
		for (int i = 0; i < 8; i++) { var p = new AudioStreamPlayer(); AddChild(p); spieler.Add(p); }
		musik = new AudioStreamPlayer { Stream = Musikschleife() }; AddChild(musik); musik.Play();
		Lautstaerken();
	}

	/// <summary>Ruhige Musik: weiche Flächen über vier Akkorde, 32 Sekunden Schleife</summary>
	AudioStreamWav Musikschleife()
	{
		float[][] ak = { new[] { 220f, 261.63f, 329.63f }, new[] { 174.61f, 220f, 261.63f }, new[] { 196f, 246.94f, 293.66f }, new[] { 164.81f, 207.65f, 246.94f } };
		var m = Puffer(32);
		for (int i = 0; i < m.Length; i++)
		{
			float t = i / (float)RATE; int bar = (int)(t / 8) % 4; float tb = t % 8;
			float hk = MathF.Min(1, tb / 1.6f) * MathF.Min(1, (8 - tb) / 1.6f), v = 0;
			foreach (var f in ak[bar]) v += MathF.Sin(t * f * Mathf.Tau) * .5f + MathF.Sin(t * f * 2.003f * Mathf.Tau) * .12f;
			// leise Glocke auf jedem zweiten Schlag
			float tg = t % 2; v += MathF.Sin(t * ak[bar][2] * 2 * Mathf.Tau) * MathF.Exp(-tg * 3) * .25f;
			m[i] = v * hk * .09f;
		}
		return Wav(m, true);
	}

	public void Lautstaerken()
	{
		float Db(float v) => v <= .001f ? -80 : Mathf.LinearToDb(v);
		foreach (var p in spieler) p.VolumeDb = Db(Gesamt * Effekte);
		musik.VolumeDb = Db(Gesamt * Musik * .55f);
		foreach (var p in maschinen) p.VolumeDb = Db(Gesamt * Werkshalle) - 6;
	}

	public void Spiele(string name, float tonhoehe = 1)
	{
		if (!toene.TryGetValue(name, out var t)) return;
		double jetzt = Time.GetTicksMsec() / 1000.0;
		if (jetzt - zuletzt.GetValueOrDefault(name) < .04) return;
		zuletzt[name] = jetzt;
		var p = spieler.FirstOrDefault(q => !q.Playing) ?? spieler[0];
		p.Stream = t; p.PitchScale = tonhoehe; p.Play();
	}

	double suchT;
	public override void _Process(double delta)
	{
		var sim = spiel.Sim; if (sim == null) return;
		// Maschinengeräusche an den nächsten laufenden Maschinen
		suchT += delta;
		if (suchT > .5)
		{
			suchT = 0;
			var hoerer = spiel.Ich.An ? new Vector3(spiel.Ich.X, 0, spiel.Ich.Z) : spiel.Kamera.Ziel;
			float weit = spiel.Ich.An ? 40 : Math.Min(80, spiel.Kamera.Abstand);
			var naechste = sim.machines.Where(e => e.st == "ok" && Math.Abs(e.x - hoerer.X) < weit && Math.Abs(e.y - hoerer.Z) < weit)
				.OrderBy(e => (e.x - hoerer.X) * (e.x - hoerer.X) + (e.y - hoerer.Z) * (e.y - hoerer.Z)).Take(maschinen.Count).ToList();
			for (int i = 0; i < maschinen.Count; i++)
			{
				var p = maschinen[i];
				if (i < naechste.Count)
				{
					var e = naechste[i];
					p.Position = new Vector3(e.x + e.def.S / 2f, Welt.YL(e.z) + 1, e.y + e.def.S / 2f);
					p.PitchScale = .8f + (e.id % 7) * .06f;
					if (!p.Playing) p.Play((float)(R.NextDouble() * 1.8));
				}
				else if (p.Playing) p.Stop();
			}
		}
		// Schritte zu Fuß
		if (spiel.Ich.An)
		{
			bool geht = Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.D);
			schrittT += delta * (Input.IsKeyPressed(Key.Shift) ? 2.4 : 1.6);
			if (geht && schrittT > 1) { schrittT = 0; var p = spieler.FirstOrDefault(q => !q.Playing); if (p != null) { p.Stream = schritt; p.PitchScale = .85f + (float)R.NextDouble() * .3f; p.Play(); } }
		}
	}
}
