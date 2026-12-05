# Leistungstest: dieselben Blender-Modelle wie in der Electron-Fassung, als große Fabrik (~48.000 Bauwerke, ~46.000 laufende Teile)
# mit Wald, Schatten und Umgebungsverdeckung. Keine Spiellogik – es geht nur um die Bildrate beim Zeichnen.
# Tasten: 1/2/3 Kamera fern/mittel/nah · F1 Schatten · F2 Umgebungsverdeckung · F3 Teile · F4 Bäume · F5 V-Sync · F11 Vollbild
extends Node3D

const GROESSE := {"bahnhof": 3, "chemiefabrik": 3, "drohnenhafen": 3, "elektroofen": 3, "fertiger": 3, "kraftwerk": 3, "montagewerk": 3,
	"praezision": 3, "raffinerie": 3, "recycler": 3, "solar": 3, "wartungsstation": 3, "zentrifuge": 3,
	"bohrer": 2, "generator": 2, "lagerkiste": 2, "oelpumpe": 2, "ofen": 2, "schnellbohrer": 2, "traeger": 2, "versand": 2}
const GROSS := ["fertiger", "montagewerk", "elektroofen", "chemiefabrik", "praezision", "recycler", "raffinerie", "zentrifuge", "kraftwerk", "wartungsstation", "drohnenhafen", "solar", "bahnhof"]
const KLEIN := ["ofen", "bohrer", "generator", "schnellbohrer", "lagerkiste", "versand", "traeger", "oelpumpe"]
# Farben einiger Materialien aus dem Spiel (ITEMS in src/sim/10-daten.js)
const PALETTE := [0x9a5a44, 0xd0813a, 0x24262a, 0xa8a59a, 0xb8b9bf, 0xc9773e, 0x8c6e4c, 0x5a6a7a, 0x3a8a4e, 0xd8c23a, 0x7a3a8a, 0xd8342a]
const KACHEL := 64  # Instanzen werden in Kacheln von 64 × 64 Feldern gruppiert, damit außerhalb des Bildes nichts gezeichnet wird
const X0 := 300
const Z0 := 300
const BLOECKE_X := 16
const BLOECKE_Z := 40
const BLOCK_B := 26
const BLOCK_T := 10

var kamera: Camera3D
var licht: DirectionalLight3D
var umgebung: Environment
var anzeige: Label
var teile_knoten: Array[Node3D] = []
var baum_knoten: Array[Node3D] = []
var zahl_bauwerke := 0
var zahl_teile := 0
# gesammelte Instanzen: netzname -> kachelschlüssel -> Array[Transform3D]
var _inst := {}


func _ready() -> void:
	var t0 := Time.get_ticks_msec()
	_welt()
	_fabrik()
	_teile()
	_wald()
	_hud()
	print("Aufbau fertig in ", Time.get_ticks_msec() - t0, " ms: ", zahl_bauwerke, " Bauwerke, ", zahl_teile, " Teile")
	# Für automatische Prüfungen: --quit-after N beendet nach N Bildern
	var args := OS.get_cmdline_user_args()
	if args.has("--nah"):
		kamera.setze(Vector3(X0 + 40, 0, Z0 + 20), 22.0, 0.55, 0.7)
	if args.has("--fern"):
		kamera.setze(Vector3(X0 + 208, 0, Z0 + 200), 450.0, 0.55, 0.92)
	if args.has("--bild"):
		await get_tree().process_frame
		await get_tree().process_frame
		get_viewport().get_texture().get_image().save_png("user://test%s.png" % ("_nah" if args.has("--nah") else "_fern" if args.has("--fern") else ""))
		get_tree().quit()


# ---------- Licht, Himmel, Boden ----------
func _welt() -> void:
	var we := WorldEnvironment.new()
	umgebung = Environment.new()
	var himmel := Sky.new()
	var hm := ProceduralSkyMaterial.new()
	hm.sky_top_color = Color(0.25, 0.45, 0.75)
	hm.sky_horizon_color = Color(0.68, 0.76, 0.85)
	hm.ground_horizon_color = Color(0.6, 0.65, 0.68)
	himmel.sky_material = hm
	umgebung.background_mode = Environment.BG_SKY
	umgebung.sky = himmel
	umgebung.ambient_light_source = Environment.AMBIENT_SOURCE_SKY
	umgebung.ambient_light_energy = 0.9
	umgebung.reflected_light_source = Environment.REFLECTION_SOURCE_SKY
	umgebung.tonemap_mode = Environment.TONE_MAPPER_FILMIC
	umgebung.ssao_enabled = true
	umgebung.ssao_radius = 1.2
	umgebung.fog_enabled = true
	umgebung.fog_light_color = Color(0.7, 0.76, 0.84)
	umgebung.fog_density = 0.00035
	we.environment = umgebung
	add_child(we)
	licht = DirectionalLight3D.new()
	licht.rotation = Vector3(deg_to_rad(-48), deg_to_rad(-35), 0)
	licht.light_energy = 1.4
	licht.shadow_enabled = true
	licht.directional_shadow_max_distance = 220.0
	add_child(licht)
	kamera = Camera3D.new()
	kamera.set_script(load("res://leistungstest/kamera.gd"))
	add_child(kamera)
	kamera.setze(Vector3(X0 + 200, 0, Z0 + 200), 120.0, 0.55, 0.92)
	# Boden: Waldboden-Foto, unter der Fabrik Beton
	add_child(_flaeche(Vector3(512, 0, 512), Vector2(1024, 1024), "res://texturen/waldboden_farbe.jpg", 1024.0 / 3.0))
	add_child(_flaeche(Vector3(X0 + BLOECKE_X * BLOCK_B / 2.0 + 2, 0.01, Z0 + BLOECKE_Z * BLOCK_T / 2.0), Vector2(BLOECKE_X * BLOCK_B + 8, BLOECKE_Z * BLOCK_T + 4), "res://texturen/beton_farbe.jpg", 150.0))


func _flaeche(mitte: Vector3, gr: Vector2, tex: String, wdh: float) -> MeshInstance3D:
	var pm := PlaneMesh.new()
	pm.size = gr
	var m := StandardMaterial3D.new()
	m.albedo_texture = load(tex)
	m.uv1_scale = Vector3(wdh, wdh * gr.y / gr.x, 1)
	m.roughness = 0.95
	m.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
	pm.material = m
	var mi := MeshInstance3D.new()
	mi.mesh = pm
	mi.position = mitte
	return mi


# ---------- Fabrik: Blöcke aus Hallen, Bändern, Verteilerbändern und Masten ----------
func _setze(netz: String, pos: Vector3, drehung := 0) -> void:
	var b := Basis.IDENTITY if drehung == 0 else Basis(Vector3.UP, -PI / 2 * drehung)
	var schl := Vector2i(int(pos.x) / KACHEL, int(pos.z) / KACHEL)
	if not _inst.has(netz):
		_inst[netz] = {}
	if not _inst[netz].has(schl):
		_inst[netz][schl] = []
	_inst[netz][schl].append(Transform3D(b, pos))
	zahl_bauwerke += 1


func _fabrik() -> void:
	for bj in BLOECKE_Z:
		for bi in BLOECKE_X:
			var bx := X0 + bi * BLOCK_B
			var bz := Z0 + bj * BLOCK_T
			for x in 25:
				_setze("band_s", Vector3(bx + x + 0.5, 0, bz + 1.5))
				_setze("band_s", Vector3(bx + x + 0.5, 0, bz + 6.5))
			for z in BLOCK_T:
				_setze("band_s", Vector3(bx + 25.5, 0, bz + z + 0.5), 1)  # Hauptband in Z-Richtung
			var klein := (bi + bj * 3) % 4 == 0
			for k in 6:
				var sx := bx + k * 4
				if klein:
					for h in 2:
						var art: String = KLEIN[(bi * 7 + bj * 3 + k * 2 + h) % KLEIN.size()]
						_setze(art, Vector3(sx + h * 2 + 1, 0, bz + 3))
				else:
					var art: String = GROSS[(bi * 5 + bj * 7 + k) % GROSS.size()]
					_setze(art, Vector3(sx + 1.5, 0, bz + 3.5))
				_setze("band_s", Vector3(sx + 1.5, 0, bz + 5.5), 1)
			_setze("mast", Vector3(bx + 24.5, 0, bz + 3.5))
			_setze("mast", Vector3(bx + 24.5, 0, bz + 8.5))
	for netz in _inst:
		var mesh := ModelleGD.lade(netz)
		for schl in _inst[netz]:
			add_child(_multi(mesh, _inst[netz][schl]))
	_inst.clear()


func _multi(mesh: Mesh, liste: Array) -> MultiMeshInstance3D:
	var mm := MultiMesh.new()
	mm.transform_format = MultiMesh.TRANSFORM_3D
	mm.mesh = mesh
	mm.instance_count = liste.size()
	for i in liste.size():
		mm.set_instance_transform(i, liste[i])
	var mi := MultiMeshInstance3D.new()
	mi.multimesh = mm
	return mi


# ---------- Laufende Teile: Bewegung im Shader, die CPU tut dafür nichts ----------
func _teile() -> void:
	var formen := ModelleGD.lade_teile()
	var namen: Array = formen.keys()
	var s := Shader.new()
	s.code = """
shader_type spatial;
uniform vec3 pal[12];
uniform float tempo = 1.2;
varying vec3 farbe;
varying float einf;
void vertex() {
	vec2 weg = INSTANCE_CUSTOM.xy;
	float l = max(length(weg), 0.001);
	float t = fract(INSTANCE_CUSTOM.z + TIME * tempo / l);
	VERTEX += vec3(weg.x, 0.0, weg.y) * t;
	farbe = pal[int(INSTANCE_CUSTOM.w) % 12];
	einf = COLOR.a;
}
void fragment() {
	ALBEDO = COLOR.rgb * mix(vec3(1.0), farbe, einf);
	ROUGHNESS = 0.5;
	METALLIC = 0.2;
}
"""
	var mat := ShaderMaterial.new()
	mat.shader = s
	var pal := PackedVector3Array()
	for h in PALETTE:
		var c := Color.hex((h << 8) | 0xff).srgb_to_linear()
		pal.append(Vector3(c.r, c.g, c.b))
	mat.set_shader_parameter("pal", pal)
	# Linien: [start, richtung, länge]; je Linie eine Form und eine Farbe (wie ein echtes Band mit einer Sorte)
	var linien := []
	for bj in BLOECKE_Z:
		for bi in BLOECKE_X:
			var bx := X0 + bi * BLOCK_B
			var bz := Z0 + bj * BLOCK_T
			linien.append([Vector3(bx, 0.405, bz + 1.5), Vector2(1, 0), 25.0])
			linien.append([Vector3(bx, 0.405, bz + 6.5), Vector2(1, 0), 25.0])
	for bi in BLOECKE_X:
		linien.append([Vector3(X0 + bi * BLOCK_B + 25.5, 0.405, Z0), Vector2(0, 1), float(BLOECKE_Z * BLOCK_T)])
	var je_form := {}
	var rnd := RandomNumberGenerator.new()
	rnd.seed = 7
	for li in linien.size():
		var lin: Array = linien[li]
		var form: String = namen[li % namen.size()]
		var farbe := float(rnd.randi() % 12)
		var l: float = lin[2]
		var anzahl := int(l / 0.8)
		if not je_form.has(form):
			je_form[form] = {}
		for k in anzahl:
			var start: Vector3 = lin[0]
			var schl := Vector2i(int(start.x) / KACHEL, int(start.z) / KACHEL)
			if not je_form[form].has(schl):
				je_form[form][schl] = []
			je_form[form][schl].append([start, Color(lin[1].x * l, lin[1].y * l, float(k) / anzahl, farbe)])
			zahl_teile += 1
	for form in je_form:
		var mesh: ArrayMesh = formen[form]
		mesh.surface_set_material(0, mat)
		for schl in je_form[form]:
			var liste: Array = je_form[form][schl]
			var mm := MultiMesh.new()
			mm.transform_format = MultiMesh.TRANSFORM_3D
			mm.use_custom_data = true
			mm.mesh = mesh
			mm.instance_count = liste.size()
			for i in liste.size():
				mm.set_instance_transform(i, Transform3D(Basis.IDENTITY, liste[i][0]))
				mm.set_instance_custom_data(i, liste[i][1])
			var mi := MultiMeshInstance3D.new()
			mi.multimesh = mm
			mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
			# Die Teile wandern im Shader bis zu 400 Felder weit: Begrenzungsbox entsprechend groß
			mi.custom_aabb = AABB(Vector3(-2, -1, -2), Vector3(BLOECKE_Z * BLOCK_T + 4, 3, BLOECKE_Z * BLOCK_T + 4))
			mi.visibility_range_end = 260.0
			add_child(mi)
			teile_knoten.append(mi)


# ---------- Wald rund um die Fabrik ----------
func _wald() -> void:
	var krone := ModelleGD.lade_pflanze("nadel")
	var stamm := ModelleGD.lade_pflanze("stamm")
	var s := Shader.new()
	s.code = """
shader_type spatial;
render_mode cull_disabled;
uniform sampler2D farbe : source_color, filter_linear_mipmap_anisotropic;
uniform sampler2D alpha : filter_linear_mipmap;
void fragment() {
	ALBEDO = texture(farbe, UV).rgb;
	ALPHA = texture(alpha, UV).g;
	ALPHA_SCISSOR_THRESHOLD = 0.42;
	ROUGHNESS = 0.85;
}
"""
	var km := ShaderMaterial.new()
	km.shader = s
	km.set_shader_parameter("farbe", load("res://modelle/nadel_farbe.jpg"))
	km.set_shader_parameter("alpha", load("res://modelle/nadel_alpha.jpg"))
	krone.surface_set_material(0, km)
	var sm := StandardMaterial3D.new()
	sm.albedo_texture = load("res://texturen/rinde_farbe.jpg")
	sm.uv1_scale = Vector3(1, 1, 1)
	stamm.surface_set_material(0, sm)
	var rnd := RandomNumberGenerator.new()
	rnd.seed = 3
	var k_liste := {}
	var s_liste := {}
	var n := 0
	while n < 22000:
		var x := rnd.randf_range(20, 1004)
		var z := rnd.randf_range(20, 1004)
		if x > X0 - 15 and x < X0 + BLOECKE_X * BLOCK_B + 15 and z > Z0 - 15 and z < Z0 + BLOECKE_Z * BLOCK_T + 15:
			continue
		var gr := rnd.randf_range(0.36, 0.7)
		var b := Basis(Vector3.UP, rnd.randf() * TAU).scaled(Vector3(gr, gr, gr))
		var schl := Vector2i(int(x) / KACHEL, int(z) / KACHEL)
		if not k_liste.has(schl):
			k_liste[schl] = []
			s_liste[schl] = []
		k_liste[schl].append(Transform3D(b, Vector3(x, 3.4 * gr, z)))
		s_liste[schl].append(Transform3D(b, Vector3(x, 0.8 * gr, z)))
		n += 1
	for schl in k_liste:
		for paar in [[krone, k_liste[schl]], [stamm, s_liste[schl]]]:
			var mi := _multi(paar[0], paar[1])
			add_child(mi)
			baum_knoten.append(mi)


# ---------- Anzeige ----------
func _hud() -> void:
	var cl := CanvasLayer.new()
	add_child(cl)
	anzeige = Label.new()
	anzeige.position = Vector2(12, 10)
	anzeige.add_theme_font_size_override("font_size", 17)
	anzeige.add_theme_color_override("font_outline_color", Color.BLACK)
	anzeige.add_theme_constant_override("outline_size", 5)
	cl.add_child(anzeige)


func _process(_dt: float) -> void:
	var rs := RenderingServer
	var aufrufe := rs.get_rendering_info(RenderingServer.RENDERING_INFO_TOTAL_DRAW_CALLS_IN_FRAME)
	var dreiecke := rs.get_rendering_info(RenderingServer.RENDERING_INFO_TOTAL_PRIMITIVES_IN_FRAME)
	var vs := DisplayServer.window_get_vsync_mode() != DisplayServer.VSYNC_DISABLED
	anzeige.text = "%d FPS · %.1f ms je Bild · %d Zeichenaufrufe · %.1f Mio. Dreiecke\n%d Bauwerke · %d laufende Teile · 22.000 Bäume · %s\n" % [
		Engine.get_frames_per_second(), 1000.0 / max(Engine.get_frames_per_second(), 1), aufrufe, dreiecke / 1e6,
		zahl_bauwerke, zahl_teile, RenderingServer.get_video_adapter_name()] + \
		"Schatten %s (F1) · Verdeckung %s (F2) · Teile %s (F3) · Bäume %s (F4) · V-Sync %s (F5)\n" % [
		_an(licht.shadow_enabled), _an(umgebung.ssao_enabled), _an(teile_knoten[0].visible), _an(baum_knoten[0].visible), _an(vs)] + \
		"Kamera: 1 fern · 2 mittel · 3 nah · WASD · Mausrad · mittlere/rechte Maustaste · Q/E · F11 Vollbild"


func _an(b: bool) -> String:
	return "an" if b else "aus"


func _unhandled_input(ev: InputEvent) -> void:
	if not (ev is InputEventKey and ev.pressed and not ev.echo):
		return
	match ev.keycode:
		KEY_F1: licht.shadow_enabled = not licht.shadow_enabled
		KEY_F2: umgebung.ssao_enabled = not umgebung.ssao_enabled
		KEY_F3:
			for k in teile_knoten: k.visible = not k.visible
		KEY_F4:
			for k in baum_knoten: k.visible = not k.visible
		KEY_F5:
			var aus := DisplayServer.window_get_vsync_mode() == DisplayServer.VSYNC_DISABLED
			DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_ENABLED if aus else DisplayServer.VSYNC_DISABLED)
		KEY_F11:
			var voll := DisplayServer.window_get_mode() == DisplayServer.WINDOW_MODE_FULLSCREEN
			DisplayServer.window_set_mode(DisplayServer.WINDOW_MODE_WINDOWED if voll else DisplayServer.WINDOW_MODE_FULLSCREEN)
		KEY_1: kamera.setze(Vector3(X0 + 208, 0, Z0 + 200), 450.0, 0.55, 0.92)
		KEY_2: kamera.setze(Vector3(X0 + 200, 0, Z0 + 200), 120.0, 0.55, 0.92)
		KEY_3: kamera.setze(Vector3(X0 + 40, 0, Z0 + 20), 22.0, 0.55, 0.7)
		KEY_ESCAPE: get_tree().quit()
