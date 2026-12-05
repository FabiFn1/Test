# Kamera wie im Spiel: Blick schräg von oben auf einen Zielpunkt.
# W A S D / Pfeile: verschieben · Mausrad: zoomen · mittlere Maustaste ziehen: drehen/neigen · rechte Maustaste ziehen: verschieben · Q/E: drehen
extends Camera3D

var ziel := Vector3.ZERO
var ziel_soll := Vector3.ZERO
var gieren := 0.55
var gieren_soll := 0.55
var neigung := 0.92
var abstand := 44.0
var abstand_soll := 44.0
var _drehen := false
var _schieben := false


func _ready() -> void:
	fov = 36.0
	near = 0.5
	far = 2400.0


func setze(pos: Vector3, dist: float, yaw: float, pitch: float) -> void:
	ziel = pos; ziel_soll = pos; abstand = dist; abstand_soll = dist; gieren = yaw; gieren_soll = yaw; neigung = pitch


func _unhandled_input(ev: InputEvent) -> void:
	if ev is InputEventMouseButton:
		if ev.button_index == MOUSE_BUTTON_WHEEL_UP and ev.pressed:
			abstand_soll = clamp(abstand_soll / 1.15, 6.0, 600.0)
		elif ev.button_index == MOUSE_BUTTON_WHEEL_DOWN and ev.pressed:
			abstand_soll = clamp(abstand_soll * 1.15, 6.0, 600.0)
		elif ev.button_index == MOUSE_BUTTON_MIDDLE:
			_drehen = ev.pressed
		elif ev.button_index == MOUSE_BUTTON_RIGHT:
			_schieben = ev.pressed
	elif ev is InputEventMouseMotion:
		if _drehen:
			gieren_soll -= ev.relative.x * 0.005
			neigung = clamp(neigung + ev.relative.y * 0.004, 0.15, 1.45)
		elif _schieben:
			var s := abstand * 0.00125
			var c := cos(gieren)
			var n := sin(gieren)
			ziel_soll.x -= (ev.relative.x * c + ev.relative.y * n) * s
			ziel_soll.z -= (-ev.relative.x * n + ev.relative.y * c) * s
	elif ev is InputEventKey and ev.pressed:
		if ev.keycode == KEY_Q:
			gieren_soll -= PI / 4
		elif ev.keycode == KEY_E:
			gieren_soll += PI / 4


func _process(dt: float) -> void:
	var f := 0.0
	var s := 0.0
	if Input.is_key_pressed(KEY_W) or Input.is_key_pressed(KEY_UP): f += 1
	if Input.is_key_pressed(KEY_S) or Input.is_key_pressed(KEY_DOWN): f -= 1
	if Input.is_key_pressed(KEY_A) or Input.is_key_pressed(KEY_LEFT): s -= 1
	if Input.is_key_pressed(KEY_D) or Input.is_key_pressed(KEY_RIGHT): s += 1
	if f != 0 or s != 0:
		var v := abstand * 0.9 * dt
		var c := cos(gieren)
		var n := sin(gieren)
		ziel_soll.x += (s * c - f * n) * v
		ziel_soll.z += (-s * n - f * c) * v
	var k := 1.0 - pow(0.0015, dt)
	ziel = ziel.lerp(ziel_soll, k)
	gieren = lerp(gieren, gieren_soll, k)
	abstand = lerp(abstand, abstand_soll, k)
	var h := sin(neigung) * abstand
	var r := cos(neigung) * abstand
	position = Vector3(ziel.x + sin(gieren) * r, ziel.y + h, ziel.z + cos(gieren) * r)
	look_at(ziel, Vector3.UP)
	near = clamp(abstand * 0.02, 0.05, 2.0)
