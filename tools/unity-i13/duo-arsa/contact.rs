
// Kvartal I-13 #286. Addition to ARSA f93b0d8 bindings/c-abi/src/lib.rs.
// Read-only preflight. Same direction preparation and range as the two stock
// commands. Do not advance or modify the world between query and command.
//
// Safety: handle must be null or a live, exclusively hosted ARSA world.
#[no_mangle]
pub unsafe extern "C" fn kv_duo_arsa_part(
    handle: *const ArsaWorldHandle,
    ox: f32, oy: f32, oz: f32,
    dx: f32, dy: f32, dz: f32,
    pistol: u32,
) -> i32 {
    let Some(h) = (unsafe { handle.as_ref() }) else { return -1 };
    let dir = Vec3::new(dx, dy, dz);
    // fire_weapon normalizes before raycast. apply_punch passes dir unchanged.
    let ray = if pistol != 0 { dir.normalize_or_zero() } else { dir };
    h.world.raycast(Vec3::new(ox, oy, oz), ray, 100.0)
        .map_or(-1, |hit| hit.body_idx as i32)
}

#[cfg(test)]
mod duo_arsa {
    use super::*;
    use arsa_core::{BehaviorState, BoneId};

    #[test]
    fn profile_and_occlusion() {
        unsafe {
            let h = arsa_world_create();
            arsa_world_spawn_ragdoll_profile(h, 0., 0., 0., 1.78, 77.69, 1.);
            let ray = || kv_duo_arsa_part(h, 0., 1.34, 3., 0., 0., -1., 1);
            assert_eq!(ray(), BoneId::Chest as i32);
            arsa_world_add_static_box(h, 0., 1.34, 1.5, 0.5, 0.5, 0.1, 0.2, 0.);
            assert_eq!(ray(), -1);
            assert_eq!(arsa_world_fire_weapon(h, 0., 1.34, 3., 0., 0., -1., 0), 0);
            assert_eq!(arsa_world_apply_punch(h, 0., 1.34, 3., 0., 0., -1., 140.), -1);
            arsa_world_update_all_profiles(h, 1., 200., 3.);
            let r = &h.as_ref().unwrap().world.ragdolls[0];
            assert_eq!((r.profile.height_m, r.profile.mass_kg, r.profile.muscle_ratio),
                       (1.4, 180., 2.));
            assert!(r.active_enabled && r.auto_get_up);
            println!("occluded fire=0 punch=-1, profile after update {:?}", r.profile);
            arsa_world_destroy(h);
        }
    }

    #[test]
    fn preflight_and_stock_reactions() {
        unsafe {
            for pistol in [0, 1] {
                let h = arsa_world_create();
                assert_eq!(arsa_world_spawn_ragdoll_profile(h, 0., 0., 0., 1.78, 77.69, 1.), 0);
                for _ in 0..45 { arsa_world_step(h, 1. / 60.); }
                let chest = BoneId::Chest as usize;
                let p = h.as_ref().unwrap().world.bodies[chest].position;
                let o = p + Vec3::Z * 0.7;
                let query = |y| kv_duo_arsa_part(h, o.x, y, o.z, 0., 0., -1., pistol);
                assert_eq!(query(o.y + 3.), -1);
                assert_eq!(query(o.y), chest as i32);
                let r = &mut h.as_mut().unwrap().world.ragdolls[0];
                assert!(r.reflex.active_wound.is_none());
                assert_eq!(r.reflex.health, 100.);
                if pistol == 1 {
                    let count = arsa_world_fire_weapon(h, o.x, o.y, o.z, 0., 0., -1., 0);
                    assert_eq!(count, 1);
                    let wound = h.as_ref().unwrap().world.ragdolls[0].reflex.active_wound.unwrap();
                    assert_eq!(wound.bone, BoneId::Chest);
                    assert!(!wound.hit_from_back);
                    assert_eq!(wound.severity, 0.58);
                    assert_eq!(wound.time_since_hit, 0.);
                    arsa_world_step(h, 1. / 60.);
                    let r = &h.as_ref().unwrap().world.ragdolls[0];
                    let age = r.reflex.active_wound.unwrap().time_since_hit;
                    assert!(age > 0.);
                    assert_eq!(r.reflex.bone_damage[chest], 0.58 * 0.85);
                    println!("fire_weapon count={count} wound={wound:?} after_step age={age} damage={}", r.reflex.bone_damage[chest]);
                } else {
                    // Diagnostic only: force recovery to test its interruption before any step.
                    r.balance.state = BehaviorState::Recovering;
                    let part = arsa_world_apply_punch(h, o.x, o.y, o.z, 0., 0., -1., 140.);
                    assert_eq!(part, chest as i32);
                    let r = &h.as_ref().unwrap().world.ragdolls[0];
                    assert_eq!(r.balance.state, BehaviorState::Falling);
                    assert!(r.reflex.active_wound.is_none());
                    assert_eq!(r.reflex.health, 100.);
                    println!("apply_punch part={part} Recovering -> Falling before step, no wound");
                }
                arsa_world_destroy(h);
            }
        }
    }
}
