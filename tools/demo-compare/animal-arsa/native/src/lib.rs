//! Private per-animal ARSA world. Versioned, fixed-shape ABI for QuadrupedNative.
use arsa_core::{glam::{Quat, Vec3}, ArsaWorld, ColliderShape, Joint, JointKind, RigidBody};
use std::{panic::{catch_unwind, AssertUnwindSafe}, ptr, slice};

const N: usize = 14;
const ROW: usize = 13;

fn vec(row: &[f32], i: usize) -> Vec3 {
    Vec3::new(row[i], row[i + 1], row[i + 2])
}

fn build(input: &[f32]) -> Option<ArsaWorld> {
    let mut w = ArsaWorld::new();
    for (id, row) in input.chunks_exact(ROW).enumerate() {
        let parent = if id == 0 { -1 } else if id == 1 || (id - 2) % 3 == 0 { 0 } else { id as i32 - 1 };
        let (mass, center, half, pivot, swing, twist) =
            (row[1], vec(row, 2), vec(row, 5), vec(row, 8), row[11], row[12]);
        if row.iter().any(|v| !v.is_finite() || v.abs() > 40.) || row[0] != parent as f32
            || mass < 0.1 || half.min_element() < 0.01 || half.max_element() > 1.
            || swing <= 0. || twist <= 0. || center.length() > 2. || pivot.length() > 2. {
            return None;
        }
        let mut body = RigidBody::new(center, Quat::IDENTITY, mass, ColliderShape::Box { half_extents: half });
        body.collision_group = 1 << id;
        if parent >= 0 {
            let p = parent as usize;
            // Public joint insertion does not populate the humanoid-only connected_pairs.
            body.collision_mask &= !(1 << p);
            let joint = Joint::new(p, id, pivot - w.bodies[p].position, pivot - center,
                JointKind::Spherical { swing_x_limit: swing, swing_z_limit: swing.min(0.48),
                                       twist_min: -twist, twist_max: twist });
            w.joints.push(joint);
        }
        w.bodies.push(body);
    }
    Some(w)
}

#[no_mangle]
pub extern "C" fn kq_abi() -> i32 { 0x2000e }

// Snapshot of static school geometry. Same 13-float layout as nm_world_set_boxes
// in the respective solver's coordinates, zero velocity.
#[no_mangle]
pub unsafe extern "C" fn kq_set_boxes(w: *mut ArsaWorld, input: *const f32, count: i32) -> i32 {
    let Some(w) = w.as_mut() else { return -1 };
    if !(0..=32).contains(&count) || input.is_null() { return -2; }
    let data = slice::from_raw_parts(input, count as usize * 13);
    catch_unwind(AssertUnwindSafe(|| {
        w.static_boxes.clear();
        for row in data.chunks_exact(13) {
            let q = Quat::from_xyzw(row[3], row[4], row[5], row[6]);
            let half = vec(row, 7);
            if row.iter().any(|v| !v.is_finite()) || (q.length_squared()-1.).abs() > 0.001
                || half.min_element() <= 0. || half.max_element() > 100. { return -3; }
            w.add_static_oriented_box(vec(row, 0), half, q, 0.7, 0.02);
        }
        0
    })).unwrap_or(-4)
}

// Caller owns non-aliased handles, exactly one destroy per creation. Arrays use float counts.
#[no_mangle]
pub unsafe extern "C" fn kq_create(input: *const f32, len: i32) -> *mut ArsaWorld {
    if input.is_null() || len != (N * ROW) as i32 { return ptr::null_mut(); }
    catch_unwind(|| build(slice::from_raw_parts(input, N * ROW)))
        .ok().flatten().map_or(ptr::null_mut(), |w| Box::into_raw(Box::new(w)))
}

#[no_mangle]
pub unsafe extern "C" fn kq_destroy(w: *mut ArsaWorld) {
    if !w.is_null() { drop(Box::from_raw(w)); }
}

#[no_mangle]
pub unsafe extern "C" fn kq_impulse(w: *mut ArsaWorld, i: i32, at: *const f32, force: *const f32) -> i32 {
    let Some(w) = w.as_mut() else { return -1 };
    if at.is_null() || force.is_null() || !(0..N as i32).contains(&i) { return -2; }
    let point = vec(slice::from_raw_parts(at, 3), 0);
    let impulse = vec(slice::from_raw_parts(force, 3), 0);
    if !point.is_finite() || !impulse.is_finite() || impulse.length() > 451. { return -3; }
    catch_unwind(AssertUnwindSafe(|| {
        for b in &mut w.bodies { b.wake_up(); }
        w.apply_impulse_at_point(i as usize, impulse, point);
        0
    })).unwrap_or(-4)
}

#[no_mangle]
pub unsafe extern "C" fn kq_sample(w: *mut ArsaWorld, advance: i32, out: *mut f32, len: i32) -> i32 {
    let Some(w) = w.as_mut() else { return -1 };
    if out.is_null() || len != (N * 7) as i32 || w.bodies.len() != N || w.joints.len() != N - 1 { return -2; }
    catch_unwind(AssertUnwindSafe(|| {
        if advance != 0 {
            // A linked assembly must not let individual props fall asleep at different times.
            for b in &mut w.bodies { b.wake_up(); }
            w.step(1. / 60.);
        }
        let pose = slice::from_raw_parts_mut(out, N * 7);
        for (b, dst) in w.bodies.iter().zip(pose.chunks_exact_mut(7)) {
            dst[..3].copy_from_slice(&b.position.to_array());
            dst[3..].copy_from_slice(&b.orientation.to_array());
        }
        N as i32
    })).unwrap_or(-3)
}
