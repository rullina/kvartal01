extends SceneTree
## godot --headless --fixed-fps 60 -s res://tests/room_sound.gd
var errors := 0
func _initialize():
	run.call_deferred()
func check(ok: bool, label: String):
	if not ok: errors+=1
	print("[room_sound] ",label," ",ok)
func run():
	var cam := Camera3D.new()
	root.add_child(cam)
	cam.global_position = Vector3(-7.21,6.31,9.67)
	cam.look_at(Vector3(-1.4,5.59,9.79))
	var fx = load("res://scripts/arrival/room_sound.gd").new()
	root.add_child(fx)
	fx.setup()
	fx.setup()
	check(fx.get_child_count()==16,"pool setup")
	fx.play_evacuation()
	check(fx._events.size()==243,"cue count")
	check(fx._active.size()==1,"relay")
	for i in 62: await process_frame
	fx.reset_scene()
	check(not fx.is_processing() and fx._active.is_empty() and fx._events.is_empty(),"clean reset")
	var silent := true
	for p in fx.get_children():
		if p.stream!=null or p.playing: silent=false
	check(silent,"all voices stopped")
	var crowd
	var school
	if "--with-crowd" in OS.get_cmdline_user_args():
		school=load("res://scenes/school/school_interior.tscn").instantiate()
		root.add_child(school)
		crowd=load("res://scripts/arrival/audience.gd").new()
		root.add_child(crowd)
		crowd.build(school,"203")
		fx.setup(crowd)
		crowd.evacuate()
	var bound := 0
	var levels := "--levels" in OS.get_cmdline_user_args()
	var rec := AudioEffectRecord.new()
	if levels:
		rec.format = AudioStreamWAV.FORMAT_16_BITS
		AudioServer.add_bus_effect(0,rec)
		rec.set_recording_active(true)
	fx.play_evacuation()
	var peak := 0
	var total := 0
	var voices := {}
	for i in 1300:
		if crowd:
			crowd.animate(fx.get_process_delta_time())
			bound = maxi(bound,fx._footsteps.size())
			if fx._time>4.0:
				cam.global_position = Vector3(4,6.35,3.5)
				cam.look_at(Vector3(-7,5.5,4.9))
		await process_frame
		if not fx.is_processing(): break
		peak = maxi(peak,fx._active.size())
		total = maxi(total,fx._cursor)
		for event in fx._active:
			if event.clip.begins_with("scream"): voices[event.clip]=true
	print("[room_sound] peak=",peak," events=",total)
	check(peak>2 and peak<16 and voices.size()==5,"voice count and simultaneous cap")
	check(not fx.is_processing() and fx._active.is_empty(),"natural stop")
	if levels:
		rec.set_recording_active(false)
		var wav := rec.get_recording()
		var samples := wav.data
		var peak_sample := 0.0
		var heads := PackedFloat64Array()
		var rms := 0.0
		for i in range(0,samples.size(),2):
			var x := samples.decode_s16(i)/32768.0
			peak_sample = maxf(peak_sample,absf(x))
			rms += x*x
			if (i+2)%(4*wav.mix_rate)==0:
				heads.append(snappedf(linear_to_db(sqrt(rms/(2.0*wav.mix_rate))),0.1))
				rms=0.0
		print("[room_sound] RMS dB per second ",heads," peak dB ",linear_to_db(peak_sample))
		check(peak_sample>0.01 and peak_sample<0.75,"peak headroom")
		AudioServer.remove_bus_effect(0,AudioServer.get_bus_effect_count(0)-1)
	if crowd:
		check(bound>=12,"step sources follow visible actors, %d tracks"%bound)
		crowd.queue_free()
		school.queue_free()
	fx.play_evacuation(1.0)
	for i in 80: await process_frame
	check(not fx.is_processing(),"custom duration")
	fx.queue_free()
	cam.queue_free()
	for i in 10: await process_frame
	print("[room_sound] failures=",errors)
	quit(errors)
