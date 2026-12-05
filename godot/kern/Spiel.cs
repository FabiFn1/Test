// Hauptknoten der Godot-Fassung.
using System.Linq;
using Godot;

namespace Schichtwerk;

public partial class Spiel : Node3D
{
	public override void _Ready()
	{
		if (OS.GetCmdlineUserArgs().Contains("--pruefung"))
		{
			int f = Pruefung.Lauf();
			GetTree().Quit(f == 0 ? 0 : 1);
			return;
		}
	}
}
