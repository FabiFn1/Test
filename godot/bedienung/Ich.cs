// Ich-Perspektive: das Werk zu Fuß spielen. Das ist die Hauptansicht; P schaltet zur Draufsicht und zurück.
// Maus: umsehen (Zeiger gefangen) · W A S D: laufen · Umschalt: rennen · Leertaste: springen · Alt: Mauszeiger frei für Fenster.
// Gebaut und ausgewählt wird mit dem Fadenkreuz (siehe Bedienung). Maßstab: ein Feld ≈ 2 m, Augenhöhe 1,7 m.
using System;
using Godot;
using static Schichtwerk.Welt;

namespace Schichtwerk;

public partial class Ich : Node3D
{
	public Camera3D Cam;
	Spiel spiel;
	Sim sim => spiel.Sim;
	public bool An;
	public float X, Z, Y, YS, Vy, Gieren, Neigen;
	bool amBoden = true;
	public const float AUGE = .82f, R = .2f;
	public float Empfindlichkeit = 1, Sichtfeld = 75;
	public bool Umgekehrt;

	public void Starte(Spiel s)
	{
		spiel = s;
		ProcessPriority = -200; // vor dem Spiel: Teile werden mit der Blickrichtung dieses Bildes ausgewählt
		Cam = new Camera3D { Fov = Sichtfeld, Near = .04f, Far = 1600 };
		AddChild(Cam);
	}

	public bool Gefangen => Input.MouseMode == Input.MouseModeEnum.Captured;

	public void Einschalten(Vector3? ort = null)
	{
		var p = ort ?? spiel.Kamera.Ziel;
		float x = p.X, z = p.Z;
		// Nächstes freies Feld suchen
		for (int r = 0; r < 30 && !Begehbar(x, z); r++)
			for (int a = 0; a < 16; a++) { float q = a / 16f * Mathf.Tau, nx = p.X + MathF.Cos(q) * r, nz = p.Z + MathF.Sin(q) * r; if (Begehbar(nx, nz)) { x = nx; z = nz; goto gefunden; } }
		gefunden:
		X = x; Z = z; Y = YS = Boden(x, z); Vy = 0;
		if (ort == null) Gieren = spiel.Kamera.Gieren + Mathf.Pi;
		An = true; Cam.Current = true; Cam.Fov = Sichtfeld;
		Input.MouseMode = Input.MouseModeEnum.Captured;
	}

	public void Ausschalten()
	{
		An = false; spiel.Kamera.Current = true;
		spiel.Kamera.Setze(new Vector3(X, 0, Z), Math.Max(30, spiel.Kamera.Abstand)); spiel.Kamera.GierenSoll = spiel.Kamera.Gieren = Gieren - Mathf.Pi;
		Input.MouseMode = Input.MouseModeEnum.Visible;
	}

	public bool Begehbar(float x, float z)
	{
		int tx = (int)MathF.Floor(x), tz = (int)MathF.Floor(z);
		if (tx < 1 || tz < 1 || tx >= N - 1 || tz >= N - 1 || sim.W.Lv(tx, tz) < 1) return false;
		var e = sim.At(tx, tz);
		return e == null || Sim.IsBelt(e) || e.k is "strasse" or "gleis";
	}

	float Boden(float x, float z) => YL(sim.W.Lv((int)MathF.Floor(x), (int)MathF.Floor(z)));

	public override void _UnhandledInput(InputEvent ev)
	{
		if (!An) return;
		if (ev is InputEventMouseMotion mm && Gefangen)
		{
			// Einzelne riesige Sprünge verwerfen (kommt bei manchen Mäusen und Fensterwechseln vor)
			if (Math.Abs(mm.Relative.X) > 300 || Math.Abs(mm.Relative.Y) > 300) return;
			float e = .0021f * Empfindlichkeit;
			Gieren -= mm.Relative.X * e;
			Neigen = Math.Clamp(Neigen - mm.Relative.Y * e * (Umgekehrt ? -1 : 1), -1.5f, 1.5f);
		}
		else if (ev is InputEventKey k && k.Pressed && !k.Echo)
		{
			if (k.Keycode == Key.Alt) { Input.MouseMode = Gefangen ? Input.MouseModeEnum.Visible : Input.MouseModeEnum.Captured; GetViewport().SetInputAsHandled(); }
			else if (k.Keycode == Key.Space && amBoden) { Vy = 2.9f; amBoden = false; GetViewport().SetInputAsHandled(); }
		}
		// Klick ins Bild fängt den Zeiger wieder – nicht, solange ein Fenster (Maschine, Menü, Leitwarte, Technik) offen ist
		else if (ev is InputEventMouseButton mb && mb.Pressed && !Gefangen && mb.ButtonIndex == MouseButton.Left && !spiel.Kamera.Gesperrt && spiel.Bedienung.Auswahl == null)
		{
			Input.MouseMode = Input.MouseModeEnum.Captured; GetViewport().SetInputAsHandled();
		}
	}

	public override void _Process(double delta)
	{
		if (!An || sim == null) return;
		float dt = (float)Math.Min(delta, .1);
		float f = 0, s = 0;
		if (!spiel.Kamera.Gesperrt)
		{
			if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) f += 1;
			if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) f -= 1;
			if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) s -= 1;
			if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) s += 1;
		}
		bool renn = Input.IsKeyPressed(Key.Shift);
		float v = (renn ? 4.2f : 1.7f) * dt, l = MathF.Max(1, MathF.Sqrt(f * f + s * s)), sy = MathF.Sin(Gieren), cy = MathF.Cos(Gieren);
		float dx = (-sy * f + cy * s) / l * v, dz = (-cy * f - sy * s) / l * v;
		bool Frei(float x, float z) => Begehbar(x + R, z + R) && Begehbar(x - R, z + R) && Begehbar(x + R, z - R) && Begehbar(x - R, z - R);
		// Achsen getrennt: an Wänden entlanggleiten statt hängen zu bleiben
		if (dx != 0 && Frei(X + dx, Z)) X += dx;
		if (dz != 0 && Frei(X, Z + dz)) Z += dz;
		float b = Boden(X, Z);
		Vy -= 9 * dt; Y += Vy * dt;
		if (Y <= b) { Y = b; Vy = 0; amBoden = true; } else if (Y - b > .03f) amBoden = false;
		// Augenhöhe gleitet über Stufen (Fundamentkanten), statt zu springen
		YS += (Y - YS) * Math.Min(1, dt * (amBoden ? 14 : 60));
		if (Math.Abs(Y - YS) > 1.5f) YS = Y;
		float wipp = amBoden && (f != 0 || s != 0) ? MathF.Sin((float)Time.GetTicksMsec() / (renn ? 70f : 110f)) * .008f : 0;
		Cam.Position = new Vector3(X, YS + AUGE + wipp, Z);
		Cam.Rotation = new Vector3(Neigen, Gieren, 0);
		if (Cam.Fov != Sichtfeld) Cam.Fov = Sichtfeld;
	}
}
