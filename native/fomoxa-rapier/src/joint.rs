use serde::{Deserialize, Serialize};

#[repr(C)]
#[derive(Clone, Copy, Default, Serialize, Deserialize)]
pub struct FrJointLimit {
    pub min: f32,
    pub max: f32,
}

#[repr(C)]
#[derive(Clone, Copy, Default, Serialize, Deserialize)]
pub struct FrJointMotor {
    pub enabled: u32,
    pub target_position: f32,
    pub target_velocity: f32,
    pub stiffness: f32,
    pub damping: f32,
    pub max_force: f32,
}

#[repr(C)]
#[derive(Clone, Copy, Default, Serialize, Deserialize)]
pub struct FrJointSoftness {
    pub frequency: f32,
    pub damping_ratio: f32,
}

pub fn valid_masks(locked: u32, limited: u32, coupled: u32, all: u32, linear: u32) -> bool {
    locked & !all == 0 && limited & !all == 0 && locked & limited == 0 && coupled & !linear == 0
}

pub fn valid_threshold(force: f32, torque: f32) -> bool {
    force >= 0.0 && torque >= 0.0
}

pub fn breakable(force: f32, torque: f32) -> bool {
    force.is_finite() || torque.is_finite()
}

pub fn exceeds(linear: f32, angular: f32, substep: f32, force: f32, torque: f32) -> bool {
    substep > 0.0 && (linear / substep > force || angular / substep > torque)
}

pub fn substep(seconds: f32, iterations: usize) -> f32 {
    seconds / iterations.max(1) as f32
}
