extends Node3D
## Два переносных кофра выездной редакции. Все координаты относительно машины.
var van: Node3D
var bird: Node3D
var small := Node3D.new()
var large := Node3D.new()
var palm := Node3D.new()
var fore := Node3D.new()
var fingers: Array[Node3D] = []
const LEFT := Vector3(-0.317,1.038,1.536)
const RIGHT := Vector3(0.285,1.128,1.495)
var attached := false
var grip_offset := Vector3.ZERO
var tapped := false
var landed := false

func setup(v: Node3D, y: Node3D) -> void:
	van = v
	bird = y
	van.body.add_child(self)
	_case(small,0.464,0.29,"01    ЗВУК","314653","ffb551")
	_case(large,0.592,0.38,"02    ЭФИР","384042","d6e1df")
	_glove()
	reset_scene()

func _case(root: Node3D, width: float, height: float, title: String, color: String, stripe: String) -> void:
	add_child(root)
	root.name = "Case01" if root==small else "Case02"
	var y := -0.081-height*0.5
	van.box(root,Vector3(0,y,0),Vector3(width,height,0.205),color)
	for side in [-1.0,1.0]:
		van.box(root,Vector3(0,y+side*(height*0.5-0.016),0),Vector3(width+0.008,0.031,0.219),"191e24")
		van.box(root,Vector3(side*0.083,-0.044,0),Vector3(0.025,0.085,0.03),"22282b")
		van.box(root,Vector3(side*(width*0.5-0.025),y,0),Vector3(0.032,height,0.218),"21282c")
		van.box(root,Vector3(side*(width*0.5-0.073),-0.108,0.11),Vector3(0.044,0.054,0.018),"989c94")
	van.box(root,Vector3.ZERO,Vector3(0.185,0.029,0.034),"373e40")
	van.box(root,Vector3(0,y,0.107),Vector3(width*0.68,0.083,0.008),stripe)
	var l := Label3D.new()
	l.text = title
	l.font_size = 68
	l.pixel_size = 0.00077
	l.outline_size = 0
	l.modulate = Color("161a20")
	l.position = Vector3(0,y,0.113)
	root.add_child(l)

func _round(parent: Node, p: Vector3, size: Vector3, col: String) -> MeshInstance3D:
	var m := SphereMesh.new()
	m.height = size.y
	m.radius = size.y*0.5
	m.radial_segments = 12
	m.rings = 6
	var n: MeshInstance3D = van.part(parent,m,p,col)
	n.scale = Vector3(size.x/size.y,1,size.z/size.y)
	return n

func _glove() -> void:
	add_child(palm)
	add_child(fore)
	var cloth := "3e4643"
	var leather := "433930"
	_round(palm,Vector3(0,0.041,0.034),Vector3(0.124,0.078,0.13),leather)
	_round(palm,Vector3(0.052,0.012,0.018),Vector3(0.041,0.052,0.095),leather).rotation.y = -0.58
	for i in 4:
		var f := Node3D.new()
		palm.add_child(f)
		fingers.append(f)
		f.position = Vector3(-0.043+i*0.027,0.044,-0.014)
		_round(f,Vector3(0,-0.025,-0.011),Vector3(0.029,0.074,0.034),leather)
		_round(f,Vector3(0,-0.055,0.001),Vector3(0.027,0.035,0.053),leather)
	var m := CylinderMesh.new()
	m.height = 1.0
	m.top_radius = 0.068
	m.bottom_radius = 0.048
	m.radial_segments = 14
	van.part(fore,m,Vector3(0,0.5,0),cloth)
	_round(fore,Vector3(0,0.07,0),Vector3(0.113,0.15,0.108),"242d2d")

func reset_scene() -> void:
	for box in [small,large]:
		box.rotation = Vector3.ZERO
		box.show()
	small.position = LEFT
	large.position = RIGHT
	palm.hide()
	fore.hide()
	attached = false
	tapped = false
	landed = false
	bird.pose_l_k = 0
	bird.crouch = 0
	bird.set_process(true)

func lift(t: float, dt: float) -> void:
	bird.show()
	bird.set_process(false)
	var hop := smoothstep(0.03,0.75,t)
	var reach := smoothstep(0.7,1.29,t)
	var pull := smoothstep(1.33,2.09,t)
	var down := smoothstep(2.11,2.78,t)
	bird.global_position = to_global(Vector3(-1.1+0.45*hop-0.41*down,0.53*hop+0.31*sin(hop*PI)-0.53*down+0.22*sin(down*PI),2.24-0.34*hop+0.36*pull+0.57*down))
	bird.target_yaw = PI-0.21*(1-hop)+1.32*down
	bird.rotation.y = bird.target_yaw
	bird.pose_l_k = reach
	bird.pose_l = Vector3(-1.29-0.38*pull+1.23*down,0,0.02)
	bird.crouch = 0.11*sin(PI*reach)+0.13*sin(PI*pull)+0.22*sin(PI*down)
	bird._process(dt)
	var tip := to_local(bird.hand_l.global_position)
	if t>=1.29:
		if not attached:
			grip_offset = LEFT-tip
			attached = true
			Sfx.play("fence",-21)
		small.position = tip+grip_offset*(1-pull)
		small.rotation = Vector3(-0.16*sin(pull*PI)+0.13*sin(down*PI),1.32*down,0.08*sin(pull*TAU))
	if t>=2.74 and not landed:
		landed = true
		Sfx.play("land",-14)
	var extend := smoothstep(1.74,2.72,t)
	var hold := smoothstep(2.65,2.97,t)
	var heft := smoothstep(2.95,3.83,t)
	var lower := smoothstep(3.83,4.57,t)
	if hold>0.8 and not tapped:
		tapped = true
		Sfx.play("metal",-20)
	large.position = RIGHT+Vector3(0.085*heft+0.35*lower,0.105*sin(heft*PI)-0.043*heft-0.54*lower,0.83*heft+0.48*lower)
	large.rotation = Vector3(0.104*sin(heft*TAU),-0.28*heft,0.09*sin(heft*PI)-0.18*lower)
	palm.visible = t>=1.74
	fore.visible = palm.visible
	palm.position = Vector3(0.52,0.72,2.85).lerp(large.position,extend)+Vector3(0,0.254*sin(extend*PI),0)
	palm.rotation = large.rotation+Vector3(0.42*(1-extend),0.15*(1-extend),0)
	for i in 4: fingers[i].rotation.x = (1.07+0.047*i)*(1-hold)
	fore.position = palm.position+palm.basis*Vector3(0,0.04,0.077)
	var axis := Vector3(0.55+0.22*heft,0.76-0.37*lower,2.9+0.42*heft)-fore.position
	fore.basis = Basis(Quaternion(Vector3.UP,axis.normalized()))*Basis.from_scale(Vector3(1,axis.length(),1))
