//! Private game-mannequin bridge. No Unity poses, substitute physics or downloadable SDK.
use arsa_core::{glam::Vec3, ArsaWorld, BodyProfile, RaycastHit};
mod tuning;
use std::ptr;

const COUNT: usize = 17;
const STEP: f32 = 1. / 60.;
pub struct Lab {
    world: ArsaWorld,
    actor: usize,
    tuning: tuning::Base,
}

impl Lab {
    fn new(scene: i32, auto_get_up: bool) -> Option<Self> {
        let y = match scene {
            0 => 0.05,
            3 => 0.02,
            _ => return None,
        };
        let mut world = ArsaWorld::new();
        world.set_floor_friction(0.75);
        let actor = world.spawn_ragdoll_with_profile(
            Vec3::Y * y,
            BodyProfile {
                height_m: 1.78,
                mass_kg: 75.,
                muscle_ratio: 1.,
            },
        );
        if scene == 3 {
            world.place_obstacle_box(0., -0.52, 0.45, 0.14, 0.16, 35.);
        }
        world.set_all_ragdolls_active(true);
        world.set_all_ragdolls_auto_get_up(auto_get_up);
        let tuning = tuning::Base::new(&world, actor);
        Some(Self {
            world,
            actor,
            tuning,
        })
    }

    fn snapshot(&self, out: &mut [f32]) -> bool {
        if out.len() != COUNT * 7 {
            return false;
        }
        let Some(actor) = self.world.ragdolls.get(self.actor) else {
            return false;
        };
        for (i, &idx) in actor.body_indices.iter().enumerate() {
            let Some(b) = self.world.bodies.get(idx) else {
                return false;
            };
            if b.ragdoll_id != Some(self.actor)
                || b.bone_id != Some(i as u8)
                || !b.position.is_finite()
                || !b.orientation.is_finite()
                || (b.orientation.length_squared() - 1.).abs() > 0.002
            {
                return false;
            }
            let p = b.position;
            let q = b.orientation;
            // Convention: mirror X (positions) and Y/Z (quaternion) to Unity.
            out[7 * i..7 * i + 7].copy_from_slice(&[-p.x, p.y, p.z, q.x, -q.y, -q.z, q.w]);
        }
        true
    }

    fn probe(&self, from: Vec3, to: Vec3) -> Result<(i32, RaycastHit), i32> {
        let delta = to - from;
        let length = delta.length();
        if !from.is_finite() || !to.is_finite() || !length.is_finite() || length <= 0. {
            return Err(-2);
        }
        if length > 100. {
            return Err(-3);
        }
        let hit = self.world.raycast(from, delta / length, length).ok_or(-1)?;
        let body = self.world.bodies.get(hit.body_idx).ok_or(-4)?;
        if body.ragdoll_id != Some(self.actor) {
            return Err(-1);
        }
        let id = body.bone_id.filter(|id| (*id as usize) < COUNT).ok_or(-4)?;
        Ok((id as i32, hit))
    }

    // Verify the bounded ray before ARSA's stock 100 m gestures can modify the world.
    fn apply_contact(
        &mut self,
        from: Vec3,
        to: Vec3,
        strength: f32,
        expected_part: Option<i32>,
    ) -> (i32, Option<Vec3>) {
        if !strength.is_finite() || strength <= 0. {
            return (-2, None);
        }
        if strength > 190. {
            return (-3, None);
        }
        let (id, hit) = match self.probe(from, to) {
            Ok(hit) => hit,
            Err(status) => return (status, None),
        };
        if expected_part.is_some_and(|expected| expected != id) {
            return (-4, None);
        }
        let direction = (to - from).normalize();
        let actual = if expected_part.is_some() {
            self.world.apply_punch(from, direction, strength)
        } else {
            self.world.apply_shove(from, direction, strength)
        };
        match actual {
            Some(actual) if actual.body_idx == hit.body_idx && actual.point.is_finite() => {
                (id, Some(actual.point))
            }
            _ => (-4, None),
        }
    }

    fn contact(&mut self, from: Vec3, to: Vec3, strength: f32) -> (i32, Option<Vec3>) {
        self.apply_contact(from, to, strength, None)
    }

    fn impact_plate(
        &mut self,
        from: Vec3,
        to: Vec3,
        point: Vec3,
        strength: f32,
    ) -> (i32, Option<Vec3>) {
        let ray = to - from;
        let length = ray.length();
        if !from.is_finite()
            || !to.is_finite()
            || !point.is_finite()
            || !length.is_finite()
            || length <= 0.
            || !strength.is_finite()
            || strength <= 0.
        {
            return (-2, None);
        }
        if length > 100. || strength > 190. {
            return (-3, None);
        }
        let direction = ray / length;
        let distance = (point - from).dot(direction);
        if distance < 0.
            || distance > length
            || (from + direction * distance).distance_squared(point) > 0.002_f32.powi(2)
        {
            return (-4, None);
        }
        let Some(ragdoll) = self.world.ragdolls.get(self.actor) else {
            return (-4, None);
        };
        let chest = arsa_core::BoneId::Chest as usize;
        let chest_index = ragdoll.body_indices[chest];
        let pelvis_index = ragdoll.body_indices[arsa_core::BoneId::Pelvis as usize];
        let chest_position = self.world.bodies[chest_index].position;
        let pelvis_position = self.world.bodies[pelvis_index].position;
        // The room queries the actual skinned plate. Bound that point to its owning native body
        // and reject a different native body occluding it before applying the broad impulse.
        if chest_position.distance_squared(point) > 0.38_f32.powi(2) {
            return (-4, None);
        }
        if self
            .world
            .raycast(from, direction, (distance - 0.004).max(0.))
            .is_some_and(|hit| hit.body_idx != chest_index)
        {
            return (-4, None);
        }
        let impulse = direction * strength;
        self.world.wake_ragdoll(self.actor, 2.5);
        self.world
            .apply_impulse_at_point(chest_index, impulse * 0.72, chest_position);
        self.world
            .apply_impulse_at_point(pelvis_index, impulse * 0.28, pelvis_position);
        (chest as i32, Some(point))
    }

    fn begin_grab(&mut self, from: Vec3, to: Vec3) -> (i32, Option<Vec3>) {
        let delta = to - from;
        let length = delta.length();
        if self.world.grab.is_some()
            || !from.is_finite()
            || !to.is_finite()
            || !length.is_finite()
            || length <= 0.
        {
            return (-2, None);
        }
        if length > 100. {
            return (-3, None);
        }
        let Some(hit) = self.world.raycast(from, delta / length, length) else {
            return (-1, None);
        };
        let Some(body) = self.world.bodies.get(hit.body_idx) else {
            return (-4, None);
        };
        if body.ragdoll_id != Some(self.actor) {
            return (-1, None);
        }
        let Some(id) = body.bone_id.filter(|id| (*id as usize) < COUNT) else {
            return (-4, None);
        };
        self.world
            .start_grab(hit.body_idx, hit.local_point, hit.point);
        if self.world.grab.is_none() {
            return (-4, None);
        }
        (id as i32, Some(hit.point))
    }
}

#[no_mangle]
pub extern "C" fn kda_abi() -> u32 {
    0x3160004
}
#[no_mangle]
pub extern "C" fn kda_revision() -> *const std::ffi::c_char {
    b"f93b0d864304123d0ca2f792dc8d5a20e5de368a\0"
        .as_ptr()
        .cast()
}
#[no_mangle]
pub extern "C" fn kda_new(scene: i32, auto_get_up: u8) -> *mut Lab {
    if auto_get_up > 1 {
        return ptr::null_mut();
    }
    Lab::new(scene, auto_get_up == 1)
        .map(|w| Box::into_raw(Box::new(w)))
        .unwrap_or(ptr::null_mut())
}
// Handles are owned exclusively by one managed adapter/session; calls must be serialized.
#[no_mangle]
pub unsafe extern "C" fn kda_free(l: *mut Lab) {
    if !l.is_null() {
        drop(Box::from_raw(l));
    }
}
#[no_mangle]
pub unsafe extern "C" fn kda_step(l: *mut Lab) -> i32 {
    if let Some(w) = l.as_mut() {
        w.flinch();
        w.recovery();
        w.world.step(STEP);
        1
    } else {
        0
    }
}
#[no_mangle]
pub unsafe extern "C" fn kda_read(l: *const Lab, out: *mut f32, n: usize) -> i32 {
    if out.is_null() || n != COUNT * 7 {
        return 0;
    }
    l.as_ref()
        .is_some_and(|w| w.snapshot(std::slice::from_raw_parts_mut(out, n))) as i32
}
#[no_mangle]
pub unsafe extern "C" fn kda_contact(
    l: *mut Lab,
    fx: f32,
    fy: f32,
    fz: f32,
    tx: f32,
    ty: f32,
    tz: f32,
    strength: f32,
    result: *mut f32,
) -> i32 {
    let Some(w) = l.as_mut() else { return -4 };
    if result.is_null() {
        return -4;
    }
    let (id, p) = w.contact(Vec3::new(-fx, fy, fz), Vec3::new(-tx, ty, tz), strength);
    if let Some(p) = p {
        std::slice::from_raw_parts_mut(result, 3).copy_from_slice(&[-p.x, p.y, p.z]);
    }
    id
}

// Read-only query so the room can compare two native worlds before dispatching one action.
#[no_mangle]
pub unsafe extern "C" fn kda_probe(
    l: *const Lab,
    fx: f32,
    fy: f32,
    fz: f32,
    tx: f32,
    ty: f32,
    tz: f32,
    result: *mut f32,
) -> i32 {
    let Some(w) = l.as_ref() else { return -4 };
    if result.is_null() {
        return -4;
    }
    match w.probe(Vec3::new(-fx, fy, fz), Vec3::new(-tx, ty, tz)) {
        Ok((id, hit)) => {
            let p = hit.point;
            std::slice::from_raw_parts_mut(result, 3).copy_from_slice(&[-p.x, p.y, p.z]);
            id
        }
        Err(status) => status,
    }
}

#[no_mangle]
pub unsafe extern "C" fn kda_strike(
    l: *mut Lab,
    fx: f32,
    fy: f32,
    fz: f32,
    tx: f32,
    ty: f32,
    tz: f32,
    strength: f32,
    expected: i32,
    result: *mut f32,
) -> i32 {
    let Some(w) = l.as_mut() else { return -4 };
    if result.is_null() || !(0..COUNT as i32).contains(&expected) {
        return -4;
    }
    let (id, p) = w.apply_contact(
        Vec3::new(-fx, fy, fz),
        Vec3::new(-tx, ty, tz),
        strength,
        Some(expected),
    );
    if let Some(p) = p {
        std::slice::from_raw_parts_mut(result, 3).copy_from_slice(&[-p.x, p.y, p.z]);
    }
    id
}

#[no_mangle]
pub unsafe extern "C" fn kda_plate_impact(
    l: *mut Lab,
    fx: f32,
    fy: f32,
    fz: f32,
    tx: f32,
    ty: f32,
    tz: f32,
    strength: f32,
    expected: i32,
    px: f32,
    py: f32,
    pz: f32,
    result: *mut f32,
) -> i32 {
    let Some(w) = l.as_mut() else { return -4 };
    if result.is_null() || expected != arsa_core::BoneId::Chest as i32 {
        return -4;
    }
    let (id, p) = w.impact_plate(
        Vec3::new(-fx, fy, fz),
        Vec3::new(-tx, ty, tz),
        Vec3::new(-px, py, pz),
        strength,
    );
    if let Some(p) = p {
        std::slice::from_raw_parts_mut(result, 3).copy_from_slice(&[-p.x, p.y, p.z]);
    }
    id
}

// Additive exports. Older builds of the bridge still support the existing shove API.
#[no_mangle]
pub unsafe extern "C" fn kda_begin_grab(
    l: *mut Lab,
    fx: f32,
    fy: f32,
    fz: f32,
    tx: f32,
    ty: f32,
    tz: f32,
    result: *mut f32,
) -> i32 {
    let Some(w) = l.as_mut() else { return -4 };
    if result.is_null() {
        return -4;
    }
    let (id, point) = w.begin_grab(Vec3::new(-fx, fy, fz), Vec3::new(-tx, ty, tz));
    if let Some(p) = point {
        std::slice::from_raw_parts_mut(result, 3).copy_from_slice(&[-p.x, p.y, p.z]);
    }
    id
}

#[no_mangle]
pub unsafe extern "C" fn kda_move_grab(l: *mut Lab, x: f32, y: f32, z: f32) -> i32 {
    let Some(w) = l.as_mut() else { return 0 };
    let target = Vec3::new(-x, y, z);
    if w.world.grab.is_none() || !target.is_finite() {
        return 0;
    }
    w.world.move_grab(target);
    1
}

#[no_mangle]
pub unsafe extern "C" fn kda_end_grab(l: *mut Lab) -> i32 {
    let Some(w) = l.as_mut() else { return 0 };
    if w.world.grab.is_none() {
        return 0;
    }
    w.world.end_grab();
    1
}

#[cfg(test)]
mod tests {
    use super::*;
    use arsa_wasm::ArsaSim;
    fn compare(lab: &Lab, reference: &ArsaSim) -> f32 {
        let mut got = [0.; COUNT * 7];
        assert!(lab.snapshot(&mut got));
        let poses = reference.get_transforms();
        let mut err = 0f32;
        for i in 0..COUNT {
            for j in 0..7 {
                let expected = poses[7 * i + j] * if matches!(j, 0 | 4 | 5) { -1. } else { 1. };
                err = err.max((got[7 * i + j] - expected).abs());
            }
        }
        assert!(err <= 2.0e-5, "native/reference pose mismatch {err}");
        err
    }
    // Exercise the official playground scene-building + shove methods compiled for native;
    // NOT an assertion about the deployed browser build or Unity rendering.
    #[test]
    fn matched_playground_source() {
        for scene in [0, 3] {
            for auto in [false, true] {
                let mut results = Vec::new();
                for _ in 0..2 {
                    let mut lab = Lab::new(scene, auto).unwrap();
                    let mut reference = ArsaSim::new();
                    reference.reset_lab_scene_with_profile(scene as u32, 1.78, 75., 1.);
                    reference.set_active_mode(true);
                    reference.set_auto_get_up(auto);
                    assert_eq!(reference.body_count(), if scene == 0 { 17 } else { 18 });
                    let mut err = compare(&lab, &reference);
                    let mut hit = -1;
                    let mut states = Vec::new();
                    for tick in 0..750 {
                        if tick == 30 {
                            let a = Vec3::new(0., 1.3, 3.);
                            let b = Vec3::new(0., 1.3, -3.);
                            let (id, p) = lab.contact(a, b, 190.);
                            hit = reference.apply_shove(a.x, a.y, a.z, 0., 0., -1., 190.);
                            assert!(hit >= 0 && hit < 17 && p.is_some());
                            assert_eq!(id, hit);
                        }
                        lab.world.step(STEP);
                        reference.step(STEP);
                        err = err.max(compare(&lab, &reference));
                        let state = lab.world.ragdolls[lab.actor].balance.state as u32;
                        assert_eq!(state, reference.get_ragdoll_telemetry()[7] as u32);
                        if tick >= 30 && states.last().map(|e: &(i32, u32)| e.1) != Some(state) {
                            states.push((tick + 1 - 30, state));
                        }
                    }
                    let mut out = [0.; COUNT * 7];
                    assert!(lab.snapshot(&mut out));
                    results.push(out);
                    println!("scene={scene} auto={auto} 750 ticks hit={hit} max_delta={err} transitions={states:?}");
                }
                assert_eq!(results[0], results[1], "fresh-world replay diverged");
            }
        }
    }

    #[test]
    fn rejected_contacts_have_no_effect() {
        let mut a = Lab::new(3, true).unwrap();
        let mut b = Lab::new(3, true).unwrap();
        let from = Vec3::new(0., 1.3, 3.);
        for (to, s, expected) in [
            (Vec3::new(0., 1.3, 2.), 190., -1),
            (from, 190., -2),
            (Vec3::new(0., 1.3, -200.), 190., -3),
            (Vec3::ZERO, 191., -3),
        ] {
            let (r, point) = a.contact(from, to, s);
            assert_eq!(r, expected);
            assert!(point.is_none());
        }
        for _ in 0..30 {
            a.world.step(STEP);
            b.world.step(STEP);
        }
        let (mut first, mut second) = ([0.; COUNT * 7], [0.; COUNT * 7]);
        assert!(a.snapshot(&mut first) && b.snapshot(&mut second));
        assert_eq!(first, second);
    }

    #[test]
    fn strike_requires_the_queried_part_and_keeps_other_worlds_untouched() {
        let mut armored = Lab::new(0, true).unwrap();
        let mut exposed = Lab::new(0, true).unwrap();
        let mut control = Lab::new(0, true).unwrap();
        let chest_from = Vec3::new(0., 1.39, 3.);
        let arm_from = Vec3::new(0.215, 1.05, 3.);
        let chest_to = chest_from - Vec3::Z * 6.;
        let arm_to = arm_from - Vec3::Z * 6.;
        let chest = armored.probe(chest_from, chest_to).unwrap().0;
        let arm = exposed.probe(arm_from, arm_to).unwrap().0;
        assert_eq!(chest, arsa_core::BoneId::Chest as i32);
        assert_eq!(arm, arsa_core::BoneId::LeftForearm as i32);
        assert_eq!(
            armored.apply_contact(chest_from, chest_to, 62., Some(arm)),
            (-4, None)
        );
        armored.world.step(STEP);
        exposed.world.step(STEP);
        control.world.step(STEP);
        let mut a = [0.; COUNT * 7];
        let mut b = [0.; COUNT * 7];
        let mut neutral = [0.; COUNT * 7];
        assert!(
            armored.snapshot(&mut a) && exposed.snapshot(&mut b) && control.snapshot(&mut neutral)
        );
        assert_eq!(a, neutral);
        assert_eq!(b, neutral);
        // The plate edge protrudes in X past the native chest. Its own triangle is hit.
        let edge_from = Vec3::new(0.18, 1.53, 3.);
        let edge_to = edge_from - Vec3::Z * 6.;
        let edge_point = Vec3::new(0.18, 1.53, 0.16);
        assert!(armored.probe(edge_from, edge_to).is_err());
        assert_eq!(
            armored.impact_plate(edge_from, edge_to, edge_point + Vec3::X, 62.),
            (-4, None)
        );
        assert_eq!(
            armored.impact_plate(edge_from, edge_to, edge_point, 62.).0,
            chest
        );
        assert_eq!(
            exposed.apply_contact(arm_from, arm_to, 44., Some(arm)).0,
            arm
        );
        assert!(
            armored.world.bodies[armored.world.ragdolls[0].body_indices[0]]
                .linear_velocity
                .z
                .abs()
                > exposed.world.bodies[exposed.world.ragdolls[0].body_indices[0]]
                    .linear_velocity
                    .z
                    .abs()
        );
        armored.world.step(STEP);
        exposed.world.step(STEP);
        control.world.step(STEP);
        assert!(
            armored.snapshot(&mut a) && exposed.snapshot(&mut b) && control.snapshot(&mut neutral)
        );
        assert_ne!(a, neutral);
        assert_ne!(b, neutral);
        assert_ne!(a, b);
    }

    #[test]
    fn grab_matches_playground_through_release() {
        for scene in [0, 3] {
            let mut lab = Lab::new(scene, true).unwrap();
            let mut reference = ArsaSim::new();
            reference.reset_lab_scene_with_profile(scene as u32, 1.78, 75., 1.);
            reference.set_active_mode(true);
            reference.set_auto_get_up(true);
            let from = Vec3::new(0., 1.3, 3.);
            let miss = Vec3::new(2., 1.3, -3.);
            assert_eq!(lab.begin_grab(miss + Vec3::Z * 6., miss), (-1, None));
            assert_eq!(reference.raycast_and_grab(2., 1.3, 3., 0., 0., -1.), -1);
            assert!(lab.world.grab.is_none());

            let (id, point) = lab.begin_grab(from, Vec3::new(0., 1.3, -3.));
            let reference_id = reference.raycast_and_grab(from.x, from.y, from.z, 0., 0., -1.);
            assert_eq!(id, reference_id);
            assert!(id >= 0 && point.is_some());
            assert_eq!(lab.begin_grab(from, from - Vec3::Z * 6.), (-2, None));
            let grab = lab.world.grab.as_ref().unwrap();
            let start = grab.target_world;
            let body_index = grab.body_idx;
            let body_start = lab.world.bodies[body_index].position;
            assert_eq!(unsafe { kda_move_grab(&mut lab, f32::NAN, 0., 0.) }, 0);
            let mut max_delta = compare(&lab, &reference);
            for step in 1..=60 {
                let target = start + Vec3::new(0.55, 0.8, -0.2) * (step as f32 / 60.);
                // The bridge receives the position in Unity coordinates.
                assert_eq!(
                    unsafe { kda_move_grab(&mut lab, -target.x, target.y, target.z) },
                    1
                );
                reference.move_grab(target.x, target.y, target.z);
                lab.world.step(STEP);
                reference.step(STEP);
                max_delta = max_delta.max(compare(&lab, &reference));
            }
            assert!(lab.world.bodies[body_index].position.y > body_start.y + 0.2);
            assert_eq!(unsafe { kda_end_grab(&mut lab) }, 1);
            reference.end_grab();
            assert!(lab.world.grab.is_none());
            assert_eq!(unsafe { kda_move_grab(&mut lab, 0., 2., 0.) }, 0);
            assert_eq!(unsafe { kda_end_grab(&mut lab) }, 0);
            for _ in 0..60 {
                lab.world.step(STEP);
                reference.step(STEP);
                max_delta = max_delta.max(compare(&lab, &reference));
            }
            println!("grab scene={scene} part={id} held=60 released=60 max_delta={max_delta}");
        }
    }
}
