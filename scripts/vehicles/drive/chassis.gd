extends RigidBody3D
## Водитель и сценарий передают педали и руль одному и тому же телу.
const Spec = preload("spec.gd")
enum Mode { PARK, DRIVER, SCRIPT }
signal impact(point: Vector3, normal: Vector3, impulse: float, sliding: float)
signal bottomed(point: Vector3, speed: float)

class Wheel:
	var hub := Vector3.ZERO
	var point := Vector3.ZERO
	var normal := Vector3.UP
	var heading := Vector3.FORWARD
	var angle := 0.0
	var toe := 0.0 # постоянное отклонение колеса, рад
	var spin := 0.0
	var travel := 0.0
	var load_n := 0.0
	var slip := 0.0
	var slip_ratio := 0.0
	var slip_angle := 0.0
	var surface := 0
	var touching := false
	var speed := 0.0

var spec: Spec
var ground := preload("surfaces.gd").new()
var wheels: Array[Wheel] = []
var mode := Mode.PARK
var steer := 0.0
var gas := 0.0
var brake := 0.0
var hand := false
var gear := 1
var rpm := 850.0
var speed := 0.0
var shift := 0.0
var contacts := 0
var cost_us := 0
var _ray := PhysicsRayQueryParameters3D.new()
var _rest := 0.0
var _hit_delay := 0.0
var _reverse_delay := 0.0
var _pedals := Vector3.ZERO
var _spin_input := 0.0

func configure(data: Spec) -> void:
	spec = data
	mass = spec.kg
	center_of_mass_mode = CENTER_OF_MASS_MODE_CUSTOM
	center_of_mass = spec.com
	collision_layer = 4
	collision_mask = 1 | 2 | 4 | 16
	set_meta("surface", "metal")
	continuous_cd = true
	max_contacts_reported = 8
	linear_damp_mode = DAMP_MODE_REPLACE
	linear_damp = 0.0
	angular_damp_mode = DAMP_MODE_REPLACE
	angular_damp = 0.22
	physics_material_override = PhysicsMaterial.new()
	physics_material_override.friction = 0.38
	var s := spec.size
	_box(Vector3(s.x, 0.66, s.z), Vector3(0, 0.62, 0))
	_box(Vector3(s.x*0.91, s.y-0.95, s.z*0.66), Vector3(0, (s.y+0.95)*0.5, s.z*0.10))
	_ray.exclude = [get_rid()]
	_ray.collision_mask = 1 | 4
	for i in 4: # Порядок модели: ЛП, ЛЗ, ПП, ПЗ
		var w := Wheel.new()
		w.hub = Vector3(spec.tracks[i%2] * (-0.5 if i < 2 else 0.5), spec.radius,
			spec.wheelbase * (-0.5 if i%2 == 0 else 0.5))
		wheels.append(w)
	change_mode(Mode.PARK)

func _ready() -> void:
	set_physics_process(not freeze)

func _box(size: Vector3, offset: Vector3) -> void:
	var cs := CollisionShape3D.new()
	var box := BoxShape3D.new()
	box.size = size
	cs.shape = box
	cs.position = offset
	add_child(cs)

func change_mode(next: Mode) -> void:
	mode = next
	_rest = 0
	_pedals = Vector3.ZERO
	hand = mode == Mode.PARK
	if hand and linear_velocity.length() < 0.015 and angular_velocity.length() < 0.02:
		freeze = true
	else:
		freeze = false
		sleeping = false
	set_physics_process(not freeze)

func command(accelerator: float, stop: float, turn: float, lock: bool) -> void:
	if mode == Mode.PARK: return
	_pedals = Vector3(clampf(accelerator,0,1), clampf(stop,0,1), clampf(turn,-1,1))
	hand = lock
	if sleeping and _pedals != Vector3.ZERO: sleeping = false

func _power(dt: float) -> float:
	var v := absf(speed)
	var limit := deg_to_rad(spec.max_steer) / (1.0 + 0.009*v*v)
	var target := -_pedals.z * limit
	var rate := 2.1 if absf(target) < absf(steer) or target*steer < 0 else 1.33
	steer = move_toward(steer, target, rate * dt / (1.0 + 0.055*v))
	shift = maxf(shift-dt, 0)
	# Переключение направления только через остановку.
	var opposite := _pedals.y if gear > 0 else _pedals.x
	_reverse_delay = _reverse_delay+dt if opposite > 0.12 and v < 0.16 and not hand else 0.0
	if _reverse_delay > 0.36:
		gear = -1 if gear > 0 else 1
		_reverse_delay = 0
		shift = 0.24
	brake = _pedals.y if gear > 0 else _pedals.x
	if mode == Mode.PARK: brake = 1
	gas = move_toward(gas, (_pedals.x if gear > 0 else _pedals.y) if brake < 0.01 else 0.0, dt*4.4)
	var factor := spec.final_drive*spec.transfer
	var ratio := (spec.reverse if gear < 0 else spec.gears[gear-1])*factor
	var shaft := v * 60.0 / (TAU*spec.radius)
	if gear > 0 and shift <= 0:
		if gear < spec.gears.size() and shaft*ratio > 3050+1700*gas:
			gear += 1
			shift = 0.42
		elif gear > 1 and shaft*ratio < 1350+420*gas and shaft*factor*spec.gears[gear-2] < 3550:
			gear -= 1
			shift = 0.36
	var clutch := 1.0-smoothstep(0,0.28,shift)
	var desired := maxf(850+gas*800, shaft*ratio+_spin_input)
	rpm = move_toward(rpm, minf(6100,desired), dt*7200)
	var drag := spec.engine_brake * (1.0-gas) * smoothstep(1,3,v) * signf(speed)
	return (spec.nm(rpm)*gas*signi(gear)-drag)*ratio*spec.efficiency*clutch/spec.radius

func _contact(w: Wheel, space: PhysicsDirectSpaceState3D, up: Vector3, dt: float) -> void:
	var center := global_transform*w.hub
	var side := w.heading.cross(up)
	var best := -spec.droop
	var r := spec.radius
	w.touching = false
	# Огибающая профиля шины. Впереди и сзади вычитаем высоту дуги,
	# на плечах учитываем скругление боковины.
	for i in 7:
		var t: float = [0.0,0.39,-0.39,0.74,-0.74,0.0,0.0][i]
		var offset := w.heading*r*t
		var lift := r*(1.0-sqrt(1.0-t*t))
		if i >= 5:
			offset = side * spec.half_width * (1 if i == 5 else -1)
			lift = 0.018
		_ray.from = center+offset+up*0.16
		_ray.to = center+offset-up*(r+spec.droop-lift)
		var hit := space.intersect_ray(_ray)
		if hit.is_empty() or hit.normal.dot(up) < 0.45: continue
		var x: float = r - (center-hit.position).dot(up) - lift
		if x <= best: continue
		best = x
		w.touching = true
		w.normal = hit.normal
		w.point = hit.position
	# Вертикальная стенка у боковины, в т.ч. низкий бордюр.
	var shoulder := center + up*(w.travel-r*0.72)
	var out := side*signf(w.hub.x)
	_ray.from = shoulder
	_ray.to = shoulder+out*spec.half_width
	var edge := space.intersect_ray(_ray)
	if not edge.is_empty() and edge.normal.dot(out) < -0.6:
		var depth := spec.half_width-shoulder.distance_to(edge.position)
		var push := clampf(depth*46000+_velocity(edge.position).dot(out)*1500, 0, mass*4)
		apply_force(edge.normal*push, edge.position-global_position)
	var old := w.travel
	w.travel = clampf(best,-spec.droop,spec.bump)
	w.load_n = 0
	if not w.touching: return
	w.surface = ground.sample(w.point)
	var axle := int(w.hub.z > 0)
	var rate := clampf((w.travel-old)/dt, -1.8, 2.5)
	var preload_n := mass*9.8*0.5*(0.5+signf(w.hub.z)*spec.com.z/spec.wheelbase)
	var stop := maxf(0,best-spec.bump*0.82)
	w.load_n = preload_n+spec.spring[axle]*w.travel+stop*spec.bump_stop
	w.load_n += rate*(spec.compression if rate>0 else spec.rebound)
	if w.travel > spec.bump*0.8 and old <= spec.bump*0.8 and rate > 0.7:
		bottomed.emit(w.point,rate)

func _velocity(point: Vector3) -> Vector3:
	return linear_velocity + angular_velocity.cross(point-global_transform*spec.com)

func _tyre(w: Wheel, opposite: Wheel, power: float, dt: float) -> void:
	if not w.touching:
		w.slip = 0
		w.slip_ratio = 0
		w.slip_angle = 0
		w.spin -= w.speed*dt/spec.radius
		return
	var front := w.hub.z < 0
	var bar := spec.antiroll[int(not front)]*(w.travel-opposite.travel)
	w.load_n = clampf(w.load_n+bar,0,mass*12.0)
	var f := w.heading.slide(w.normal).normalized()
	var side := f.cross(w.normal)
	var vel := _velocity(w.point)
	var vx := vel.dot(f)
	var vy := vel.dot(side)
	var share := spec.front_share if front else 1.0-spec.front_share
	var drive := power*share*0.5
	var stopping := brake*spec.brakes*(spec.bias if front else 1.0-spec.bias)*0.5
	if hand and not front: stopping += spec.handbrake*0.5
	var hold := hand or brake > 0.01 or (gas < 0.01 and absf(speed)<0.28)
	if hold and absf(speed)<0.28: stopping = maxf(stopping,mass*1.6)
	var limit := maxf(1,w.load_n*spec.grip[w.surface])
	var rolling := spec.rolling[w.surface]*w.load_n
	# Вблизи нуля ограничиваем силу импульсом остановки, компенсируем уклон.
	var normal_mass := mass/maxi(contacts,1)
	var gravity := Vector3.DOWN*9.8*normal_mass
	var stop_force := vx*normal_mass*0.38/dt + gravity.dot(f)
	var longitudinal := drive-clampf(stop_force,-stopping-rolling,stopping+rolling)
	var corner := spec.corner_stiffness*limit/maxf(2.0,absf(vx))
	var lateral := -vy*minf(normal_mass*0.30/dt,corner)-gravity.dot(side)*clampf(1.0-absf(vx),0,1)
	var demand := Vector2(longitudinal,lateral)
	var usage := demand.length()/limit
	var cap := limit*lerpf(1,spec.slide,smoothstep(1.0,2.8,usage))
	var force := demand.limit_length(cap)
	w.slip = maxf(0,usage-0.85)
	var spin := clampf((longitudinal-force.x)/limit,-1,1)
	w.speed = vx+spin*minf(9,absf(vx)+gas*4)
	if hand and not front: w.speed = 0
	w.slip_ratio = (w.speed-vx)/maxf(0.8,maxf(absf(vx),absf(w.speed)))
	w.slip_angle = atan2(vy,maxf(0.8,absf(vx)))
	_spin_input += absf(w.speed-vx)*share*60.0*gas
	apply_force(w.normal*w.load_n + f*force.x + side*force.y, w.point-global_position)
	w.spin = wrapf(w.spin-w.speed*dt/spec.radius,-PI,PI)

func _physics_process(dt: float) -> void:
	if sleeping and mode != Mode.PARK:
		cost_us = 0
		return
	var start := Time.get_ticks_usec()
	var space := get_world_3d().direct_space_state
	speed = -linear_velocity.dot(global_basis.z)
	var drive := _power(dt)
	_spin_input = 0
	contacts = 0
	for w in wheels:
		w.angle = 0
		if w.hub.z < 0 and absf(steer)>0.0001:
			w.angle = atan(spec.wheelbase/(spec.wheelbase/tan(steer)+w.hub.x))
		w.angle += w.toe
		w.heading = -global_basis.rotated(global_basis.y,w.angle).z
		_contact(w,space,global_basis.y,dt)
		contacts += int(w.touching)
	for i in 4:
		_tyre(wheels[i],wheels[i^2],drive,dt)
	apply_central_force(-linear_velocity*linear_velocity.length()*0.63)
	_hit_delay = maxf(0,_hit_delay-dt)
	var idle := _pedals == Vector3.ZERO and gas == 0 and absf(steer)<0.001
	if idle and contacts >= 3 and linear_velocity.length()<0.015 and angular_velocity.length()<0.02:
		_rest += dt
		if _rest > 0.5:
			if mode == Mode.PARK:
				freeze = true
				set_physics_process(false)
			elif contacts == 4:
				sleeping = true
	else: _rest = 0
	cost_us = Time.get_ticks_usec()-start

func _integrate_forces(state: PhysicsDirectBodyState3D) -> void:
	if state.get_contact_count() == 0: return
	# В Jolt положение и нормаль контакта возвращаются в мировых координатах.
	# Собираем импульсы за один шаг отдельно для левой и правой стороны.
	var local := state.transform.affine_inverse()
	var delta := Vector2.ZERO
	for i in state.get_contact_count():
		var point := state.get_contact_local_position(i)
		var n := state.get_contact_local_normal(i)
		var impulse := state.get_contact_impulse(i)
		var normal_dv := absf(impulse.dot(n))/mass
		if normal_dv > 0.0:
			delta += front_impact(local*point,local.basis*n,normal_dv)
		# Пауза между звуками не должна скрывать следующий физический удар.
		if _hit_delay > 0: continue
		var v := state.get_contact_local_velocity_at_position(i)-state.get_contact_collider_velocity_at_position(i)
		if impulse.length() < 30 and v.slide(n).length() < 1.5: continue
		impact.emit(point,n,impulse.length(),v.slide(n).length())
		_hit_delay = 0.16
	for side in 2:
		var amount := smoothstep(spec.toe_threshold,spec.toe_severe,delta[side])
		if amount <= 0: continue
		var w := wheels[side*2]
		var limit := deg_to_rad(spec.toe_limit_deg)
		w.toe = -signf(w.hub.x)*minf(limit,absf(w.toe)+amount*limit)

func front_impact(point: Vector3, normal: Vector3, normal_dv: float) -> Vector2:
	# Удар в угол бампера или в крыло передаётся ближайшей ступице.
	# Центральный контакт, крыша и вертикальная нагрузка не гнут тягу.
	var side := int(point.x > 0)
	var hub := wheels[side*2].hub
	var offset := (point-hub).abs()
	var lateral := smoothstep(0.25,0.82,absf(point.x/hub.x))
	var along := 1.0-smoothstep(0.65,1.1,offset.z)
	var height := 1.0-smoothstep(0.42,0.97,offset.y)
	var horizontal := Vector2(normal.x,normal.z).length()
	var result := Vector2.ZERO
	result[side] = normal_dv*lateral*along*height*horizontal
	return result
