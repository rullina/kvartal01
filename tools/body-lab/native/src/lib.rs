//! P2.1 ABI. Unity coordinates in metres, impulses in N s. ARSA mirrors X.
use arsa_core::{glam::Vec3, ArsaWorld, BodyProfile};

const PARTS: usize = 17;
pub struct Lab {
    world: ArsaWorld,
    car: [usize; 7],
}

fn point(x: f32, y: f32, z: f32) -> Vec3 {
    Vec3::new(-x, y, z)
}

// The caller owns each handle exclusively until p21_free. All rows are packed floats.
// Keep the 75 kg bind dimensions for both skins. Scale inertia along with mass.
#[no_mangle]
pub extern "C" fn p21_create(x: f32, y: f32, z: f32, kg: f32) -> *mut Lab {
    if !point(x, y, z).is_finite() || !(50.0..=150.0).contains(&kg) {
        return std::ptr::null_mut();
    }
    let mut world = ArsaWorld::new();
    world.set_floor_friction(0.75);
    world.spawn_ragdoll_with_profile(
        point(x, y + 0.05, z),
        BodyProfile {
            height_m: 1.78,
            mass_kg: 75.,
            muscle_ratio: 1.,
        },
    );
    let scale = kg / world.bodies.iter().map(|b| b.mass).sum::<f32>();
    for b in &mut world.bodies {
        b.mass *= scale;
        b.inv_mass /= scale;
        b.local_inertia *= scale;
        b.inv_local_inertia /= scale;
        b.update_world_inertia();
    }
    world.set_all_ragdolls_active(true);
    world.set_all_ragdolls_auto_get_up(true);
    Box::into_raw(Box::new(Lab {
        world,
        car: [usize::MAX; 7],
    }))
}

#[no_mangle]
pub unsafe extern "C" fn p21_free(p: *mut Lab) {
    if !p.is_null() {
        drop(Box::from_raw(p))
    }
}

// id -1 adds a fixed obstacle. 0..6 update bumper, hood, cabin and four wheels.
#[no_mangle]
pub unsafe extern "C" fn p21_box(
    p: *mut Lab,
    id: i32,
    x: f32,
    y: f32,
    z: f32,
    hx: f32,
    hy: f32,
    hz: f32,
    vz: f32,
) -> i32 {
    let Some(lab) = p.as_mut() else { return -1 };
    let c = point(x, y, z);
    let half = Vec3::new(hx, hy, hz);
    if !c.is_finite() || !half.is_finite() || half.min_element() <= 0. || !vz.is_finite() {
        return -1;
    }
    let world = &mut lab.world;
    if id == -1 {
        world.add_static_box(c, half, 0.8, 0.);
        return 0;
    }
    let Some(index) = lab.car.get_mut(id as usize) else {
        return -1;
    };
    let v = Vec3::Z * vz;
    if *index == usize::MAX {
        *index = world.spawn_box(c, half, 0., v);
    }
    let b = &mut world.bodies[*index];
    b.prev_position = b.position;
    b.position = c;
    b.linear_velocity = v;
    b.wake_up();
    0
}

#[no_mangle]
pub unsafe extern "C" fn p21_active(p: *mut Lab, on: i32) {
    (*p).world.set_ragdoll_active(0, on != 0);
}

#[no_mangle]
pub unsafe extern "C" fn p21_impulse(p: *mut Lab, id: usize, x: f32, y: f32, z: f32) {
    let w = &mut (*p).world;
    if let Some(&idx) = w.ragdolls[0].body_indices.get(id) {
        w.apply_impulse_at_point(idx, point(x, y, z), w.bodies[idx].position);
    }
}

// Read the initial bind without advancing. Each row is xyz, xyzw, kg.
#[no_mangle]
pub unsafe extern "C" fn p21_read(p: *mut Lab, advance: i32, out: *mut f32, len: usize) -> i32 {
    if p.is_null() || out.is_null() || len != PARTS * 8 {
        return -1;
    }
    let w = &mut (*p).world;
    if advance != 0 {
        w.step(1. / 120.);
    }
    let data = std::slice::from_raw_parts_mut(out, len);
    for (row, &i) in data.chunks_exact_mut(8).zip(&w.ragdolls[0].body_indices) {
        let b = &w.bodies[i];
        let (p, q) = (b.position, b.orientation);
        row.copy_from_slice(&[-p.x, p.y, p.z, q.x, -q.y, -q.z, q.w, b.mass]);
    }
    if data.iter().all(|n| n.is_finite()) {
        0
    } else {
        -2
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn mass_floor_and_step() {
        unsafe {
            for kg in [75., 110.] {
                let p = p21_create(0., 0.6, 0., kg);
                let mut pose = [0.; PARTS * 8];
                assert_eq!(p21_box(p, -1, 0., 0.3, 0., 2., 0.3, 2., 0.), 0);
                assert_eq!(p21_read(p, 0, pose.as_mut_ptr(), pose.len()), 0);
                assert!((pose.chunks_exact(8).map(|r| r[7]).sum::<f32>() - kg).abs() < 0.001);
                for _ in 0..120 {
                    assert_eq!(p21_read(p, 1, pose.as_mut_ptr(), pose.len()), 0);
                }
                assert!(
                    pose[13 * 8 + 1] > 0.57 && pose[13 * 8 + 1] < 0.82,
                    "foot {}",
                    pose[13 * 8 + 1]
                );
                p21_free(p);
            }
        }
    }
    #[test]
    fn moving_box_contacts_passive_body() {
        unsafe {
            let p = p21_create(0., 0., 0., 75.);
            p21_active(p, 0);
            let mut pose = [0.; PARTS * 8];
            for i in 0..30 {
                p21_box(p, 0, 0., 0.8, 1.3 - i as f32 * 0.06, 0.8, 0.6, 0.35, -7.2);
                p21_read(p, 1, pose.as_mut_ptr(), pose.len());
            }
            assert!(pose[2] < -0.3, "pelvis {}", pose[2]);
            p21_free(p);
        }
    }
}
