extends RefCounted
## Материалы общие только для участников штурма. Не меняем базовые FBX
## и кэш остальных полицейских. Знаки следуют за физическими костями.
const Plan := preload("res://scripts/school/assault/plan.gd")
static var fabrics := {}
static var bands := {}

static func fit(actor: Node, role: int) -> void:
	for mi: MeshInstance3D in actor.skel.find_children("*", "MeshInstance3D", true, false):
		for i in mi.get_surface_override_material_count():
			var src := mi.get_surface_override_material(i) as StandardMaterial3D
			if src == null: continue
			if not fabrics.has(src):
				var mat := src.duplicate() as StandardMaterial3D
				mat.emission_enabled = true
				mat.emission_texture = src.albedo_texture
				mat.emission = Color("72879a")
				mat.emission_energy_multiplier = 0.85
				fabrics[src] = mat
			mi.set_surface_override_material(i, fabrics[src])
	if role == Plan.Role.SNIPER: return
	# Одна широкая полоса, две узкие либо светлые уголки на щите.
	var shield := role == Plan.Role.SHIELD
	var anchor: Node3D = SwatShield.attach(actor) if shield else actor.hitboxes[5]
	if not bands.has(role):
		var kit := SchoolMeshKit.new()
		var color := Color("ffc870") if role == Plan.Role.GRENADIER else Color("dce7e5")
		if shield:
			for sign_x in [-1, 1]:
				kit.box(Vector3(0.12 * sign_x, -0.08, -0.039), Vector3(0.26, 0.05, 0.01), color, Basis(Vector3.BACK, -0.38 * sign_x))
		else:
			var n := 2 if role == Plan.Role.GRENADIER else 1
			for i in n:
				var point := Vector3.UP * i * 0.067
				kit.rod(point, point + Vector3.UP * (0.037 if n > 1 else 0.073), 0.085, color, 10)
		var trim := StandardMaterial3D.new()
		trim.vertex_color_use_as_albedo = true
		trim.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		bands[role] = kit.commit(trim)
	var mark := MeshInstance3D.new()
	mark.mesh = bands[role]
	mark.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	anchor.add_child(mark)

static func glint(parent: Node3D) -> MeshInstance3D:
	var star := MeshInstance3D.new()
	var q := QuadMesh.new()
	q.size = Vector2(0.64, 0.64)
	q.material = SoftDust.mat(Color(3.5, 2.3, 0.85, 0.95))
	star.mesh = q
	star.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	star.hide()
	parent.add_child(star)
	star.position = Vector3(0, 1.48, -0.32)
	return star
