extends SceneTree
# Offline extraction only. The runtime has no Godot dependency.
# Run on an imported project with the paths below, specifying an absolute output file.
const DIR := "res://assets/characters/"
const CLIPS := [
    "rb/m_idle_look_around_01",
    "cb/walk_forward",
    "cb/run_forward",
    "rb/m_crouch_idle",
    "cb/ar_aim",
]
const DISPLAY := AABB(Vector3(-0.2, 0.04, -0.32), Vector3(0.45, 0.3, 0.22))
var dst: FileAccess
var sk: Skeleton3D

func _initialize():
    call_deferred("export_rig")

func text(value: String):
    dst.store_pascal_string(value)

func v3(v: Vector3):
    dst.store_float(v.x)
    dst.store_float(v.y)
    dst.store_float(v.z)

func joint(t: Transform3D, root_joint: bool):
    # Source faces +Z, left is +X. Flip world X but local Z (keep long axis X).
    var b := Basis.FLIP_X if root_joint else Basis.FLIP_Z
    var q := (b * t.basis * Basis.FLIP_Z).orthonormalized().get_rotation_quaternion()
    v3(b * t.origin)
    v3(Vector3(q.x, q.y, q.z))
    dst.store_float(q.w)

func export_rig():
    dst = FileAccess.open(OS.get_cmdline_user_args()[0], FileAccess.WRITE)
    var human = load(DIR+"Police_Male_02/Police_Male_02.fbx").instantiate()
    var weapon = load(DIR+"weapons/swat_rifle.glb").instantiate()
    root.add_child(human)
    root.add_child(weapon)
    sk = human.get_node("Skeleton3D")
    text("D2.1")
    dst.store_32(sk.get_bone_count())
    for i in sk.get_bone_count():
        var p := sk.get_bone_parent(i)
        assert(p < i)
        text(sk.get_bone_name(i))
        dst.store_32(p)
        joint(sk.get_bone_rest(i), p < 0)

    var body: MeshInstance3D = sk.find_children("*","MeshInstance3D",true,false)[0]
    var joints := PackedInt32Array()
    var bind := Transform3D()
    for i in body.skin.get_bind_count():
        var id := sk.find_bone(body.skin.get_bind_name(i))
        assert(id >= 0)
        joints.append(id)
        var frame := sk.get_bone_global_rest(id) * body.skin.get_bind_pose(i)
        if i == 0: bind = frame
        # The FBX vertex stream is Z-up. All inverse binds supply the same mesh frame.
        assert(frame.origin.distance_to(bind.origin) < 0.0001)
        assert(frame.basis.get_rotation_quaternion().angle_to(bind.basis.get_rotation_quaternion()) < 0.002)
    bind = Transform3D(Basis.FLIP_X) * bind
    dst.store_32(body.mesh.get_surface_count())
    for i in body.mesh.get_surface_count():
        surface(body.mesh, i, bind, joints)

    # weapon_prop.gd: GLB axes, display stand exclusion, fit length and hand offset.
    var gun := Basis(Vector3(0,0,-1),Vector3.RIGHT,Vector3.UP)
    var parts = weapon.find_children("*","MeshInstance3D",true,false)
    var box := AABB()
    for part in parts:
        var arr = part.mesh.surface_get_arrays(0)
        for id in kept(arr):
            box = box.expand(gun * arr[Mesh.ARRAY_VERTEX][id])
    var scale := 0.86 / box.size.z
    var fit := Transform3D(gun.scaled(Vector3.ONE * scale), Vector3(0,-0.06,0.19) - scale * box.get_center())
    dst.store_32(parts.size())
    for part in parts:
        surface(part.mesh,0,fit,PackedInt32Array())

    var player: AnimationPlayer = human.get_node("AnimationPlayer")
    player.callback_mode_process = AnimationMixer.ANIMATION_CALLBACK_MODE_PROCESS_MANUAL
    player.add_animation_library("rb", load(DIR+"anims/rocketbox_anims.res"))
    player.add_animation_library("cb", load(DIR+"anims/rocketbox_combat.res"))
    dst.store_32(CLIPS.size())
    for key: String in CLIPS:
        var clip := key.get_slice("/", 1)
        var motion := player.get_animation(key)
        var frames := roundi(motion.length * 30)
        text(clip)
        dst.store_float(motion.length)
        dst.store_float(motion.get_meta("speed", 0.0) * motion.length)
        dst.store_32(frames + 1)
        print(clip, " frames=", frames + 1, " length=", motion.length)
        player.stop()
        sk.reset_bone_poses()
        player.play(key)
        for f in range(frames + 1):
            player.seek(motion.length * (f % frames) / frames, true)
            for i in sk.get_bone_count():
                joint(sk.get_bone_pose(i), sk.get_bone_parent(i) < 0)
    print("Baked ",sk.get_bone_count()," bones, ",dst.get_length()," bytes")
    dst.close()
    quit()

func kept(arr: Array) -> PackedInt32Array:
    var v: PackedVector3Array = arr[Mesh.ARRAY_VERTEX]
    var indices: PackedInt32Array = arr[Mesh.ARRAY_INDEX]
    var result := PackedInt32Array()
    for j in range(0, indices.size(), 3):
        var centroid := (v[indices[j]] + v[indices[j+1]] + v[indices[j+2]]) / 3.0
        if not DISPLAY.has_point(centroid):
            result.append_array(indices.slice(j, j+3))
    return result

func surface(mesh: Mesh, slot: int, frame: Transform3D, bones: PackedInt32Array):
    var a := mesh.surface_get_arrays(slot)
    var label := mesh.surface_get_material(slot).resource_name
    text(label)
    var indices: PackedInt32Array = a[Mesh.ARRAY_INDEX] if bones.size() else kept(a)
    var compact := {}
    for i in indices:
        if not compact.has(i): compact[i] = compact.size()
    print(label, " vertices=",compact.size(), " triangles=",indices.size()/3,
        " removed=",(a[Mesh.ARRAY_INDEX].size() - indices.size())/3)
    dst.store_32(compact.size())
    for i in compact:
        v3(frame * a[Mesh.ARRAY_VERTEX][i])
        v3((frame.basis * a[Mesh.ARRAY_NORMAL][i]).normalized())
        var uv: Vector2 = a[Mesh.ARRAY_TEX_UV][i]
        dst.store_float(uv.x)
        dst.store_float(1 - uv.y)
        if bones.size():
            assert(a[Mesh.ARRAY_WEIGHTS].size() == 4 * a[Mesh.ARRAY_VERTEX].size())
            for j in range(i*4,i*4+4):
                dst.store_32(bones[a[Mesh.ARRAY_BONES][j]])
                dst.store_float(a[Mesh.ARRAY_WEIGHTS][j])
    dst.store_32(indices.size())
    for i in indices: dst.store_32(compact[i])
