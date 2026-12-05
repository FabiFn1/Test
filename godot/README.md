# Schichtwerk – Godot-Leistungstest

Vergleich, ob Godot große Fabriken flüssiger zeichnet als die Electron-Fassung. Keine Spiellogik, nur Darstellung:

- rund 48.000 Bauwerke (Hallen, Öfen, Bohrer, Masten, ~42.000 Bänder) aus denselben Blender-Modellen (`blender/ausgabe`)
- rund 48.000 laufende Teile (Bewegung im Shader), 22.000 Tannen, Schatten, Umgebungsverdeckung

Tasten: `1`/`2`/`3` Kamera fern/mittel/nah · `F1` Schatten · `F2` Verdeckung · `F3` Teile · `F4` Bäume · `F5` V-Sync · `F11` Vollbild ·
WASD, Mausrad, mittlere/rechte Maustaste, Q/E wie im Spiel.

Bauen: GitHub Actions → „Godot-Leistungstest bauen" (läuft bei jeder Änderung unter `godot/`), Ergebnis unter „Artifacts".
Lokal: Projektordner `godot/` in Godot 4.4 öffnen.
