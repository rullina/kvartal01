//! Sandbox settings, damage and the car box for the combat room. Additive exports only.
use crate::{Lab, COUNT};
use arsa_core::{
    balance::BehaviorState,
    glam::{Quat, Vec3},
    ArsaWorld, BodyProfile, BoneId, JointKind,
};

const JOINTS: usize = 16;
/// A car is at most a low front and a cabin.
const CAR_BOXES: usize = 2;
/// Slower than this (m/s) a car only pushes.
const KNOCK_SPEED: f32 = 2.0;
/// How long (ticks) a wounded body doubles over and holds the wound.
const FLINCH_TICKS: u32 = 54;
const COLLAPSE_TICKS: u8 = 12;
/// The car's boxes overlap and must not push each other.
const CAR_GROUP: u32 = 1 << 1;
/// ARSA itself knocks a ragdoll out at this health.
const DOWN_HEALTH: f32 = 10.0;

pub struct Base {
    masses: [f32; COUNT],
    scales: [f32; COUNT],
    joints: [(f32, JointKind); JOINTS],
    profile: (f32, f32, f32),
    car: [Option<usize>; CAR_BOXES],
    /// The wounded part and the ticks since it was hit.
    flinch: Option<(usize, u32)>,
    collapse: u8,
    auto_get_up: bool,
    recovery_delay: f32,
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
            car: [None; CAR_BOXES],
            flinch: None,
            collapse: 0,
            auto_get_up: ragdoll.auto_get_up,
            recovery_delay: 0.0,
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
        self.tuning.auto_get_up = auto_get_up;
        self.world.set_all_ragdolls_auto_get_up(auto_get_up);
    }

    pub(crate) fn recovery(&mut self) {
        if self.tuning.recovery_delay <= 0.0 || !self.tuning.auto_get_up {
            return;
        }
        let ragdoll = &mut self.world.ragdolls[self.actor];
        // Match the stillness thresholds in the pinned ARSA balance controller.
        let base = if ragdoll.reflex.active_wound.is_some() || ragdoll.reflex.health < 75.0 {
            2.8
        } else {
            1.5
        };
        ragdoll.auto_get_up = ragdoll.balance.state != BehaviorState::Downed
            || ragdoll.balance.downed_still_time >= base + self.tuning.recovery_delay;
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
        if self.tuning.collapse > 0 || self.world.ragdolls[self.actor].reflex.unconscious {
            return true;
        }
        let health = self.world.ragdolls[self.actor].reflex.health - amount;
        if wound && bone == BoneId::Head && (amount >= 36.0 || health <= DOWN_HEALTH) {
            let ragdoll = &mut self.world.ragdolls[self.actor];
            ragdoll.reflex.health = health.max(0.0);
            ragdoll.reflex.active_wound = None;
            ragdoll.balance.concussion_timer = 3.5;
            self.tuning.flinch = None;
            self.tuning.collapse = COLLAPSE_TICKS;
        } else if wound {
            let ragdoll = &mut self.world.ragdolls[self.actor];
            let previous = ragdoll.reflex.active_wound;
            let severity = (amount / 65.0).clamp(0.0, 1.0);
            ragdoll.register_hit(bone, Vec3::ZERO, severity, amount);
            // A light leg wound gets a short reach. The stock wound reflex buckles the leg
            // for much longer and makes even a glancing hit lose its support.
            if amount < 23.0 && matches!(bone,
                BoneId::LeftThigh | BoneId::LeftShin | BoneId::LeftFoot |
                BoneId::RightThigh | BoneId::RightShin | BoneId::RightFoot)
            {
                ragdoll.reflex.active_wound = previous;
            }
            self.tuning.flinch = Some((part as usize, 0));
        } else {
            self.set_health(health);
        }
        self.world.wake_ragdoll(self.actor, 2.5);
        true
    }

    /// The car is heavy dynamic boxes, re-placed before every step: ARSA's own collisions and
    /// heavy-impact reaction do the rest.
    fn car_box(&mut self, slot: usize, center: Vec3, rotation: Quat, half: Vec3, velocity: Vec3, mass: f32) {
        let index = match self.tuning.car[slot] {
            Some(index) => index,
            None => {
                let index = self.world.spawn_box(center, half, mass, velocity);
                self.tuning.car[slot] = Some(index);
                index
            }
        };
        let body = &mut self.world.bodies[index];
        // A different vehicle can occupy the same slot after a pass.
        if half.is_finite() && half.min_element() > 0.0 {
            body.collider = arsa_core::ColliderShape::Box { half_extents: half };
        }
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
        body.collision_group = CAR_GROUP;
        body.collision_mask = !CAR_GROUP;
        body.wake_up();
        body.update_world_inertia();
        if velocity.length_squared() > 0.25 {
            self.world.wake_ragdoll(self.actor, 1.0);
        }
    }

    /// ARSA's own reach for a wound barely shows on a body that keeps its balance, so before each
    /// step the free hand goes to the wound and the body dips over it, as a struck person does.
    pub(crate) fn flinch(&mut self) {
        if self.tuning.collapse > 0 {
            let ragdoll = &mut self.world.ragdolls[self.actor];
            self.tuning.collapse -= 1;
            let (height, mass, muscle) = self.tuning.profile;
            let strength = self.tuning.collapse as f32 / COLLAPSE_TICKS as f32;
            ragdoll.profile = BodyProfile {
                height_m: height,
                mass_kg: mass,
                muscle_ratio: muscle * (0.15 + 0.65 * strength),
            };
            if self.tuning.collapse == 0 {
                ragdoll.reflex.unconscious = true;
            }
            return;
        }
        let Some((wound, tick)) = self.tuning.flinch else {
            return;
        };
        let ragdoll = &self.world.ragdolls[self.actor];
        if tick >= FLINCH_TICKS || ragdoll.reflex.unconscious {
            self.tuning.flinch = None;
            return;
        }
        self.tuning.flinch = Some((wound, tick + 1));
        let index = |bone: BoneId| ragdoll.body_indices[bone as usize];
        let target = self.world.bodies[ragdoll.body_indices[wound]].position;
        let forward = self.world.bodies[index(BoneId::Chest)].orientation * Vec3::Z;
        let forward = Vec3::new(forward.x, 0.0, forward.z).normalize_or_zero();
        let arm = |left: bool| {
            if left {
                [BoneId::LeftForearm, BoneId::LeftHand]
            } else {
                [BoneId::RightForearm, BoneId::RightHand]
            }
        };
        // The other hand when an arm is hit, otherwise the nearer one.
        let left = match BoneId::from_u8(wound as u8) {
            Some(BoneId::LeftUpperArm | BoneId::LeftForearm | BoneId::LeftHand) => false,
            Some(BoneId::RightUpperArm | BoneId::RightForearm | BoneId::RightHand) => true,
            _ => {
                let near = |b| self.world.bodies[index(b)].position.distance(target);
                near(BoneId::LeftHand) <= near(BoneId::RightHand)
            }
        };
        let [forearm, hand] = arm(left).map(index);
        let (chest, head, pelvis) = (
            index(BoneId::Chest),
            index(BoneId::Head),
            index(BoneId::Pelvis),
        );
        let ease = ((tick + 1) as f32 / 7.0).min(1.0)
            * (1.0 - (tick as f32 / FLINCH_TICKS as f32).powi(3));
        // The hand stops short of the wound, on the front of the body.
        let goal = target + forward * 0.12;
        for (body, pull) in [(hand, 0.45), (forearm, 0.2)] {
            let body = &mut self.world.bodies[body];
            let wanted = ((goal - body.position) * 9.0).clamp_length_max(3.0);
            body.linear_velocity += (wanted - body.linear_velocity) * pull * ease;
        }
        if tick < 27 {
            for (body, ahead, down) in [(head, 0.085, 0.04), (chest, 0.06, 0.03), (pelvis, -0.025, 0.025)] {
                self.world.bodies[body].linear_velocity += (forward * ahead - Vec3::Y * down) * ease;
            }
        }
        self.world.wake_ragdoll(self.actor, 0.5);
    }

    /// A car's nose takes the legs from under a standing body, which then rolls back onto the hood.
    /// ARSA's own heavy impact pushes pelvis and chest alike, so the body goes under the car.
    fn knock(&mut self, velocity: Vec3) {
        let flat = Vec3::new(velocity.x, 0.0, velocity.z);
        let speed = flat.length();
        if speed < KNOCK_SPEED {
            return;
        }
        // A flinch would pull the body down off the hood.
        self.tuning.flinch = None;
        // Found by sweeping in a headless run: at 20 to 58 km/h the hips end up on the hood.
        let lift = (speed * 0.45).min(5.0);
        let parts = &self.world.ragdolls[self.actor].body_indices;

        for (part, share, up) in [
            // Planted feet would anchor a body that has stood for a while.
            (BoneId::LeftFoot, 0.9, 1.0),
            (BoneId::RightFoot, 0.9, 1.0),
            (BoneId::LeftShin, 0.9, 1.0),
            (BoneId::RightShin, 0.9, 1.0),
            (BoneId::LeftThigh, 0.9, 1.0),
            (BoneId::RightThigh, 0.9, 1.0),
            (BoneId::Pelvis, 0.7, 1.0),
            (BoneId::Chest, 0.2, 0.6),
            (BoneId::Head, 0.2, 0.6),
        ] {
            let body = &mut self.world.bodies[parts[part as usize]];
            body.linear_velocity += flat * share + Vec3::Y * lift * up;
        }
        self.world.wake_ragdoll(self.actor, 2.5);
    }

    fn car_clear(&mut self) {
        for index in self.tuning.car.into_iter().flatten() {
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
}

/// Bounded arena assistance for a hand contact or a balance correction. Never applies damage.
#[no_mangle]
pub unsafe extern "C" fn kda_assist(l: *mut Lab, part: i32, x: f32, y: f32, z: f32) -> i32 {
    let Some(w) = l.as_mut() else { return 0 };
    let Some(index) = w.part(part) else { return 0 };
    let impulse = Vec3::new(-x, y, z);
    if !impulse.is_finite() || impulse.length_squared() > 32.0 * 32.0 {
        return 0;
    }
    let center = w.world.bodies[index].position;
    w.world.apply_impulse_at_point(index, impulse, center);
    1
}

#[no_mangle]
pub unsafe extern "C" fn kda_recovery_delay(l: *mut Lab, seconds: f32) -> i32 {
    let Some(w) = l.as_mut() else { return 0 };
    if !seconds.is_finite() || !(0.0..=1.0).contains(&seconds) {
        return 0;
    }
    w.tuning.recovery_delay = seconds;
    w.world.ragdolls[w.actor].auto_get_up = w.tuning.auto_get_up;
    1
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
    (reflex.unconscious || w.tuning.collapse > 0) as i32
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

/// `boxes`: `count` rows of 13 (center, rotation xyzw, half size, velocity) in Unity axes;
/// null or 0 takes the car away.
#[no_mangle]
pub unsafe extern "C" fn kda_car(l: *mut Lab, boxes: *const f32, count: i32, mass: f32) -> i32 {
    let Some(w) = l.as_mut() else { return 0 };
    if boxes.is_null() || count == 0 {
        w.car_clear();
        return 1;
    }
    if !(1..=CAR_BOXES as i32).contains(&count) || !mass.is_finite() || mass < 25.0 {
        return 0;
    }
    let rows = std::slice::from_raw_parts(boxes, 13 * count as usize);
    for (slot, b) in rows.chunks_exact(13).enumerate() {
        let rotation = Quat::from_xyzw(b[3], -b[4], -b[5], b[6]);
        if !finite(b) || rotation.length_squared() < 0.5 {
            return 0;
        }
        w.car_box(
            slot,
            Vec3::new(-b[0], b[1], b[2]),
            rotation.normalize(),
            Vec3::new(b[7], b[8], b[9]),
            Vec3::new(-b[10], b[11], b[12]),
            mass,
        );
    }
    1
}

/// The car ran into the ragdoll at this velocity, in Unity axes.
#[no_mangle]
pub unsafe extern "C" fn kda_knock(l: *mut Lab, x: f32, y: f32, z: f32) -> i32 {
    let Some(w) = l.as_mut() else { return 0 };
    if !finite(&[x, y, z]) {
        return 0;
    }
    w.knock(Vec3::new(-x, y, z));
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
            w.flinch();
            w.world.step(crate::STEP);
        }
    }

    #[test]
    fn replacing_a_vehicle_resizes_existing_car_boxes() {
        let mut w = Lab::new(0, true).unwrap();
        for slot in 0..2 {
            w.car_box(slot, Vec3::ZERO, Quat::IDENTITY, Vec3::ONE, Vec3::ZERO, 1210.);
        }
        let slots = w.tuning.car;
        w.car_clear();
        for (slot, half) in [Vec3::new(0.89, 0.43, 2.05), Vec3::new(0.825, 0.4, 1.26)].into_iter().enumerate() {
            w.car_box(slot, Vec3::ZERO, Quat::IDENTITY, half, Vec3::ZERO, 1845.);
            assert_eq!(w.tuning.car[slot], slots[slot]);
            let body = &w.world.bodies[slots[slot].unwrap()];
            assert!(matches!(body.collider, arsa_core::ColliderShape::Box { half_extents } if half_extents == half));
            assert_eq!(body.local_inertia, body.collider.compute_inertia(1845.));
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
        let mut health = -1.0;
        unsafe { assert_eq!(kda_health(&w, &mut health), 1) };
        assert_eq!(health, 0.0);
        assert!(!w.world.ragdolls[w.actor].reflex.unconscious);
        run(&mut w, usize::from(COLLAPSE_TICKS) - 1);
        assert!(!w.world.ragdolls[w.actor].reflex.unconscious);
        run(&mut w, 1);
        assert!(w.world.ragdolls[w.actor].reflex.unconscious);

        let mut hit = Lab::new(0, true).unwrap();
        let start = pelvis(&hit);
        for tick in 0..60 {
            let z = -3.0 + 12.0 * crate::STEP * tick as f32;
            hit.car_box(
                0,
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

    #[test]
    fn recovery_delay_only_gates_the_configured_fighter() {
        let mut delayed = Lab::new(0, true).unwrap();
        let mut control = Lab::new(0, true).unwrap();
        unsafe { assert_eq!(kda_recovery_delay(&mut delayed, 0.35), 1) };
        for lab in [&mut delayed, &mut control] {
            let state = &mut lab.world.ragdolls[lab.actor].balance;
            state.state = BehaviorState::Downed;
            state.downed_still_time = 1.60;
            lab.recovery();
        }
        assert!(!delayed.world.ragdolls[delayed.actor].auto_get_up);
        assert!(control.world.ragdolls[control.actor].auto_get_up);
        delayed.world.ragdolls[delayed.actor].balance.downed_still_time = 1.90;
        delayed.recovery();
        assert!(delayed.world.ragdolls[delayed.actor].auto_get_up);
    }
}
