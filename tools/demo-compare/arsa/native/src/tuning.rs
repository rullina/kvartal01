//! Sandbox settings, damage and the car box for the combat room. Additive exports only.
use crate::{Lab, COUNT};
use arsa_core::{
    glam::{Quat, Vec3},
    ArsaWorld, BodyProfile, BoneId, JointKind,
};

const JOINTS: usize = 16;
/// ARSA itself knocks a ragdoll out at this health.
const DOWN_HEALTH: f32 = 10.0;

pub struct Base {
    masses: [f32; COUNT],
    scales: [f32; COUNT],
    joints: [(f32, JointKind); JOINTS],
    profile: (f32, f32, f32),
    car: Option<usize>,
}

impl Base {
    pub fn new(world: &ArsaWorld, actor: usize) -> Self {
        let ragdoll = &world.ragdolls[actor];
        Self {
            masses: std::array::from_fn(|i| world.bodies[ragdoll.body_indices[i]].mass),
            scales: [1.0; COUNT],
            joints: std::array::from_fn(|i| {
                let joint = &world.joints[ragdoll.joint_indices[i]];
                (joint.damping, joint.kind)
            }),
            profile: (1.78, 75.0, 1.0),
            car: None,
        }
    }
}

fn finite(values: &[f32]) -> bool {
    values.iter().all(|v| v.is_finite())
}

impl Lab {
    fn part(&self, part: i32) -> Option<usize> {
        if !(0..COUNT as i32).contains(&part) {
            return None;
        }
        Some(self.world.ragdolls[self.actor].body_indices[part as usize])
    }

    fn apply_mass(&mut self, part: usize) {
        let index = self.world.ragdolls[self.actor].body_indices[part];
        let body = &mut self.world.bodies[index];
        let mass = self.tuning.masses[part] * self.tuning.scales[part];
        let inertia = body.collider.compute_inertia(mass).max(Vec3::splat(1e-6));
        body.mass = mass;
        body.inv_mass = 1.0 / mass;
        body.local_inertia = inertia;
        body.inv_local_inertia = Vec3::ONE / inertia;
        body.update_world_inertia();
    }

    fn tune_body(&mut self, height: f32, mass: f32, muscle: f32, auto_get_up: bool) {
        let profile = (height, mass, muscle);
        if profile != self.tuning.profile {
            self.world.update_all_ragdolls_profile(BodyProfile {
                height_m: height,
                mass_kg: mass,
                muscle_ratio: muscle,
            });
            self.tuning.profile = profile;
            let ragdoll = &self.world.ragdolls[self.actor];
            self.tuning.masses =
                std::array::from_fn(|i| self.world.bodies[ragdoll.body_indices[i]].mass);
            for part in 0..COUNT {
                self.apply_mass(part);
            }
        }
        self.world.set_all_ragdolls_auto_get_up(auto_get_up);
    }

    fn tune_joint(&mut self, joint: usize, damping: f32, swing: f32, twist: f32) {
        let (base_damping, base_kind) = self.tuning.joints[joint];
        let index = self.world.ragdolls[self.actor].joint_indices[joint];
        let target = &mut self.world.joints[index];
        target.damping = base_damping * damping.max(0.0);
        let (swing, twist) = (swing.clamp(0.0, 2.5), twist.clamp(0.0, 2.5));
        target.kind = match base_kind {
            JointKind::Hinge {
                axis,
                min_angle,
                max_angle,
            } => JointKind::Hinge {
                axis,
                min_angle: min_angle * swing,
                max_angle: max_angle * swing,
            },
            JointKind::Spherical {
                swing_x_limit,
                swing_z_limit,
                twist_min,
                twist_max,
            } => JointKind::Spherical {
                swing_x_limit: (swing_x_limit * swing).min(3.0),
                swing_z_limit: (swing_z_limit * swing).min(3.0),
                twist_min: (twist_min * twist).max(-3.0),
                twist_max: (twist_max * twist).min(3.0),
            },
        };
    }

    fn set_health(&mut self, health: f32) {
        let reflex = &mut self.world.ragdolls[self.actor].reflex;
        reflex.health = health.clamp(0.0, 100.0);
        if reflex.health <= DOWN_HEALTH {
            reflex.unconscious = true;
        }
    }

    fn damage(&mut self, part: i32, amount: f32, wound: bool) -> bool {
        let Some(bone) = u8::try_from(part).ok().and_then(BoneId::from_u8) else {
            return false;
        };
        if !(amount >= 0.0) || !amount.is_finite() {
            return false;
        }
        if wound {
            // Severity weakens the struck limb; a heavy head wound knocks out at once.
            let severity = (amount / 50.0).min(1.0);
            self.world.ragdolls[self.actor].register_hit(bone, Vec3::ZERO, severity, amount);
        } else {
            let health = self.world.ragdolls[self.actor].reflex.health - amount;
            self.set_health(health);
        }
        self.world.wake_ragdoll(self.actor, 2.5);
        true
    }

    /// The car is a heavy dynamic box, re-placed before every step: ARSA's own collisions and
    /// heavy-impact reaction do the rest.
    fn car(&mut self, center: Vec3, rotation: Quat, half: Vec3, velocity: Vec3, mass: f32) {
        let index = match self.tuning.car {
            Some(index) => index,
            None => {
                let index = self.world.spawn_box(center, half, mass, velocity);
                self.tuning.car = Some(index);
                index
            }
        };
        let body = &mut self.world.bodies[index];
        let inertia = body.collider.compute_inertia(mass).max(Vec3::splat(1e-6));
        body.mass = mass;
        body.inv_mass = 1.0 / mass;
        body.local_inertia = inertia;
        body.inv_local_inertia = Vec3::ONE / inertia;
        body.position = center;
        body.prev_position = center;
        body.orientation = rotation;
        body.prev_orientation = rotation;
        body.linear_velocity = velocity;
        body.angular_velocity = Vec3::ZERO;
        body.collision_group = 1;
        body.collision_mask = u32::MAX;
        body.wake_up();
        body.update_world_inertia();
        if velocity.length_squared() > 0.25 {
            self.world.wake_ragdoll(self.actor, 1.0);
        }
    }

    fn car_clear(&mut self) {
        let Some(index) = self.tuning.car else { return };
        let body = &mut self.world.bodies[index];
        body.position = Vec3::new(0.0, -50.0, 0.0);
        body.prev_position = body.position;
        body.linear_velocity = Vec3::ZERO;
        body.angular_velocity = Vec3::ZERO;
        body.mass = 0.0;
        body.inv_mass = 0.0;
        body.local_inertia = Vec3::ZERO;
        body.inv_local_inertia = Vec3::ZERO;
        body.collision_group = 0;
        body.collision_mask = 0;
        body.update_world_inertia();
    }
}

#[no_mangle]
pub unsafe extern "C" fn kda_tune_world(
    l: *mut Lab,
    gravity: f32,
    floor_friction: f32,
    substeps: i32,
    iterations: i32,
) -> i32 {
    let Some(w) = l.as_mut() else { return 0 };
    if !finite(&[gravity, floor_friction]) {
        return 0;
    }
    w.world.gravity = Vec3::new(0.0, -gravity.clamp(0.0, 40.0), 0.0);
    w.world.set_floor_friction(floor_friction);
    // ARSA raises fast scenes to 24 substeps at most; a larger base would panic.
    w.world.substeps = substeps.clamp(1, 24) as usize;
    w.world.solver_iterations = iterations.clamp(1, 16) as usize;
    1
}

#[no_mangle]
pub unsafe extern "C" fn kda_tune_body(
    l: *mut Lab,
    height: f32,
    mass: f32,
    muscle: f32,
    auto_get_up: u8,
) -> i32 {
    let Some(w) = l.as_mut() else { return 0 };
    if !finite(&[height, mass, muscle]) {
        return 0;
    }
    w.tune_body(height, mass, muscle, auto_get_up != 0);
    1
}

#[no_mangle]
pub unsafe extern "C" fn kda_tune_part(
    l: *mut Lab,
    part: i32,
    mass_scale: f32,
    friction: f32,
    bounce: f32,
) -> i32 {
    let Some(w) = l.as_mut() else { return 0 };
    let Some(index) = w.part(part) else { return 0 };
    if !finite(&[mass_scale, friction, bounce]) {
        return 0;
    }
    w.tuning.scales[part as usize] = mass_scale.clamp(0.05, 20.0);
    w.apply_mass(part as usize);
    let body = &mut w.world.bodies[index];
    body.friction = friction.clamp(0.0, 3.0);
    body.restitution = bounce.clamp(0.0, 1.0);
    1
}

#[no_mangle]
pub unsafe extern "C" fn kda_tune_joint(
    l: *mut Lab,
    joint: i32,
    damping: f32,
    swing: f32,
    twist: f32,
) -> i32 {
    let Some(w) = l.as_mut() else { return 0 };
    if !(0..JOINTS as i32).contains(&joint) || !finite(&[damping, swing, twist]) {
        return 0;
    }
    w.tune_joint(joint as usize, damping, swing, twist);
    1
}

#[no_mangle]
pub unsafe extern "C" fn kda_damage(l: *mut Lab, part: i32, amount: f32, wound: u8) -> i32 {
    l.as_mut()
        .is_some_and(|w| w.damage(part, amount, wound != 0)) as i32
}

/// Writes health and returns 1 when the ragdoll is out, 0 when it is not, -1 on a bad handle.
#[no_mangle]
pub unsafe extern "C" fn kda_health(l: *const Lab, health: *mut f32) -> i32 {
    let Some(w) = l.as_ref() else { return -1 };
    if health.is_null() {
        return -1;
    }
    let reflex = &w.world.ragdolls[w.actor].reflex;
    *health = reflex.health;
    reflex.unconscious as i32
}

#[no_mangle]
pub unsafe extern "C" fn kda_set_health(l: *mut Lab, health: f32) -> i32 {
    let Some(w) = l.as_mut() else { return 0 };
    if !health.is_finite() {
        return 0;
    }
    let reflex = &mut w.world.ragdolls[w.actor].reflex;
    if health > DOWN_HEALTH {
        reflex.unconscious = false;
    }
    w.set_health(health);
    1
}

/// `box13`: center, rotation (xyzw), half size, velocity, in Unity axes.
#[no_mangle]
pub unsafe extern "C" fn kda_car(l: *mut Lab, box13: *const f32, mass: f32) -> i32 {
    let Some(w) = l.as_mut() else { return 0 };
    if box13.is_null() {
        w.car_clear();
        return 1;
    }
    let b = std::slice::from_raw_parts(box13, 13);
    let rotation = Quat::from_xyzw(b[3], -b[4], -b[5], b[6]);
    if !finite(b) || !mass.is_finite() || mass < 25.0 || rotation.length_squared() < 0.5 {
        return 0;
    }
    w.car(
        Vec3::new(-b[0], b[1], b[2]),
        rotation.normalize(),
        Vec3::new(b[7], b[8], b[9]),
        Vec3::new(-b[10], b[11], b[12]),
        mass,
    );
    1
}

#[cfg(test)]
mod tests {
    use super::*;

    fn pelvis(w: &Lab) -> Vec3 {
        w.world.bodies[w.world.ragdolls[w.actor].body_indices[0]].position
    }

    fn run(w: &mut Lab, steps: usize) {
        for _ in 0..steps {
            w.world.step(crate::STEP);
        }
    }

    #[test]
    fn default_settings_change_nothing() {
        let mut plain = Lab::new(0, true).unwrap();
        let mut tuned = Lab::new(0, true).unwrap();
        tuned.tune_body(1.78, 75.0, 1.0, true);
        for part in 0..COUNT as i32 {
            let friction = if part == 13 || part == 16 { 1.15 } else { 0.75 };
            unsafe { assert_eq!(kda_tune_part(&mut tuned, part, 1.0, friction, 0.02), 1) };
        }
        for joint in 0..JOINTS as i32 {
            unsafe { assert_eq!(kda_tune_joint(&mut tuned, joint, 1.0, 1.0, 1.0), 1) };
        }
        unsafe { assert_eq!(kda_tune_world(&mut tuned, 9.81, 0.75, 10, 4), 1) };
        run(&mut plain, 120);
        run(&mut tuned, 120);
        assert!(pelvis(&plain).distance(pelvis(&tuned)) < 0.01);
    }

    #[test]
    fn mass_damage_and_car_reach_the_ragdoll() {
        let mut w = Lab::new(0, true).unwrap();
        w.tune_body(1.78, 110.0, 1.0, true);
        let total: f32 = w.world.ragdolls[w.actor]
            .body_indices
            .iter()
            .map(|&i| w.world.bodies[i].mass)
            .sum();
        assert!((total - 110.0).abs() < 1.0, "{total}");
        assert!(w.damage(2, 20.0, false));
        assert_eq!(w.world.ragdolls[w.actor].reflex.health, 80.0);
        assert!(w.damage(4, 100.0, true));
        assert!(w.world.ragdolls[w.actor].reflex.unconscious);

        let mut hit = Lab::new(0, true).unwrap();
        let start = pelvis(&hit);
        for tick in 0..60 {
            let z = -3.0 + 12.0 * crate::STEP * tick as f32;
            hit.car(
                Vec3::new(0.0, 0.86, z),
                Quat::IDENTITY,
                Vec3::new(0.79, 0.59, 1.77),
                Vec3::new(0.0, 0.0, 12.0),
                1200.0,
            );
            hit.world.step(crate::STEP);
        }
        hit.car_clear();
        run(&mut hit, 60);
        assert!(pelvis(&hit).distance(start) > 1.0, "{:?}", pelvis(&hit));
        assert!(hit.world.ragdolls[hit.actor].reflex.health < 100.0);
    }
}
