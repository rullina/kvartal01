	# Inserted directly after save_png, following the same frame_post_draw.
	var cam203 := get_viewport().get_camera_3d()
	var t203 := cam203.get_camera_transform()
	var record := {
		"id":p.id, "size":[SIZE.x,SIZE.y], "inputFeet":vec203(p.pos),
		"viewport":[get_viewport().get_visible_rect().size.x,get_viewport().get_visible_rect().size.y],
		"yaw":p.yaw, "pitch":p.pitch, "feet":vec203(player.global_position),
		"pose":pose203(t203), "global":pose203(cam203.global_transform),
		"fov":cam203.fov, "nearClip":cam203.near, "farClip":cam203.far,
		"keepAspect":cam203.keep_aspect, "lights":school.light_level,
		"cameraPath":str(cam203.get_path()), "targets":[]
	}
	for point: Vector3 in [Vector3(-4.35,6.22,6.141),Vector3(1.5,5.5,6),Vector3(-7.558,6.18,7.6)]:
		var xy := cam203.unproject_position(point) * Vector2(SIZE) / get_viewport().get_visible_rect().size
		record.targets.append({"point":vec203(point),"pixel":[xy.x,xy.y],"behind":cam203.is_position_behind(point)})
	var stream := FileAccess.open(out+"/"+p.id+".json",FileAccess.WRITE)
	stream.store_string(JSON.stringify(record,"  ",true,true))
	stream.close()
