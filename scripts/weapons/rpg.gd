extends "res://scripts/weapons/viewmodel_weapon.gd"
## РПГ для песочницы: ракета с дымным следом, по попаданию — Explosion (ударная волна,
## разрушение школы/укрытий через группу destructible). Техника от прямого попадания взрывается.

signal launched(origin: Vector3, source: String)

const SPEED := 70.0
const DELAY := 1.1
const VM_DELAY := 2.6    # с анимацией: выстрел 0.55 с и заряжание новой гранаты
var cooldown := 0.0

func _init() -> void:
	id = "rpg"
	smoke_puff = 22
	hip_pos = Vector3(0.22, -0.17, -0.25)
	aim_pos = Vector3(0.06, -0.1, -0.2)

## Руки с РПГ-7: Sketchfab «RPG-7 Animations» (TheParaziT, CC BY 4.0), см. credits/weapons.md.
const FP_PATH := "res://assets/weapons/rpg/fp_rpg7.glb"

func vm_config() -> Dictionary:
	return {
		"path": FP_PATH, "scale": 1.0, "yaw": PI, "origin_bone": "body_0",
		"hip": Vector3(0.12, -0.11, -0.40), "aim": Vector3(0.045, -0.14, -0.36),
		"tint": {"Manny": Color(0.36, 0.38, 0.27)},
		"muzzle": Vector3(0.0, 0.03, -0.75),
		"hide": ["Viewer_Cube__0"],
		"roles": {"idle": "MC_RPG7_idle", "walk": "MC_RPG7_walk_fwd_cycle", "run": "MC_RPG7_walk_fwd_cycle",
			"draw": "MC_RPG7_show", "shot": "MC_RPG7_shoot", "reload": "MC_RPG7_reload"},
		"loops": ["idle", "walk", "run"],
	}

func build_model() -> void:
	if build_vm(): return
	var olive := mat(Color(0.2, 0.23, 0.14), 0.7)
	var black := mat(Color(0.04, 0.04, 0.04), 0.6)
	var wood := mat(Color(0.35, 0.2, 0.1), 0.6)
	var g := Node3D.new(); model.add_child(g)
	g.position = Vector3(0, 0.02, -0.12); g.scale = Vector3.ONE * 0.72
	cyl(g, 0.04, 1.0, Vector3(0, 0, -0.1), olive)                                   # труба
	cyl(g, 0.05, 0.12, Vector3(0, 0, 0.42), black, 0.06)                             # раструб
	box(g, Vector3(0.03, 0.1, 0.05), Vector3(0, -0.08, 0.05), black, Vector3(-0.3, 0, 0))   # рукоять
	box(g, Vector3(0.05, 0.05, 0.2), Vector3(0, -0.05, -0.15), wood)                # накладка
	box(g, Vector3(0.02, 0.06, 0.08), Vector3(-0.05, 0.05, -0.1), black)            # прицел
	cyl(g, 0.045, 0.14, Vector3(0, 0, -0.66), olive, 0.02)                           # головная часть
	muzzle = Node3D.new(); muzzle.position = Vector3(0, 0, -0.75); g.add_child(muzzle)

func trigger() -> void:
	if cooldown > 0.0 or draw_t < 0.75: return
	cooldown = VM_DELAY if vm else DELAY
	launched.emit(player.cam.global_position, id)
	var o: Vector3 = player.cam.global_position + aim_dir() * 0.8
	var r := Rocket.new(); r.vel = aim_dir() * SPEED; r.exclude = [player.get_rid()]
	player.get_tree().current_scene.add_child(r); r.global_position = o
	kick = 1.5; recoil_view(0.04, 0.02); flash()
	Sfx.play_at("boom", o, -14.0)
	if vm:   # зарядить следующую гранату
		get_tree().create_timer(0.6).timeout.connect(func(): if vm and is_inside_tree(): vm.play_once("reload", 2.0))

func _physics_process(dt: float) -> void:
	cooldown = maxf(0.0, cooldown - dt)

class Rocket extends Node3D:
	var vel := Vector3.ZERO
	var exclude: Array = []
	var life := 6.0
	func _ready() -> void:
		var m := MeshInstance3D.new(); var c := CylinderMesh.new()
		c.top_radius = 0.03; c.bottom_radius = 0.045; c.height = 0.5; m.mesh = c
		m.rotation.x = PI / 2.0; add_child(m)
		var fl := OmniLight3D.new(); fl.light_color = Color(1, 0.6, 0.25); fl.light_energy = 3.0; fl.omni_range = 6.0
		add_child(fl)
		var s := CPUParticles3D.new(); s.amount = 90; s.lifetime = 2.0; s.local_coords = false
		s.direction = Vector3.UP; s.spread = 180; s.initial_velocity_min = 0.1; s.initial_velocity_max = 0.6
		s.gravity = Vector3(0, 0.4, 0); s.scale_amount_min = 0.6; s.scale_amount_max = 1.6
		var sm := StandardMaterial3D.new(); sm.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		sm.transparency = BaseMaterial3D.TRANSPARENCY_ALPHA; sm.billboard_mode = BaseMaterial3D.BILLBOARD_ENABLED
		sm.vertex_color_use_as_albedo = true; sm.albedo_color = Color(0.75, 0.75, 0.75, 0.35)
		var q := QuadMesh.new(); q.size = Vector2(0.35, 0.35); q.material = sm; s.mesh = q
		var gr := Gradient.new(); gr.set_color(0, Color(1, 0.8, 0.5, 0.9)); gr.set_color(1, Color(0.6, 0.6, 0.6, 0.0))
		s.color_ramp = gr
		s.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		add_child(s)
	func _physics_process(dt: float) -> void:
		life -= dt
		vel.y -= 1.5 * dt
		var a := global_position; var b := a + vel * dt
		if vel.length() > 0.1: look_at(b, Vector3.UP if absf(vel.normalized().y) < 0.99 else Vector3.RIGHT)
		var q := PhysicsRayQueryParameters3D.create(a, b, 0xFFFFFFFF, exclude)
		var hit := get_world_3d().direct_space_state.intersect_ray(q)
		if hit or life <= 0.0:
			var p: Vector3 = hit.position if hit else b
			if hit:
				var n: Node = hit.collider
				while n and not (n.has_method("explode") or n.has_method("_start_crash")): n = n.get_parent()
				if n and n.has_method("explode"): n.explode(true)
				elif n and n.has_method("_start_crash"): n._start_crash()
			Explosion.spawn(get_tree().current_scene, p - vel.normalized() * 0.3, 1.0)
			queue_free(); return
		global_position = b
