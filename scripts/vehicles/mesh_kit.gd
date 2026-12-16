class_name VehMeshKit
extends RefCounted
## Сборка сетки из примитивов: все коробки/цилиндры одного материала сливаются в одну
## поверхность (мало draw call'ов на машину). Координаты как в kvartal-12 (нос модели +Z).
##   var k := VehMeshKit.new(); k.box(w,h,d, x,y,z, mat); ...; node.add_child(k.instance())

var tools := {}        # Material -> SurfaceTool
var order: Array = []
static var _cache := {}

func _tool(m: Material) -> SurfaceTool:
	if not tools.has(m):
		var st := SurfaceTool.new(); st.begin(Mesh.PRIMITIVE_TRIANGLES)
		tools[m] = st; order.append(m)
	return tools[m]

static func _prim(key: String, make: Callable) -> Mesh:
	if not _cache.has(key):
		var pm: PrimitiveMesh = make.call()
		var am := ArrayMesh.new()
		am.add_surface_from_arrays(Mesh.PRIMITIVE_TRIANGLES, pm.get_mesh_arrays())
		_cache[key] = am
	return _cache[key]

func add_mesh(mesh: Mesh, xf: Transform3D, m: Material) -> void:
	_tool(m).append_from(mesh, 0, xf)

func box(w: float, h: float, d: float, x: float, y: float, z: float, m: Material, rot := Vector3.ZERO) -> void:
	var mesh := _prim("box", func(): var b := BoxMesh.new(); return b)
	var b := Basis.from_euler(rot).scaled(Vector3(w, h, d))
	add_mesh(mesh, Transform3D(b, Vector3(x, y, z)), m)

## Цилиндр по оси Y (rot — поворот Эйлера, порядок YXZ, как в three.js по умолчанию XYZ — для
## простых случаев 0/±PI/2 по одной оси это одно и то же).
func cyl(rt: float, rb: float, h: float, seg: int, x: float, y: float, z: float, m: Material, rot := Vector3.ZERO) -> void:
	var key := "cyl%.3f_%.3f_%d" % [rt, rb, seg]
	var mesh := _prim(key, func():
		var c := CylinderMesh.new(); c.top_radius = rt; c.bottom_radius = rb; c.height = 1.0
		c.radial_segments = seg; c.rings = 1; return c)
	var b := Basis.from_euler(rot).scaled(Vector3(1, h, 1))
	add_mesh(mesh, Transform3D(b, Vector3(x, y, z)), m)

## Цилиндр между двумя точками (r1 у a, r2 у b).
func cyl_ab(r1: float, r2: float, a: Vector3, b: Vector3, m: Material, seg := 10) -> void:
	var key := "cyl%.3f_%.3f_%d" % [r2, r1, seg]
	var mesh := _prim(key, func():
		var c := CylinderMesh.new(); c.top_radius = r2; c.bottom_radius = r1; c.height = 1.0
		c.radial_segments = seg; c.rings = 1; return c)
	var d := b - a
	var L := d.length()
	if L < 1e-4: return
	var y := d / L
	var x := y.cross(Vector3.FORWARD if absf(y.dot(Vector3.FORWARD)) < 0.95 else Vector3.RIGHT).normalized()
	var z := x.cross(y)
	var bs := Basis(x, y * L, z)
	add_mesh(mesh, Transform3D(bs, (a + b) * 0.5), m)

func sphere(r: float, x: float, y: float, z: float, m: Material, sc := Vector3.ONE) -> void:
	var mesh := _prim("sph", func():
		var s := SphereMesh.new(); s.radius = 1.0; s.height = 2.0; s.radial_segments = 16; s.rings = 8; return s)
	add_mesh(mesh, Transform3D(Basis().scaled(sc * r), Vector3(x, y, z)), m)

func torus(r: float, tube: float, x: float, y: float, z: float, m: Material, rot := Vector3.ZERO) -> void:
	var key := "tor%.3f_%.3f" % [r, tube]
	var mesh := _prim(key, func():
		var t := TorusMesh.new(); t.inner_radius = r - tube; t.outer_radius = r + tube
		t.rings = 20; t.ring_segments = 8; return t)
	add_mesh(mesh, Transform3D(Basis.from_euler(rot), Vector3(x, y, z)), m)

func commit() -> ArrayMesh:
	var am := ArrayMesh.new()
	for m in order:
		var st: SurfaceTool = tools[m]
		st.commit(am)
		am.surface_set_material(am.get_surface_count() - 1, m)
	return am

func instance(cast_shadow := true) -> MeshInstance3D:
	var mi := MeshInstance3D.new()
	mi.mesh = commit()
	mi.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_ON if cast_shadow else GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	return mi

## Фюзеляж из сечений-суперэллипсов (порт loft из heli-models.js).
## st: [[z, yc, w, hTop, hBot, n], ...] от носа к хвосту. color_fn(x, y, z, yc) -> Color (цвет вершины).
static func loft(st: Array, segs: int, per_meter: float, color_fn: Callable) -> ArrayMesh:
	var N := st.size()
	var cols: int = st[0].size()
	var rings: Array = []
	for k in N - 1:
		var n := maxi(3, ceili(absf(st[k][0] - st[k + 1][0]) * per_meter))
		for q in n:
			var t := float(q) / n
			var row: Array = []
			for c in cols:
				var p0: float = st[maxi(0, k - 1)][c]; var p1: float = st[k][c]
				var p2: float = st[k + 1][c]; var p3: float = st[mini(N - 1, k + 2)][c]
				var t2 := t * t; var t3 := t2 * t
				row.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3))
			rings.append(row)
	rings.append(st[N - 1].duplicate())
	var st2 := SurfaceTool.new(); st2.begin(Mesh.PRIMITIVE_TRIANGLES)
	var R := rings.size()
	var verts := PackedVector3Array()
	var colors := PackedColorArray()
	for i in R:
		var r: Array = rings[i]
		var z: float = r[0]; var yc: float = r[1]; var w: float = r[2]
		var ht: float = r[3]; var hb: float = r[4]; var nn: float = r[5]
		var e := 2.0 / maxf(1.2, nn)
		for j in segs + 1:
			var a := -PI / 2 + TAU * j / segs
			var c := cos(a); var s := sin(a)
			var x := w / 2 * signf(c) * pow(absf(c), e)
			var y := yc + (ht if s > 0 else hb) * signf(s) * pow(absf(s), e)
			verts.append(Vector3(x, y, z))
			colors.append(color_fn.call(x, y, z, yc))
	var W := segs + 1
	var idx := PackedInt32Array()
	for i in R - 1:
		for j in segs:
			var a := i * W + j; var b := a + 1; var c := a + W; var d := c + 1
			idx.append_array([a, b, c, b, d, c])
	for i in idx:
		st2.set_color(colors[i])
		st2.add_vertex(verts[i])
	st2.index()
	st2.generate_normals()
	return st2.commit()
