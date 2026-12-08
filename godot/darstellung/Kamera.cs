// Kamera wie im Spiel: Blick schräg von oben auf einen Zielpunkt.
// W A S D / Pfeile verschieben, Mausrad zoomt, mittlere Maustaste dreht und neigt, rechte Maustaste verschiebt, Q/E drehen um 45°.
using System;
using Godot;

namespace Schichtwerk;

public partial class Kamera : Camera3D
{
	public Vector3 Ziel, ZielSoll;
	public float Gieren = .55f, GierenSoll = .55f, Neigung = .92f, Abstand = 44, AbstandSoll = 44;
	public Func<int, int, int> Hoehe; // Ebene unter dem Zielpunkt
	bool drehen, schieben;
	public bool Gesperrt; // z. B. während ein Textfeld bedient wird

	// Läuft vor dem Spiel (-100), damit die Teile auf den Bändern mit der Blickrichtung dieses Bildes ausgewählt werden
	public override void _Ready() { Fov = 36; Near = .5f; Far = 2400; ProcessPriority = -200; }

	public void Setze(Vector3 p, float d) { Ziel = ZielSoll = p; Abstand = AbstandSoll = d; }

	public override void _UnhandledInput(InputEvent ev)
	{
		if (!Current) return;
		if (ev is InputEventMouseButton mb)
		{
			if (mb.ButtonIndex == MouseButton.WheelUp && mb.Pressed) AbstandSoll = Math.Clamp(AbstandSoll / 1.15f, 8, 560);
			else if (mb.ButtonIndex == MouseButton.WheelDown && mb.Pressed) AbstandSoll = Math.Clamp(AbstandSoll * 1.15f, 8, 560);
			else if (mb.ButtonIndex == MouseButton.Middle) drehen = mb.Pressed;
			else if (mb.ButtonIndex == MouseButton.Right) schieben = mb.Pressed;
		}
		else if (ev is InputEventMouseMotion mm)
		{
			if (drehen) { GierenSoll -= mm.Relative.X * .005f; Neigung = Math.Clamp(Neigung + mm.Relative.Y * .004f, .45f, 1.4f); }
			else if (schieben)
			{
				float s = Abstand * .00125f, c = MathF.Cos(Gieren), n = MathF.Sin(Gieren);
				ZielSoll.X -= (mm.Relative.X * c + mm.Relative.Y * n) * s;
				ZielSoll.Z -= (-mm.Relative.X * n + mm.Relative.Y * c) * s;
			}
		}
		else if (ev is InputEventKey k && k.Pressed && !k.Echo && !Gesperrt)
		{
			if (k.Keycode == Key.Q) GierenSoll -= Mathf.Pi / 4;
			else if (k.Keycode == Key.E) GierenSoll += Mathf.Pi / 4;
		}
	}

	public override void _Process(double delta)
	{
		float dt = (float)delta, f = 0, s = 0;
		if (!Gesperrt && Current)
		{
			if (Input.IsKeyPressed(Key.W) || Input.IsKeyPressed(Key.Up)) f += 1;
			if (Input.IsKeyPressed(Key.S) || Input.IsKeyPressed(Key.Down)) f -= 1;
			if (Input.IsKeyPressed(Key.A) || Input.IsKeyPressed(Key.Left)) s -= 1;
			if (Input.IsKeyPressed(Key.D) || Input.IsKeyPressed(Key.Right)) s += 1;
		}
		if (f != 0 || s != 0)
		{
			float v = Abstand * .9f * dt, c = MathF.Cos(Gieren), n = MathF.Sin(Gieren);
			ZielSoll.X += (s * c - f * n) * v; ZielSoll.Z += (-s * n - f * c) * v;
		}
		ZielSoll.X = Math.Clamp(ZielSoll.X, 0, Welt.N); ZielSoll.Z = Math.Clamp(ZielSoll.Z, 0, Welt.N);
		if (Hoehe != null) ZielSoll.Y = Welt.YL(Hoehe((int)ZielSoll.X, (int)ZielSoll.Z));
		float k = 1 - MathF.Pow(.0015f, dt);
		Ziel = Ziel.Lerp(ZielSoll, k); Gieren += (GierenSoll - Gieren) * k; Abstand += (AbstandSoll - Abstand) * k;
		float h = MathF.Sin(Neigung) * Abstand, r = MathF.Cos(Neigung) * Abstand;
		Position = new Vector3(Ziel.X + MathF.Sin(Gieren) * r, Ziel.Y + h, Ziel.Z + MathF.Cos(Gieren) * r);
		LookAt(Ziel, Vector3.Up);
		Near = Math.Clamp(Abstand * .02f, .05f, 2f);
	}
}
