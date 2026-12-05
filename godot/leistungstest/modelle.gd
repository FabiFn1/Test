# Lädt die in Blender gebauten Modelle (blender/ausgabe/*.json + Atlas-Texturen) als Godot-Netze.
# Format je Teil: p/n/u (Float32, Base64), i (Uint16 oder Uint32), m (Material: "Atlas", "Glut", "Band", Spielmaterial …),
# drehende Teile mit spin/piv liegen relativ zu ihrem Drehpunkt vor.
class_name ModelleGD
extends RefCounted

static var _cache := {}
static var _band_mat: ShaderMaterial
static var _farben := {
	"Glut": Color(1.0, 0.45, 0.1), "Rahmen": Color(0.12, 0.3, 0.6), "Lack_Gelb": Color(0.85, 0.62, 0.1),
	"Lack_Blau": Color(0.1, 0.25, 0.5), "Lack_Dunkel": Color(0.12, 0.12, 0.13), "Stahl_Verzinkt": Color(0.6, 0.62, 0.63),
	"Lack_Grau": Color(0.45, 0.47, 0.48), "Lack_Rot": Color(0.55, 0.1, 0.07),
}


static func _floats(s: String) -> PackedFloat32Array:
	return Marshalls.base64_to_raw(s).to_float32_array()


static func _indizes(s: String, anzahl_ecken: int) -> PackedInt32Array:
	var roh := Marshalls.base64_to_raw(s)
	var aus := PackedInt32Array()
	# Bis 65535 Ecken sind die Indizes 16 Bit breit, sonst 32 Bit
	if anzahl_ecken < 65536:
		aus.resize(roh.size() / 2)
		for k in aus.size():
			aus[k] = roh.decode_u16(k * 2)
	else:
		aus = roh.to_int32_array()
	# three.js zählt Dreiecke gegen den Uhrzeigersinn als Vorderseite, Godot im Uhrzeigersinn
	for k in range(0, aus.size(), 3):
		var t := aus[k + 1]
		aus[k + 1] = aus[k + 2]
		aus[k + 2] = t
	return aus


static func atlas_material(name: String) -> StandardMaterial3D:
	var m := StandardMaterial3D.new()
	m.albedo_texture = load("res://modelle/%s_farbe.jpg" % name)
	# Wie im Spiel etwas heller als gebacken (die Verdeckung ist schon eingerechnet)
	m.albedo_color = Color(1.1, 1.08, 1.05)
	m.roughness_texture = load("res://modelle/%s_orm.jpg" % name)
	m.roughness_texture_channel = BaseMaterial3D.TEXTURE_CHANNEL_GREEN
	m.roughness = 1.0
	m.metallic_texture = m.roughness_texture
	m.metallic_texture_channel = BaseMaterial3D.TEXTURE_CHANNEL_BLUE
	m.metallic = 0.45
	m.normal_enabled = true
	m.normal_texture = load("res://modelle/%s_normal.jpg" % name)
	m.texture_filter = BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
	return m


static func band_material() -> ShaderMaterial:
	if _band_mat:
		return _band_mat
	# Laufender Gurt: dunkles Gummi mit hellen Laufpfeilen, die mit der Zeit wandern
	var s := Shader.new()
	s.code = """
shader_type spatial;
uniform float tempo = 1.6;
void fragment() {
	vec2 uv = UV;
	float u = fract(uv.x - TIME * tempo);
	float v = abs(uv.y - 0.5);
	float pfeil = step(abs(u - 0.5 + v * 0.6), 0.06) * step(v, 0.28);
	vec3 gummi = vec3(0.045, 0.047, 0.05) * (0.85 + 0.3 * fract(sin(dot(floor(uv * 64.0), vec2(12.9, 78.2))) * 43758.5));
	ALBEDO = mix(gummi, vec3(0.55, 0.58, 0.6), pfeil * 0.8);
	ROUGHNESS = 0.85;
}
"""
	_band_mat = ShaderMaterial.new()
	_band_mat.shader = s
	return _band_mat


static func _material(teilmat: String, name: String) -> Material:
	if teilmat == "Atlas":
		return atlas_material(name)
	if teilmat == "Band" or teilmat == "BandStill":
		return band_material()
	var m := StandardMaterial3D.new()
	m.albedo_color = _farben.get(teilmat, Color(0.5, 0.5, 0.5))
	m.roughness = 0.5
	m.metallic = 0.3
	if teilmat == "Glut":
		m.emission_enabled = true
		m.emission = Color(1.0, 0.4, 0.08)
		m.emission_energy_multiplier = 3.0
	return m


# Ein Modell als ArrayMesh mit einer Fläche je Teil (je Fläche ein Material: ein Zeichenaufruf je Teil und Instanzgruppe)
static func lade(name: String) -> ArrayMesh:
	if _cache.has(name):
		return _cache[name]
	var d: Dictionary = JSON.parse_string(FileAccess.get_file_as_string("res://modelle/%s.json" % name))
	var mesh := ArrayMesh.new()
	for t in d["teile"]:
		var p := _floats(t["p"])
		var n := _floats(t["n"])
		var u := _floats(t["u"])
		var anzahl := p.size() / 3
		var piv := Vector3.ZERO
		if t.has("piv"):
			piv = Vector3(t["piv"][0], t["piv"][1], t["piv"][2])
		var st := SurfaceTool.new()
		st.begin(Mesh.PRIMITIVE_TRIANGLES)
		for k in anzahl:
			st.set_normal(Vector3(n[k * 3], n[k * 3 + 1], n[k * 3 + 2]))
			# Blender/three.js: v = 0 unten im Bild; Godot: v = 0 oben
			st.set_uv(Vector2(u[k * 2], 1.0 - u[k * 2 + 1]))
			st.add_vertex(Vector3(p[k * 3], p[k * 3 + 1], p[k * 3 + 2]) + piv)
		for i in _indizes(t["i"], anzahl):
			st.add_index(i)
		if t["m"] == "Atlas":
			st.generate_tangents()
		st.set_material(_material(t["m"], name))
		st.commit(mesh)
	_cache[name] = mesh
	return mesh


# Teile auf den Bändern (blender/teile.py): je Form ein Netz mit Eckfarben; aV (einfärben ja/nein) steckt im Alphakanal der Farbe
static func lade_teile() -> Dictionary:
	var d: Dictionary = JSON.parse_string(FileAccess.get_file_as_string("res://modelle/teile.json"))
	var aus := {}
	for form in d:
		var p := _floats(d[form]["p"])
		var n := _floats(d[form]["n"])
		var c := _floats(d[form]["c"])
		var av := _floats(d[form]["aV"])
		var st := SurfaceTool.new()
		st.begin(Mesh.PRIMITIVE_TRIANGLES)
		var anzahl := p.size() / 3
		for k in range(0, anzahl, 3):
			for j in [0, 2, 1]:  # Umlaufsinn umdrehen (siehe oben)
				var q: int = k + j
				st.set_normal(Vector3(n[q * 3], n[q * 3 + 1], n[q * 3 + 2]))
				st.set_color(Color(c[q * 3], c[q * 3 + 1], c[q * 3 + 2], av[q]))
				st.add_vertex(Vector3(p[q * 3], p[q * 3 + 1], p[q * 3 + 2]))
		aus[form] = st.commit()
	return aus


# Tanne aus den Pflanzen-Karten (blender/pflanzen.py): Krone (Bezug 3,4 über dem Boden) und Stamm (Bezug 0,8)
static func lade_pflanze(teil: String) -> ArrayMesh:
	var d: Dictionary = JSON.parse_string(FileAccess.get_file_as_string("res://modelle/pflanzen.json"))
	var q: Dictionary = d[teil]
	var p := _floats(q["p"])
	var n := _floats(q["n"])
	var u := _floats(q["u"])
	var st := SurfaceTool.new()
	st.begin(Mesh.PRIMITIVE_TRIANGLES)
	for k in p.size() / 3:
		st.set_normal(Vector3(n[k * 3], n[k * 3 + 1], n[k * 3 + 2]))
		st.set_uv(Vector2(u[k * 2], 1.0 - u[k * 2 + 1]))
		st.add_vertex(Vector3(p[k * 3], p[k * 3 + 1], p[k * 3 + 2]))
	for i in _indizes(q["i"], p.size() / 3):
		st.add_index(i)
	return st.commit()
