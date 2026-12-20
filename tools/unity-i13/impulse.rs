
// I-13: one resolved host contact, no second ray or implicit damage.
#[no_mangle]
pub unsafe extern "C" fn kv_impulse(h: *mut ArsaWorldHandle, i: usize,
    x:f32,y:f32,z:f32, fx:f32,fy:f32,fz:f32) -> i32 {
    let Some(h) = h.as_mut() else { return -1 };
    if i>=17 || i>=h.world.bodies.len() {return -1}
    h.world.apply_impulse_at_point(i,Vec3::new(fx,fy,fz),Vec3::new(x,y,z));
    0
}

// I-13: refresh the two kinematic surfaces in this dedicated world.
#[no_mangle]
pub unsafe extern "C" fn kv_car(h:*mut ArsaWorldHandle, boxes:*const f32) -> i32 {
    let Some(h)=h.as_mut() else { return -1 };
    h.world.static_boxes.clear();
    if boxes.is_null(){return 0}
    for i in [0,13]{
        let p=std::slice::from_raw_parts(boxes.add(i),13);
        h.world.add_static_oriented_box(Vec3::new(p[0],p[1],-p[2]), Vec3::new(p[7],p[8],p[9]),
            Quat::from_xyzw(-p[3],-p[4],p[5],p[6]),0.2,0.);
    }
    0
}
