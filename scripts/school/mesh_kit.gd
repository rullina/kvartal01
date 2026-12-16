class_name SchoolMeshKit
extends RefCounted
## Сборщик мешей из боксов с цветом вершин (мебель, рамы, лестницы).
## UV в метрах, чтобы процедурные текстуры не тянулись.

var st := SurfaceTool.new()
var empty := true

func _init() -> void:
	st.begin(Mesh.PRIMITIVE_TRIANGLES)

const _F := [
	[Vector3(1, 0, 0), Vector3(0, 0, -1), Vector3(0, 1, 0)],
	[Vector3(-1, 0, 0), Vector3(0, 0, 1), Vector3(0, 1, 0)],
	[Vector3(0, 1, 0), Vector3(1, 0, 0), Vector3(0, 0, -1)],
	[Vector3(0, -1, 0), Vector3(1, 0, 0), Vector3(0, 0, 1)],
	[Vector3(0, 0, 1), Vector3(1, 0, 0), Vector3(0, 1, 0)],
	[Vector3(0, 0, -1), Vector3(-1, 0, 0), Vector3(0, 1, 0)],
]

## Бокс: центр, размер, цвет, необязательный базис (поворот) и пропуск граней (битовая маска по _F).
func box(c: Vector3, s: Vector3, col: Color, b := Basis(), skip := 0) -> void:
	var h := s * 0.5
	for fi in 6:
		if skip & (1 << fi): continue
		var f: Array = _F[fi]
		var n: Vector3 = f[0]; var u: Vector3 = f[1]; var v: Vector3 = f[2]
		var hn: float = abs(n.dot(h)); var hu: float = abs(u.dot(h)); var hv: float = abs(v.dot(h))
		var cen: Vector3 = n * hn
		var p := [cen - u * hu - v * hv, cen + u * hu - v * hv, cen + u * hu + v * hv, cen - u * hu + v * hv]
		var uv := [Vector2(0, hv * 2), Vector2(hu * 2, hv * 2), Vector2(hu * 2, 0), Vector2(0, 0)]
		var wn: Vector3 = (b * n).normalized()
		for k in [0, 2, 1, 0, 3, 2]:
			st.set_color(col); st.set_normal(wn); st.set_uv(uv[k])
			st.add_vertex(c + b * (p[k] as Vector3))
	empty = false

## Цилиндр/труба между двумя точками (n граней).
func rod(a: Vector3, b: Vector3, r: float, col: Color, n := 8) -> void:
	var d := b - a
	var len := d.length()
	if len < 0.0001: return
	var z := d / len
	var x := z.cross(Vector3.UP if abs(z.y) < 0.95 else Vector3.RIGHT).normalized()
	var y := z.cross(x)
	for i in n:
		var a0 := TAU * i / n; var a1 := TAU * (i + 1) / n
		var n0 := x * cos(a0) + y * sin(a0); var n1 := x * cos(a1) + y * sin(a1)
		var q := [a + n0 * r, a + n1 * r, b + n1 * r, b + n0 * r]
		var nn := [n0, n1, n1, n0]
		for k in [0, 2, 1, 0, 3, 2]:
			st.set_color(col); st.set_normal(nn[k]); st.set_uv(Vector2(float(i) / n, 0))
			st.add_vertex(q[k])
	empty = false

## Плоский прямоугольник (одна сторона): центр, оси u/v (полуразмеры), цвет.
func quad(c: Vector3, u: Vector3, v: Vector3, col: Color) -> void:
	var nrm := u.cross(v).normalized()
	var p := [c - u - v, c + u - v, c + u + v, c - u + v]
	var uv := [Vector2(0, 1), Vector2(1, 1), Vector2(1, 0), Vector2(0, 0)]
	for k in [0, 2, 1, 0, 3, 2]:
		st.set_color(col); st.set_normal(nrm); st.set_uv(uv[k]); st.add_vertex(p[k])
	empty = false

func commit(mat: Material = null) -> ArrayMesh:
	if empty: return null
	st.index()
	var m := st.commit()
	if mat: m.surface_set_material(0, mat)
	return m
