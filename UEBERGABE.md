# Übergabe Schichtwerk (Godot 4.4.1 .NET) – Stand 5e93610

Diese Datei fasst den Arbeitsstand für die Session zusammen, die direkt auf dem PC des Nutzers läuft und ab jetzt die Arbeit übernimmt.

## Rahmen
- Sprache mit dem Nutzer: Deutsch. Selbstständig arbeiten, wenig Rückfragen.
- Repo FabiFn1/Test, Arbeits-Branch `claude/game-to-exe-86ewk2`. Keinen Pull Request anlegen.
- Godot-Projekt in `godot/` (C#, `Schichtwerk.csproj`), Haupt-Szene/Logik in `godot/kern/Spiel.cs`.
- **Oberste Regel:** Die C#-Simulation (`godot/kern/Sim*.cs`) bleibt bit-genau deterministisch. Nutzer-Entscheid: Simulation vorerst nicht umbauen.
- Prüfung: `Godot --headless --path godot -- --pruefung` muss „Referenz (Prüfsumme): F9E7E397445D8368“ und „Ergebnis: alles gleich“ zeigen (720 Schritte, parallel = der Reihe nach).

## Bauen und Starten (Windows)
- `cd godot; dotnet build Schichtwerk.csproj -nologo -v q`
- Nach Textur-Änderungen: `Godot_v4.4.1-stable_mono_win64_console.exe --headless --path . --import`
- Spiel: `Godot_v4.4.1-stable_mono_win64.exe --path .`
- Vorführbilder: `... --path . --resolution 1920x1080 -- --bild --stand=daten/schau1.json --klar --ohne-tafeln [OPTION] --datei=NAME`
  → `%APPDATA%\Godot\app_userdata\Schichtwerk\NAME.png`.
  Ansichten: `--ich=wald`, keine Option (Zentrale), `--verschleiss-schau --ich=fabrik`, `--sortier-schau` (Recycler + Wiese), `--oben --fern`.
  Weitere Schalter: Suche nach `"--` in `godot/kern/Spiel.cs`.

## Was zuletzt gemacht wurde
- 5e93610: Recycler-Textur (`godot/modelle/recycler_farbe.jpg`) auf Industriegrün umgefärbt (`scripts/recycler_farbe.py`), Wiesenboden mit feinem Halmmuster (`godot/darstellung/Gelaende.cs`, `halm`/`halme`).
- 2ff2951: Metall aufgehellt (Atlas-Shader in `godot/darstellung/Modelle.cs`: Lack-Metall ~0.38, blanker Stahl 0.75 heller), Gras V-förmig, 8 Büschel/Feld (`Gras.cs`); Fernansicht (Kameraabstand > 120 m): MSAA aus, nur TAA, 2 Schattenstufen (`Spiel.cs`).
- Davor: AgX/SSAO/Glow/Volumetric Fog, PBR-Werte, Signalplaketten (orange Ausgang, grün Eingang), Verschleiß- und Ausschuss-Optik, Natur mit Abstand zu Bauwerken, Nebel an Kamerahöhe gekoppelt.

## Offene Punkte
1. **FPS auf echter Hardware messen** (RTX 2070 SUPER): Ego-Ansicht und Fernansicht, vor allem ob die Fernansicht-Einstellungen und das Halmmuster im Boden spürbar kosten. Früherer Befund: Fernansicht ~33 FPS mit Rucklern durch Arbeit nur in jedem zweiten Bild – Arbeit gleichmäßig auf alle Bilder verteilen.
2. Grafik: Halmmuster im Wiesenboden wirkt aus der Nähe leicht heuartig/zu hell → an Grasfarben angleichen (Gras.cs wurzel 0.16,0.24,0.07 / spitze 0.62,0.74,0.26). Boden/Gras insgesamt leicht grau-grün → satter.
3. Weitere zu dunkle Maschinen-Atlanten (`godot/modelle/*_farbe.jpg`, mittlere Helligkeit < ~60/255) wie den Recycler aufhellen.
4. Rollen-Wunsch des Nutzers: ein Programmierer (verantwortlich fürs Spiel), ein Grafikdesigner und ein Tester, parallel.
