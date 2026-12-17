use std::collections::{BTreeMap, BTreeSet};
use std::slice;

use rapier2d::control::{CharacterAutostep, CharacterCollision, CharacterLength, KinematicCharacterController};
use rapier2d::parry::query::{self, ShapeCastOptions};
use rapier2d::prelude::*;
use serde::{Deserialize, Serialize};

use crate::character::*;
use crate::contact::{collider_ref, collider_tag, write_items, write_refs, FrColliderRef};
use crate::effector::*;
use crate::hash::StableHasher;
use crate::joint::*;
use crate::query::FrQueryFilter;

const SNAPSHOT_FORMAT: u32 = 6;
const ALL_LAYERS: u32 = u32::MAX;

const LOCK_POSITION_X: u32 = 1;
const LOCK_POSITION_Y: u32 = 2;
const LOCK_ROTATION: u32 = 4;

const KIND_DYNAMIC: u32 = 0;
const KIND_KINEMATIC: u32 = 1;
const KIND_STATIC: u32 = 2;

const SHAPE_BOX: u32 = 0;
const SHAPE_CIRCLE: u32 = 1;
const SHAPE_CAPSULE: u32 = 2;
const SHAPE_CONVEX_POLYGON: u32 = 3;
const SHAPE_POLYLINE: u32 = 4;

const IGNORE_DONE: i32 = 0;
const IGNORE_UNKNOWN_BODY: i32 = -1;
const IGNORE_SAME_BODY: i32 = -2;

#[repr(C)]
#[derive(Clone, Copy)]
pub struct FrCollider2D {
    pub shape: u32,
    pub position: [f32; 2],
    pub rotation: f32,
    pub half_extents: [f32; 2],
    pub radius: f32,
    pub half_height: f32,
    pub points: *const f32,
    pub point_count: u32,
    pub friction: f32,
    pub restitution: f32,
    pub friction_combine: u32,
    pub restitution_combine: u32,
    pub layer: u32,
    pub is_trigger: u32,
}

#[repr(C)]
#[derive(Clone, Copy, Default)]
pub struct FrBodyState2D {
    pub position: [f32; 2],
    pub rotation: f32,
    pub velocity: [f32; 2],
    pub angular_velocity: f32,
}

#[repr(C)]
#[derive(Clone, Copy)]
pub struct FrQueryShape2D {
    pub shape: u32,
    pub half_extents: [f32; 2],
    pub radius: f32,
    pub half_height: f32,
}

#[repr(C)]
#[derive(Clone, Copy, Default)]
pub struct FrContactPoint2D {
    pub point: [f32; 2],
    pub normal: [f32; 2],
    pub depth: f32,
}

#[repr(C)]
#[derive(Clone, Copy, Default)]
pub struct FrRayHit2D {
    pub body: u32,
    pub collider: u32,
    pub point: [f32; 2],
    pub normal: [f32; 2],
    pub distance: f32,
}

#[repr(C)]
#[derive(Clone, Copy, Serialize, Deserialize)]
pub struct FrJoint2D {
    pub position1: [f32; 2],
    pub rotation1: f32,
    pub position2: [f32; 2],
    pub rotation2: f32,
    pub locked: u32,
    pub limited: u32,
    pub coupled: u32,
    pub limits: [FrJointLimit; 3],
    pub motors: [FrJointMotor; 3],
    pub softness: FrJointSoftness,
    pub contacts_enabled: u32,
    pub break_force: f32,
    pub break_torque: f32,
    pub break_reports_only: u32,
}

#[repr(C)]
#[derive(Clone, Copy, Default)]
pub struct FrCharacterSettings2D {
    pub up: [f32; 2],
    pub offset: FrCharacterLength,
    pub slide: u32,
    pub autostep: FrCharacterAutostep,
    pub max_slope_climb_angle: f32,
    pub min_slope_slide_angle: f32,
    pub snap_to_ground: u32,
    pub snap_distance: FrCharacterLength,
    pub normal_nudge_factor: f32,
    pub push_mass: f32,
}

#[repr(C)]
#[derive(Clone, Copy, Default)]
pub struct FrCharacterMove2D {
    pub moved: [f32; 2],
    pub grounded: u32,
    pub sliding: u32,
}

#[derive(Clone)]
enum ShapeRecipe {
    Box([f32; 2]),
    Circle(f32),
    Capsule { radius: f32, half_height: f32 },
    ConvexPolygon(Vec<Vector>),
    Polyline(Vec<Vector>),
}

#[derive(Clone)]
struct ColliderRecipe {
    shape: ShapeRecipe,
    position: [f32; 2],
    rotation: f32,
    friction: f32,
    restitution: f32,
    friction_combine: u32,
    restitution_combine: u32,
    layer: u32,
    is_trigger: bool,
}

#[derive(Clone)]
struct BodyRecipe {
    kind: u32,
    mass: f32,
    locks: u32,
    gravity_scale: f32,
    linear_damping: f32,
    angular_damping: f32,
    ccd: bool,
    colliders: Vec<ColliderRecipe>,
}

struct StaticSlot {
    group: u32,
    recipe: ColliderRecipe,
    handle: Option<ColliderHandle>,
}

struct BodyEntry {
    handle: RigidBodyHandle,
    recipe: BodyRecipe,
    rewindable: bool,
}

struct JointEntry {
    handle: ImpulseJointHandle,
    body1: u32,
    body2: u32,
    recipe: FrJoint2D,
    broken: bool,
}

#[derive(Clone, Serialize, Deserialize)]
struct EffectorEntry {
    body: u32,
    group: u32,
    colliders: Vec<u32>,
    recipe: FrEffector2D,
}

enum EffectorAction {
    Damp(RigidBodyHandle, f32, f32),
    Force(RigidBodyHandle, Vector, Option<Vector>),
    Torque(RigidBodyHandle, f32),
    Velocity(RigidBodyHandle, Vector),
    Impulse(RigidBodyHandle, Vector, Vector),
}

struct StepHooks<'a> {
    index: &'a BTreeMap<(u32, u32), u32>,
    effectors: &'a BTreeMap<u32, EffectorEntry>,
    grouped: &'a BTreeSet<(u32, u32)>,
    ignored: &'a BTreeSet<(u32, u32)>,
}

impl StepHooks<'_> {
    fn ignores(&self, context: &PairFilterContext) -> bool {
        if self.ignored.is_empty() {
            return false;
        }

        let id = |handle: Option<RigidBodyHandle>| handle.and_then(|handle| context.bodies.get(handle)).map_or(0, |body| body.user_data as u32);
        let (first, second) = (id(context.rigid_body1), id(context.rigid_body2));
        first != 0 && second != 0 && self.ignored.contains(&ordered_pair(first, second))
    }
}

impl PhysicsHooks for StepHooks<'_> {
    fn filter_contact_pair(&self, context: &PairFilterContext) -> Option<SolverFlags> {
        if self.ignores(context) {
            None
        } else {
            Some(SolverFlags::default())
        }
    }

    fn filter_intersection_pair(&self, context: &PairFilterContext) -> bool {
        !self.ignores(context)
    }

    fn modify_solver_contacts(&self, context: &mut ContactModificationContext) {
        let (id, effector_first) = match (self.index.get(&context.collider1.into_raw_parts()), self.index.get(&context.collider2.into_raw_parts())) {
            (Some(id), _) => (*id, true),
            (None, Some(id)) => (*id, false),
            _ => return,
        };
        let effector = match self.effectors.get(&id) {
            Some(entry) => entry.recipe,
            None => return,
        };
        let (own, other) = if effector_first { (context.rigid_body1, context.rigid_body2) } else { (context.rigid_body2, context.rigid_body1) };
        let owner_angle = own.and_then(|handle| context.bodies.get(handle)).map_or(0.0, |body| body.rotation().angle());
        let other_id = other.and_then(|handle| context.bodies.get(handle)).map_or(0, |body| body.user_data as u32);
        let rigid = match context.rigid_mut() {
            Some(rigid) => rigid,
            None => return,
        };
        let normal = if effector_first { *rigid.normal } else { -*rigid.normal };
        match effector.kind {
            EFFECTOR_PLATFORM => {
                let up = up_of(owner_angle + effector.rotation + effector.rotational_offset);
                let right = Vector::new(up.y, -up.x);
                let side = normal.dot(right).abs() >= libm::cosf(effector.side_arc * 0.5);
                if side && effector.side_friction == 0 {
                    *rigid.friction = 0.0;
                }

                if side && effector.side_bounce == 0 {
                    *rigid.restitution = 0.0;
                }

                if effector.one_way != 0 {
                    if effector.one_way_grouping != 0 && self.grouped.contains(&(id, other_id)) {
                        rigid.solver_contacts.clear();
                        *rigid.user_data = CONTACT_FORBIDDEN;
                    } else {
                        one_way(rigid, within_arc(normal, up, effector.surface_arc));
                    }
                }
            }
            EFFECTOR_SURFACE => {
                if effector.friction == 0 {
                    *rigid.friction = 0.0;
                }

                if effector.bounce == 0 {
                    *rigid.restitution = 0.0;
                }
            }
            _ => {}
        }
    }
}

fn pair_hooks() -> ActiveHooks {
    ActiveHooks::FILTER_CONTACT_PAIRS | ActiveHooks::FILTER_INTERSECTION_PAIR
}

fn ordered_pair(first: u32, second: u32) -> (u32, u32) {
    (first.min(second), first.max(second))
}

fn one_way(rigid: &mut ModifiableManifold, allowed: bool) {
    match *rigid.user_data {
        CONTACT_UNKNOWN => {
            if allowed {
                *rigid.user_data = CONTACT_ALLOWED;
            } else {
                rigid.solver_contacts.clear();
                if rigid.manifold.local_n1.length_squared() > 0.1 {
                    *rigid.user_data = CONTACT_FORBIDDEN;
                }
            }
        }
        CONTACT_FORBIDDEN => {
            if allowed && rigid.solver_contacts.iter().all(|contact| contact.dist > 0.0) {
                *rigid.user_data = CONTACT_ALLOWED;
            } else {
                rigid.solver_contacts.clear();
            }
        }
        _ => {
            if rigid.solver_contacts.is_empty() {
                *rigid.user_data = CONTACT_UNKNOWN;
            }
        }
    }
}

#[derive(Serialize)]
struct SnapshotRef<'a> {
    format: u32,
    world: &'a PhysicsWorld,
    handles: Vec<(u32, u32, u32)>,
    statics: Vec<(u32, u32, u32)>,
    dirty: Vec<(u32, u32)>,
    joints: Vec<(u32, u32, u32, FrJoint2D, bool)>,
    anchor: Option<(u32, u32)>,
    effectors: Vec<(u32, &'a EffectorEntry)>,
}

#[derive(Deserialize)]
struct Snapshot {
    format: u32,
    world: PhysicsWorld,
    handles: Vec<(u32, u32, u32)>,
    statics: Vec<(u32, u32, u32)>,
    dirty: Vec<(u32, u32)>,
    joints: Vec<(u32, u32, u32, FrJoint2D, bool)>,
    anchor: Option<(u32, u32)>,
    effectors: Vec<(u32, EffectorEntry)>,
}

pub struct World2D {
    physics: PhysicsWorld,
    bodies: BTreeMap<u32, BodyEntry>,
    next_id: u32,
    layers: [u32; 32],
    statics: Vec<StaticSlot>,
    next_group: u32,
    scratch: Vec<u8>,
    written: BTreeSet<u32>,
    moved: Vec<u32>,
    dirty: BTreeSet<(u32, u32)>,
    query_poses: BTreeMap<u32, Pose>,
    query_colliders: BTreeSet<(u32, u32)>,
    joints: BTreeMap<u32, JointEntry>,
    next_joint: u32,
    broken: Vec<u32>,
    anchor: Option<RigidBodyHandle>,
    effectors: BTreeMap<u32, EffectorEntry>,
    next_effector: u32,
    ignored: BTreeSet<(u32, u32)>,
}

impl World2D {
    fn new(gravity: Vector) -> Self {
        let mut physics = PhysicsWorld::new();
        physics.gravity = gravity;
        Self {
            physics,
            bodies: BTreeMap::new(),
            next_id: 1,
            layers: [ALL_LAYERS; 32],
            statics: Vec::new(),
            next_group: 1,
            scratch: Vec::new(),
            written: BTreeSet::new(),
            moved: Vec::new(),
            dirty: BTreeSet::new(),
            query_poses: BTreeMap::new(),
            query_colliders: BTreeSet::new(),
            joints: BTreeMap::new(),
            next_joint: 1,
            broken: Vec::new(),
            anchor: None,
            effectors: BTreeMap::new(),
            next_effector: 1,
            ignored: BTreeSet::new(),
        }
    }

    fn step(&mut self, seconds: f32) {
        self.physics.integration_parameters.dt = seconds;
        let index = self.prepare_effectors();
        let grouped = self.grouped_platforms(&index);
        let hooks = StepHooks { index: &index, effectors: &self.effectors, grouped: &grouped, ignored: &self.ignored };
        self.physics.step_with_events(&hooks, &());
        self.break_joints(seconds);
        self.dirty.clear();
        self.query_poses.clear();
        self.query_colliders.clear();
        for entry in self.bodies.values() {
            if let Some(body) = self.physics.bodies.get_mut(entry.handle) {
                body.reset_forces(false);
                body.reset_torques(false);
            }
        }

        if !self.effectors.is_empty() {
            let actions = self.effector_actions(&index, seconds);
            self.apply_effector_actions(actions);
        }
    }

    fn effector_collider(&self, entry: &EffectorEntry, index: u32) -> Option<ColliderHandle> {
        if entry.body == 0 {
            self.statics.get(index as usize).and_then(|slot| slot.handle)
        } else {
            self.collider_of(entry.body, index)
        }
    }

    fn prepare_effectors(&mut self) -> BTreeMap<(u32, u32), u32> {
        let mut index = BTreeMap::new();
        let mut masked = Vec::new();
        for (id, entry) in &self.effectors {
            for collider in &entry.colliders {
                if let Some(handle) = self.effector_collider(entry, *collider) {
                    index.insert(handle.into_raw_parts(), *id);
                    masked.push((handle, entry.recipe));
                }
            }
        }

        for (handle, recipe) in masked {
            if let Some(collider) = self.physics.colliders.get_mut(handle) {
                if uses_contact_hooks(&recipe) && !collider.active_hooks().contains(ActiveHooks::MODIFY_SOLVER_CONTACTS) {
                    collider.set_active_hooks(collider.active_hooks() | ActiveHooks::MODIFY_SOLVER_CONTACTS);
                }

                if recipe.use_collider_mask != 0 {
                    let groups = collider.collision_groups();
                    if groups.filter.bits() != recipe.collider_mask {
                        collider.set_collision_groups(InteractionGroups::new(groups.memberships, Group::from_bits_truncate(recipe.collider_mask), InteractionTestMode::And));
                    }
                }
            }
        }

        index
    }

    fn restore_groups(&mut self, entry: &EffectorEntry) {
        for collider in &entry.colliders {
            if let Some(handle) = self.effector_collider(entry, *collider) {
                if let Some(found) = self.physics.colliders.get_mut(handle) {
                    let groups = found.collision_groups();
                    let layer = groups.memberships.bits().trailing_zeros().min(31) as usize;
                    found.set_collision_groups(InteractionGroups::new(groups.memberships, Group::from_bits_truncate(self.layers[layer]), InteractionTestMode::And));
                }
            }
        }
    }

    fn grouped_platforms(&self, index: &BTreeMap<(u32, u32), u32>) -> BTreeSet<(u32, u32)> {
        let mut grouped = BTreeSet::new();
        for ((raw, generation), id) in index {
            let recipe = match self.effectors.get(id) {
                Some(entry) => entry.recipe,
                None => continue,
            };
            if recipe.kind != EFFECTOR_PLATFORM || recipe.one_way == 0 || recipe.one_way_grouping == 0 {
                continue;
            }

            let handle = ColliderHandle::from_raw_parts(*raw, *generation);
            for pair in self.physics.narrow_phase.contact_pairs_with(handle) {
                if pair.manifolds().iter().any(|manifold| manifold.data.user_data == CONTACT_FORBIDDEN) {
                    let other = if pair.collider1 == handle { pair.collider2 } else { pair.collider1 };
                    grouped.insert((*id, self.owner_of(other)));
                }
            }
        }

        grouped
    }

    fn touching_pairs(&self, handle: ColliderHandle) -> Vec<ColliderHandle> {
        let narrow = &self.physics.narrow_phase;
        let mut found = Vec::new();
        if self.physics.colliders.get(handle).is_some_and(|collider| collider.is_sensor()) {
            for (first, second, intersecting) in narrow.intersection_pairs_with(handle) {
                if intersecting {
                    found.push(if first == handle { second } else { first });
                }
            }
        } else {
            for pair in narrow.contact_pairs_with(handle) {
                if pair.has_any_active_contact() {
                    found.push(if pair.collider1 == handle { pair.collider2 } else { pair.collider1 });
                }
            }

            for (first, second, intersecting) in narrow.intersection_pairs_with(handle) {
                if intersecting {
                    found.push(if first == handle { second } else { first });
                }
            }
        }

        found
    }

    fn dynamic_parent(&self, collider: ColliderHandle) -> Option<(RigidBodyHandle, &RigidBody, &Collider)> {
        let found = self.physics.colliders.get(collider)?;
        let parent = found.parent()?;
        let body = self.physics.bodies.get(parent)?;
        if body.is_dynamic() && body.user_data != 0 {
            Some((parent, body, found))
        } else {
            None
        }
    }

    fn owner_frame(&self, entry: &EffectorEntry) -> (Pose, Option<&RigidBody>) {
        match self.bodies.get(&entry.body).and_then(|found| self.physics.bodies.get(found.handle)) {
            Some(body) => (*body.position(), Some(body)),
            None => (Pose::IDENTITY, None),
        }
    }

    fn effector_actions(&self, index: &BTreeMap<(u32, u32), u32>, seconds: f32) -> Vec<EffectorAction> {
        let mut actions = Vec::new();
        for (id, entry) in &self.effectors {
            let recipe = &entry.recipe;
            if recipe.kind == EFFECTOR_PLATFORM {
                continue;
            }

            let (frame, owner) = self.owner_frame(entry);
            let owner_angle = frame.rotation.angle();
            let mut targets: Vec<(u32, u64, RigidBodyHandle, ColliderHandle, ColliderHandle)> = Vec::new();
            let mut seen: BTreeSet<(u32, u32)> = BTreeSet::new();
            let level = (frame * (Vector::new(recipe.origin[0], recipe.origin[1]) + Rotation::new(recipe.rotation) * Vector::new(0.0, recipe.surface_level))).y;
            let shared = entry.colliders.len() > 1;
            for collider in &entry.colliders {
                let handle = match self.effector_collider(entry, *collider) {
                    Some(handle) if index.get(&handle.into_raw_parts()) == Some(id) => handle,
                    _ => continue,
                };
                if recipe.kind == EFFECTOR_SURFACE {
                    self.surface_actions(handle, recipe, &mut actions);
                    continue;
                }

                for other in self.touching_pairs(handle) {
                    let (parent, body, other_collider) = match self.dynamic_parent(other) {
                        Some(found) => found,
                        None => continue,
                    };
                    let body_id = body.user_data as u32;
                    match recipe.kind {
                        EFFECTOR_AREA | EFFECTOR_POINT => targets.push((body_id, (other_collider.user_data >> 32) as u64, parent, other, handle)),
                        EFFECTOR_BUOYANCY => {
                            if shared && !seen.insert(other.into_raw_parts()) {
                                continue;
                            }

                            if let Some((area, centroid)) = submerged(other_collider.shape(), other_collider.position(), level) {
                                let gravity = self.physics.gravity * body.gravity_scale();
                                let lever = centroid - body.center_of_mass();
                                let point_velocity = body.linvel() + Vector::new(-body.angvel() * lever.y, body.angvel() * lever.x);
                                let force = -gravity * (recipe.density * area) - point_velocity * (recipe.linear_damping * area) + direction(recipe.flow_angle) * (recipe.flow_magnitude * area);
                                actions.push(EffectorAction::Force(parent, force, Some(centroid)));
                                if recipe.angular_damping > 0.0 {
                                    actions.push(EffectorAction::Torque(parent, -recipe.angular_damping * area * body.angvel()));
                                }
                            }
                        }
                        _ => {}
                    }
                }
            }

            targets.sort_by_key(|(body_id, order, _, _, _)| (*body_id, *order));
            targets.dedup_by_key(|(body_id, _, _, _, _)| *body_id);
            for (_, _, parent, target_collider, effector_collider) in targets {
                let body = match self.physics.bodies.get(parent) {
                    Some(body) => body,
                    None => continue,
                };
                let target_point = match recipe.force_target {
                    SELECT_COLLIDER => self.physics.colliders.get(target_collider).map(|found| found.position() * found.mass_properties().local_com),
                    _ => None,
                };
                if recipe.linear_damping > 0.0 || recipe.angular_damping > 0.0 {
                    actions.push(EffectorAction::Damp(parent, 1.0 / (1.0 + seconds * recipe.linear_damping), 1.0 / (1.0 + seconds * recipe.angular_damping)));
                }

                let force = if recipe.kind == EFFECTOR_AREA {
                    let angle = if recipe.global_angle != 0 { recipe.force_angle } else { owner_angle + recipe.rotation + recipe.force_angle };
                    direction(angle) * recipe.force_magnitude
                } else {
                    let source = match recipe.force_source {
                        SELECT_COLLIDER => match self.physics.colliders.get(effector_collider) {
                            Some(found) => found.position() * found.mass_properties().local_com,
                            None => continue,
                        },
                        _ => match owner {
                            Some(owner) if owner.is_dynamic() => owner.center_of_mass(),
                            Some(owner) => owner.translation(),
                            None => Vector::new(recipe.origin[0], recipe.origin[1]),
                        },
                    };
                    let delta = target_point.unwrap_or(body.center_of_mass()) - source;
                    let distance = delta.length();
                    if distance <= 0.0 {
                        continue;
                    }

                    delta * (recipe.force_magnitude * falloff(recipe.force_mode, distance * recipe.distance_scale) / distance)
                };
                actions.push(EffectorAction::Force(parent, force, target_point));
            }
        }

        actions
    }

    fn surface_actions(&self, handle: ColliderHandle, recipe: &FrEffector2D, actions: &mut Vec<EffectorAction>) {
        for pair in self.physics.narrow_phase.contact_pairs_with(handle) {
            if !pair.has_any_active_contact() {
                continue;
            }

            let other = if pair.collider1 == handle { pair.collider2 } else { pair.collider1 };
            let (parent, body, _) = match self.dynamic_parent(other) {
                Some(found) => found,
                None => continue,
            };
            let manifold = match pair.manifolds().iter().find(|manifold| !manifold.data.solver_contacts.is_empty()) {
                Some(manifold) => manifold,
                None => continue,
            };
            let normal = if pair.collider1 == handle { manifold.data.normal } else { -manifold.data.normal };
            let tangent = Vector::new(normal.y, -normal.x);
            let change = recipe.force_scale * (recipe.speed - body.linvel().dot(tangent));
            if recipe.contact_force != 0 {
                let first = match self.physics.colliders.get(pair.collider1) {
                    Some(first) => first,
                    None => continue,
                };
                if manifold.points.is_empty() {
                    continue;
                }

                let pose1 = manifold.subshape_pos1().map_or(*first.position(), |sub| *first.position() * *sub);
                let mut point = Vector::ZERO;
                for contact in manifold.points.iter() {
                    point += pose1 * contact.local_p1;
                }

                point /= manifold.points.len() as f32;
                actions.push(EffectorAction::Impulse(parent, tangent * (change * body.mass()), point));
            } else {
                actions.push(EffectorAction::Velocity(parent, tangent * change));
            }
        }
    }

    fn apply_effector_actions(&mut self, actions: Vec<EffectorAction>) {
        for action in actions {
            match action {
                EffectorAction::Damp(handle, linear, angular) => {
                    if let Some(body) = self.physics.bodies.get_mut(handle) {
                        let velocity = body.linvel() * linear;
                        let spin = body.angvel() * angular;
                        body.set_linvel(velocity, true);
                        body.set_angvel(spin, true);
                    }
                }
                EffectorAction::Force(handle, force, point) => {
                    if let Some(body) = self.physics.bodies.get_mut(handle) {
                        match point {
                            Some(point) => body.add_force_at_point(force, point, true),
                            None => body.add_force(force, true),
                        }
                    }
                }
                EffectorAction::Torque(handle, torque) => {
                    if let Some(body) = self.physics.bodies.get_mut(handle) {
                        body.add_torque(torque, true);
                    }
                }
                EffectorAction::Velocity(handle, change) => {
                    if let Some(body) = self.physics.bodies.get_mut(handle) {
                        let velocity = body.linvel() + change;
                        body.set_linvel(velocity, true);
                    }
                }
                EffectorAction::Impulse(handle, impulse, point) => {
                    if let Some(body) = self.physics.bodies.get_mut(handle) {
                        body.apply_impulse_at_point(impulse, point, true);
                    }
                }
            }
        }
    }

    fn effector_slots(&self, group: u32, colliders: &[u32]) -> Option<Vec<u32>> {
        let slots: Vec<u32> = self.statics.iter().enumerate().filter(|(_, slot)| slot.group == group && slot.handle.is_some()).map(|(index, _)| index as u32).collect();
        colliders.iter().map(|index| slots.get(*index as usize).copied()).collect()
    }

    fn add_effector(&mut self, body: u32, group: u32, colliders: &[u32], recipe: FrEffector2D) -> u32 {
        if !valid_effector(&recipe) || colliders.is_empty() || (body == 0) == (group == 0) {
            return 0;
        }

        let resolved = if body != 0 {
            let count = match self.bodies.get(&body) {
                Some(entry) => entry.recipe.colliders.len() as u32,
                None => return 0,
            };
            if colliders.iter().any(|index| *index >= count) {
                return 0;
            }

            colliders.to_vec()
        } else {
            match self.effector_slots(group, colliders) {
                Some(slots) => slots,
                None => return 0,
            }
        };
        let unique: BTreeSet<u32> = resolved.iter().copied().collect();
        if unique.len() != resolved.len() {
            return 0;
        }

        let taken = self.effectors.values().any(|entry| entry.body == body && entry.colliders.iter().any(|index| unique.contains(index)));
        if taken {
            return 0;
        }

        let id = self.next_effector;
        self.next_effector += 1;
        self.effectors.insert(id, EffectorEntry { body, group, colliders: resolved, recipe });
        id
    }

    fn remove_effector(&mut self, id: u32) -> bool {
        match self.effectors.remove(&id) {
            Some(entry) => {
                if entry.recipe.use_collider_mask != 0 {
                    self.restore_groups(&entry);
                }

                true
            }
            None => false,
        }
    }

    fn set_effector(&mut self, id: u32, recipe: FrEffector2D) -> bool {
        if !valid_effector(&recipe) {
            return false;
        }

        let entry = match self.effectors.get(&id) {
            Some(entry) => entry.clone(),
            None => return false,
        };
        if entry.recipe.use_collider_mask != 0 && recipe.use_collider_mask == 0 {
            self.restore_groups(&entry);
        }

        if let Some(found) = self.effectors.get_mut(&id) {
            found.recipe = recipe;
        }

        true
    }

    fn restore_effectors(&mut self, saved: Vec<(u32, EffectorEntry)>) {
        let saved: BTreeMap<u32, EffectorEntry> = saved.into_iter().collect();
        for (id, entry) in &saved {
            if !self.effectors.contains_key(id) && entry.recipe.use_collider_mask != 0 {
                self.restore_groups(entry);
            }
        }

        let current: Vec<u32> = self.effectors.keys().copied().collect();
        for id in current {
            let saved_recipe = saved.get(&id).map(|entry| entry.recipe);
            let previous = self.effectors.get(&id).map(|entry| entry.clone());
            if let (Some(recipe), Some(previous)) = (saved_recipe, previous) {
                if previous.recipe.use_collider_mask == 0 || recipe.use_collider_mask == 0 {
                    self.restore_groups(&previous);
                }

                if let Some(found) = self.effectors.get_mut(&id) {
                    found.recipe = recipe;
                }
            }
        }
    }

    fn add_static(&mut self, colliders: Vec<ColliderRecipe>) -> Option<(u32, u32)> {
        let first = self.statics.len() as u32;
        let mut built = Vec::with_capacity(colliders.len());
        for (offset, recipe) in colliders.iter().enumerate() {
            built.push(build_collider(recipe, &self.layers, 1.0, collider_tag(0, first + offset as u32))?);
        }

        let group = self.next_group;
        self.next_group += 1;
        for (collider, recipe) in built.into_iter().zip(colliders) {
            let handle = self.physics.insert_collider(collider, None);
            self.dirty.insert(handle.into_raw_parts());
            self.statics.push(StaticSlot { group, recipe, handle: Some(handle) });
        }

        Some((group, first))
    }

    fn remove_static(&mut self, group: u32) -> bool {
        let mut removed = Vec::new();
        for slot in self.statics.iter_mut().filter(|slot| slot.group == group) {
            if let Some(handle) = slot.handle.take() {
                removed.push(handle);
            }
        }

        for handle in &removed {
            self.physics.remove_collider(*handle);
        }

        self.effectors.retain(|_, entry| entry.group != group);
        !removed.is_empty()
    }

    fn restore_statics(&mut self, saved: &[(u32, u32, u32)]) {
        let saved: BTreeMap<u32, ColliderHandle> = saved
            .iter()
            .map(|(index, raw, generation)| (*index, ColliderHandle::from_raw_parts(*raw, *generation)))
            .collect();
        for (index, handle) in &saved {
            if self.statics.get(*index as usize).map_or(true, |slot| slot.handle.is_none()) {
                self.physics.remove_collider(*handle);
            }
        }

        for index in 0..self.statics.len() {
            if self.statics[index].handle.is_none() {
                continue;
            }

            match saved.get(&(index as u32)) {
                Some(handle) => self.statics[index].handle = Some(*handle),
                None => {
                    if let Some(collider) = build_collider(&self.statics[index].recipe, &self.layers, 1.0, collider_tag(0, index as u32)) {
                        let handle = self.physics.insert_collider(collider, None);
                        self.dirty.insert(handle.into_raw_parts());
                        self.statics[index].handle = Some(handle);
                    }
                }
            }
        }
    }

    fn create_body(&mut self, recipe: BodyRecipe, position: [f32; 2], rotation: f32) -> u32 {
        let id = self.next_id;
        match self.insert_body(id, &recipe, position, rotation) {
            Some(handle) => {
                self.next_id += 1;
                self.bodies.insert(id, BodyEntry { handle, recipe, rewindable: true });
                id
            }
            None => 0,
        }
    }

    fn insert_body(&mut self, id: u32, recipe: &BodyRecipe, position: [f32; 2], rotation: f32) -> Option<RigidBodyHandle> {
        let mut built = Vec::with_capacity(recipe.colliders.len());
        for (index, collider) in recipe.colliders.iter().enumerate() {
            built.push(build_collider(collider, &self.layers, 1.0, collider_tag(id, index as u32))?);
        }

        let builder = match recipe.kind {
            KIND_DYNAMIC => RigidBodyBuilder::dynamic(),
            KIND_KINEMATIC => RigidBodyBuilder::kinematic_position_based(),
            _ => RigidBodyBuilder::fixed(),
        };
        let builder = builder
            .locked_axes(locked_axes(recipe.locks))
            .gravity_scale(recipe.gravity_scale)
            .linear_damping(recipe.linear_damping)
            .angular_damping(recipe.angular_damping)
            .ccd_enabled(recipe.ccd);
        let handle = self.physics.insert_body(builder.pose(pose(position, rotation)).user_data(u128::from(id)).build());
        let mut collider_handles = Vec::with_capacity(built.len());
        for collider in built {
            let collider_handle = self.physics.insert_collider(collider, Some(handle));
            self.dirty.insert(collider_handle.into_raw_parts());
            collider_handles.push(collider_handle);
        }

        if recipe.kind == KIND_DYNAMIC && recipe.mass > 0.0 {
            let body = self.physics.bodies.get_mut(handle)?;
            body.recompute_mass_properties_from_colliders(&self.physics.colliders);
            let computed = body.mass();
            if computed > 0.0 {
                let density = recipe.mass / computed;
                for collider_handle in &collider_handles {
                    if let Some(collider) = self.physics.colliders.get_mut(*collider_handle) {
                        collider.set_density(density);
                    }
                }

                let body = self.physics.bodies.get_mut(handle)?;
                body.recompute_mass_properties_from_colliders(&self.physics.colliders);
            }
        }

        Some(handle)
    }

    fn remove_body(&mut self, id: u32) -> bool {
        match self.bodies.remove(&id) {
            Some(entry) => {
                self.physics.remove_body(entry.handle);
                self.joints.retain(|_, joint| joint.body1 != id && joint.body2 != id);
                self.effectors.retain(|_, effector| effector.body != id);
                let partners: Vec<u32> = self.ignored.iter().filter_map(|(first, second)| if *first == id { Some(*second) } else if *second == id { Some(*first) } else { None }).collect();
                self.ignored.retain(|(first, second)| *first != id && *second != id);
                for partner in partners {
                    self.refresh_pair_hooks(partner);
                }

                true
            }
            None => false,
        }
    }

    fn joint_body(&mut self, id: u32) -> Option<RigidBodyHandle> {
        if id != 0 {
            return self.bodies.get(&id).map(|entry| entry.handle);
        }

        if self.anchor.is_none() {
            self.anchor = Some(self.physics.insert_body(RigidBodyBuilder::fixed().build()));
        }

        self.anchor
    }

    fn create_joint(&mut self, body1: u32, body2: u32, recipe: FrJoint2D) -> u32 {
        if body1 == 0 || body1 == body2 || !self.bodies.contains_key(&body1) || (body2 != 0 && !self.bodies.contains_key(&body2)) {
            return 0;
        }

        let joint = match build_joint(&recipe) {
            Some(joint) => joint,
            None => return 0,
        };
        let (handle1, handle2) = match (self.joint_body(body1), self.joint_body(body2)) {
            (Some(handle1), Some(handle2)) => (handle1, handle2),
            _ => return 0,
        };
        let handle = self.physics.insert_impulse_joint(handle1, handle2, joint);
        let id = self.next_joint;
        self.next_joint += 1;
        self.joints.insert(id, JointEntry { handle, body1, body2, recipe, broken: false });
        id
    }

    fn remove_joint(&mut self, id: u32) -> bool {
        match self.joints.remove(&id) {
            Some(entry) => {
                self.physics.remove_impulse_joint(entry.handle);
                true
            }
            None => false,
        }
    }

    fn set_joint(&mut self, id: u32, recipe: FrJoint2D) -> bool {
        let joint = match build_joint(&recipe) {
            Some(joint) => joint,
            None => return false,
        };
        let entry = match self.joints.get_mut(&id) {
            Some(entry) => entry,
            None => return false,
        };
        match self.physics.impulse_joints.get_mut(entry.handle, true) {
            Some(found) => {
                found.data = joint;
                if entry.broken {
                    found.data.set_enabled(false);
                }

                entry.recipe = recipe;
                true
            }
            None => false,
        }
    }

    fn restore_joints(&mut self, saved: Vec<(u32, u32, u32, FrJoint2D, bool)>) {
        let saved: BTreeMap<u32, (ImpulseJointHandle, FrJoint2D, bool)> = saved
            .into_iter()
            .map(|(id, index, generation, recipe, broken)| (id, (ImpulseJointHandle::from_raw_parts(index, generation), recipe, broken)))
            .collect();
        let current = std::mem::take(&mut self.joints);
        self.broken.clear();
        for (id, (handle, _, _)) in &saved {
            if !current.contains_key(id) {
                self.physics.remove_impulse_joint(*handle);
            }
        }

        for (id, entry) in current {
            if let Some((handle, recipe, broken)) = saved.get(&id) {
                if self.physics.impulse_joints.get(*handle).is_some() {
                    self.joints.insert(id, JointEntry { handle: *handle, body1: entry.body1, body2: entry.body2, recipe: *recipe, broken: *broken });
                    continue;
                }
            }

            if let (Some(joint), Some(handle1), Some(handle2)) = (build_joint(&entry.recipe), self.joint_body(entry.body1), self.joint_body(entry.body2)) {
                let handle = self.physics.insert_impulse_joint(handle1, handle2, joint);
                self.joints.insert(id, JointEntry { handle, broken: false, ..entry });
            }
        }
    }

    fn break_joints(&mut self, seconds: f32) {
        self.broken.clear();
        let substep = substep(seconds, self.physics.integration_parameters.num_solver_iterations);
        for (id, entry) in self.joints.iter_mut() {
            if entry.broken || !breakable(entry.recipe.break_force, entry.recipe.break_torque) {
                continue;
            }

            let exceeded = self.physics.impulse_joints.get(entry.handle).is_some_and(|joint| {
                let (linear, angular) = joint_load(joint, &self.physics.bodies);
                exceeds(linear, angular, substep, entry.recipe.break_force, entry.recipe.break_torque)
            });
            if !exceeded {
                continue;
            }

            if entry.recipe.break_reports_only == 0 {
                if let Some(joint) = self.physics.impulse_joints.get_mut(entry.handle, true) {
                    joint.data.set_enabled(false);
                }

                entry.broken = true;
            }

            self.broken.push(*id);
        }
    }

    fn sync_dirty(&mut self) {
        for (index, generation) in &self.dirty {
            let handle = ColliderHandle::from_raw_parts(*index, *generation);
            let pose = match self.physics.colliders.get(handle) {
                Some(collider) if !collider.is_enabled() || !self.parent_enabled(collider) => continue,
                Some(collider) => match (collider.parent().and_then(|parent| self.physics.bodies.get(parent)), collider.position_wrt_parent()) {
                    (Some(body), Some(local)) => *body.position() * *local,
                    _ => *collider.position(),
                },
                None => continue,
            };
            if let Some(collider) = self.physics.colliders.get_mut(handle) {
                collider.set_position(pose);
                let aabb = collider.compute_aabb();
                self.physics.broad_phase.set_aabb(&self.physics.integration_parameters, handle, aabb);
            }
        }
    }

    fn move_character(&mut self, id: u32, desired: Vector, seconds: f32, settings: &FrCharacterSettings2D, filter: &FrQueryFilter) -> Option<FrCharacterMove2D> {
        if !seconds.is_finite() || seconds < 0.0 || !desired.is_finite() {
            return None;
        }

        let controller = controller_of(settings)?;
        let handle = self.bodies.get(&id)?.handle;
        let body = self.physics.bodies.get(handle)?;
        if !body.is_kinematic() {
            return None;
        }

        let mut solid = body.colliders().iter().copied().filter(|collider| self.physics.colliders.get(*collider).is_some_and(|collider| !collider.is_sensor()));
        let collider_handle = solid.next()?;
        if solid.next().is_some() {
            return None;
        }

        let collider = self.physics.colliders.get(collider_handle)?;
        let shape = collider.shared_shape().clone();
        if !matches!(shape.shape_type(), ShapeType::Ball | ShapeType::Cuboid | ShapeType::Capsule) {
            return None;
        }

        let groups = collider.collision_groups();
        let character_pose = *body.position() * *collider.position_wrt_parent()?;
        let excluded = if filter.exclude_body == 0 { None } else { self.bodies.get(&filter.exclude_body).map(|entry| entry.handle) };
        self.sync_dirty();

        let layer_mask = filter.layer_mask;
        let platforms = self.one_way_platforms();
        let mut passed: BTreeSet<(u32, u32)> = platforms
            .iter()
            .filter(|(platform, _)| {
                self.physics.colliders.get(*platform).is_some_and(|collider| {
                    query::intersection_test(&character_pose, &*shape, collider.position(), collider.shape()).is_ok_and(|found| found.intersecting)
                })
            })
            .map(|(platform, _)| platform.into_raw_parts())
            .collect();
        let (movement, collisions) = loop {
            let skipped = passed.clone();
            let predicate = move |collider_handle: ColliderHandle, collider: &Collider| {
                collider.collision_groups().memberships.bits() & layer_mask != 0
                    && (excluded.is_none() || collider.parent() != excluded)
                    && !skipped.contains(&collider_handle.into_raw_parts())
            };
            let query_filter = QueryFilter::new().exclude_sensors().exclude_rigid_body(handle).groups(groups).predicate(&predicate);
            let mut collisions = Vec::new();
            let movement = {
                let pipeline = self.physics.broad_phase.as_query_pipeline(
                    self.physics.narrow_phase.query_dispatcher(),
                    &self.physics.bodies,
                    &self.physics.colliders,
                    query_filter,
                );
                controller.move_shape(seconds, &pipeline, &*shape, &character_pose, desired, |collision| collisions.push(collision))
            };
            let crossed = collisions.iter().find_map(|collision: &CharacterCollision| {
                platforms
                    .iter()
                    .find(|(platform, _)| *platform == collision.handle)
                    .filter(|(_, (up, arc))| !within_arc(collision.hit.normal1, *up, *arc))
                    .map(|(platform, _)| platform.into_raw_parts())
            });
            match crossed {
                Some(platform) if passed.insert(platform) => continue,
                _ => break (movement, collisions),
            }
        };
        let skipped = passed;
        let predicate = move |collider_handle: ColliderHandle, collider: &Collider| {
            collider.collision_groups().memberships.bits() & layer_mask != 0
                && (excluded.is_none() || collider.parent() != excluded)
                && !skipped.contains(&collider_handle.into_raw_parts())
        };
        let query_filter = QueryFilter::new().exclude_sensors().exclude_rigid_body(handle).groups(groups).predicate(&predicate);

        let sliding = movement.translation.dot(controller.up) < 0.0
            && collisions.iter().any(|collision| slides_on(collision.hit.normal1.dot(controller.up), settings.min_slope_slide_angle));
        if settings.push_mass > 0.0 && !collisions.is_empty() {
            let mut pipeline = self.physics.broad_phase.as_query_pipeline_mut(
                self.physics.narrow_phase.query_dispatcher(),
                &mut self.physics.bodies,
                &mut self.physics.colliders,
                query_filter,
            );
            controller.solve_character_collision_impulses(seconds, &mut pipeline, &*shape, settings.push_mass, &collisions);
        }

        let body = self.physics.bodies.get_mut(handle)?;
        let target = body.translation() + movement.translation;
        body.set_next_kinematic_translation(target);
        Some(FrCharacterMove2D {
            moved: [movement.translation.x, movement.translation.y],
            grounded: movement.grounded as u32,
            sliding: sliding as u32,
        })
    }

    fn one_way_platforms(&self) -> Vec<(ColliderHandle, (Vector, f32))> {
        let mut found = Vec::new();
        for entry in self.effectors.values() {
            let recipe = &entry.recipe;
            if recipe.kind != EFFECTOR_PLATFORM || recipe.one_way == 0 {
                continue;
            }

            let owner_angle = self.owner_frame(entry).0.rotation.angle();
            let up = up_of(owner_angle + recipe.rotation + recipe.rotational_offset);
            for collider in &entry.colliders {
                if let Some(handle) = self.effector_collider(entry, *collider) {
                    found.push((handle, (up, recipe.surface_arc)));
                }
            }
        }

        found
    }

    fn body(&self, id: u32) -> Option<&RigidBody> {
        let entry = self.bodies.get(&id)?;
        self.physics.bodies.get(entry.handle)
    }

    fn body_mut(&mut self, id: u32) -> Option<&mut RigidBody> {
        let entry = self.bodies.get(&id)?;
        self.physics.bodies.get_mut(entry.handle)
    }

    fn state(&self, id: u32) -> Option<FrBodyState2D> {
        self.body(id).map(state_of)
    }

    fn set_state(&mut self, id: u32, state: &FrBodyState2D) -> bool {
        match self.body_mut(id) {
            Some(body) => {
                apply_state(body, state);
                self.written.insert(id);
                self.mark_dirty(id);
                true
            }
            None => false,
        }
    }

    fn set_kind(&mut self, id: u32, kind: u32) -> bool {
        match self.body_mut(id) {
            Some(body) => {
                body.set_body_type(body_type(kind), true);
                self.written.insert(id);
                true
            }
            None => false,
        }
    }

    fn mark_dirty(&mut self, id: u32) {
        let colliders: Vec<(u32, u32)> = match self.body(id) {
            Some(body) => body.colliders().iter().map(|handle| handle.into_raw_parts()).collect(),
            None => return,
        };
        self.dirty.extend(colliders);
    }

    fn kind(&self, id: u32) -> Option<u32> {
        self.body(id).map(|body| kind_of(body.body_type()))
    }

    fn set_enabled(&mut self, id: u32, enabled: bool) -> bool {
        match self.body_mut(id) {
            Some(body) => {
                let changed = body.is_enabled() != enabled;
                body.set_enabled(enabled);
                if changed {
                    self.written.insert(id);
                    self.mark_dirty(id);
                }

                true
            }
            None => false,
        }
    }

    fn is_enabled(&self, id: u32) -> Option<bool> {
        self.body(id).map(|body| body.is_enabled())
    }

    fn enabled_body_mut(&mut self, id: u32) -> Option<Option<&mut RigidBody>> {
        let body = self.body_mut(id)?;
        Some(if body.is_enabled() { Some(body) } else { None })
    }

    fn set_collision_ignored(&mut self, first: u32, second: u32, ignored: bool) -> i32 {
        if !self.bodies.contains_key(&first) || !self.bodies.contains_key(&second) {
            return IGNORE_UNKNOWN_BODY;
        }

        if first == second {
            return IGNORE_SAME_BODY;
        }

        if ignored {
            self.ignored.insert(ordered_pair(first, second));
        } else {
            self.ignored.remove(&ordered_pair(first, second));
        }

        self.refresh_pair_hooks(first);
        self.refresh_pair_hooks(second);
        IGNORE_DONE
    }

    fn bounds(&self, id: u32) -> Option<[f32; 4]> {
        let body = self.body(id)?;
        let center = body.translation();
        let point = [center.x, center.y, center.x, center.y];
        if !body.is_enabled() {
            return Some(point);
        }

        let mut found: Option<(Vector, Vector)> = None;
        for handle in body.colliders() {
            if let Some(collider) = self.physics.colliders.get(*handle) {
                let aabb = collider.shape().compute_aabb(&self.pose_of(collider));
                found = Some(match found {
                    Some((mins, maxs)) => (mins.min(aabb.mins), maxs.max(aabb.maxs)),
                    None => (aabb.mins, aabb.maxs),
                });
            }
        }

        Some(found.map_or(point, |(mins, maxs)| [mins.x, mins.y, maxs.x, maxs.y]))
    }

    fn refresh_pair_hooks(&mut self, id: u32) {
        let wanted = self.ignored.iter().any(|(first, second)| *first == id || *second == id);
        let colliders: Vec<ColliderHandle> = match self.body(id) {
            Some(body) => body.colliders().to_vec(),
            None => return,
        };
        for handle in colliders {
            let present = match self.physics.colliders.get(handle) {
                Some(collider) => collider.active_hooks().contains(pair_hooks()),
                None => continue,
            };
            if present != wanted {
                if let Some(collider) = self.physics.colliders.get_mut(handle) {
                    let hooks = if wanted { collider.active_hooks() | pair_hooks() } else { collider.active_hooks() - pair_hooks() };
                    collider.set_active_hooks(hooks);
                    let groups = collider.collision_groups();
                    collider.set_collision_groups(InteractionGroups::none());
                    collider.set_collision_groups(groups);
                }
            }
        }
    }

    fn parent_enabled(&self, collider: &Collider) -> bool {
        collider.parent().and_then(|parent| self.physics.bodies.get(parent)).map_or(true, |body| body.is_enabled())
    }

    fn collect_moved(&mut self) -> usize {
        let mut moved: BTreeSet<u32> = std::mem::take(&mut self.written);
        for (_, body) in self.physics.active_bodies() {
            moved.insert(body.user_data as u32);
        }
        self.moved = moved.into_iter().filter(|id| self.bodies.contains_key(id)).collect();
        self.moved.len()
    }

    fn snapshot(&mut self) -> usize {
        let handles = self
            .bodies
            .iter()
            .map(|(id, entry)| {
                let (index, generation) = entry.handle.into_raw_parts();
                (*id, index, generation)
            })
            .collect();
        let statics = self
            .statics
            .iter()
            .enumerate()
            .filter_map(|(index, slot)| {
                slot.handle.map(|handle| {
                    let (raw, generation) = handle.into_raw_parts();
                    (index as u32, raw, generation)
                })
            })
            .collect();
        let dirty = self.dirty.iter().copied().collect();
        let joints = self
            .joints
            .iter()
            .map(|(id, entry)| {
                let (index, generation) = entry.handle.into_raw_parts();
                (*id, index, generation, entry.recipe, entry.broken)
            })
            .collect();
        let anchor = self.anchor.map(|handle| handle.into_raw_parts());
        let effectors = self.effectors.iter().map(|(id, entry)| (*id, entry)).collect();
        let snapshot = SnapshotRef { format: SNAPSHOT_FORMAT, world: &self.physics, handles, statics, dirty, joints, anchor, effectors };
        self.scratch = bincode::serialize(&snapshot).unwrap_or_default();
        self.scratch.len()
    }

    fn load(&mut self, bytes: &[u8]) -> bool {
        let snapshot: Snapshot = match bincode::deserialize(bytes) {
            Ok(snapshot) => snapshot,
            Err(_) => return false,
        };
        if snapshot.format != SNAPSHOT_FORMAT {
            return false;
        }

        self.written.extend(self.bodies.keys().copied());

        let current: BTreeMap<u32, (FrBodyState2D, u32, bool)> = self
            .bodies
            .keys()
            .filter_map(|id| Some((*id, (self.state(*id)?, self.kind(*id)?, self.is_enabled(*id)?))))
            .collect();
        let saved: BTreeMap<u32, RigidBodyHandle> = snapshot
            .handles
            .iter()
            .map(|(id, index, generation)| (*id, RigidBodyHandle::from_raw_parts(*index, *generation)))
            .collect();
        self.physics = snapshot.world;
        self.anchor = snapshot.anchor.map(|(index, generation)| RigidBodyHandle::from_raw_parts(index, generation));
        self.dirty = snapshot.dirty.into_iter().collect();
        self.query_poses.clear();
        self.query_colliders.clear();
        self.restore_statics(&snapshot.statics);
        let entries = std::mem::take(&mut self.bodies);
        let kept: BTreeSet<u32> = entries.keys().copied().collect();
        for (id, handle) in &saved {
            if !kept.contains(id) {
                self.physics.remove_body(*handle);
            }
        }

        for (id, entry) in entries {
            let (state, kind, enabled) = current.get(&id).copied().unwrap_or((FrBodyState2D::default(), KIND_DYNAMIC, true));
            match saved.get(&id) {
                Some(handle) => {
                    self.bodies.insert(id, BodyEntry { handle: *handle, recipe: entry.recipe, rewindable: entry.rewindable });
                    if !entry.rewindable {
                        if let Some(body) = self.body_mut(id) {
                            body.set_body_type(body_type(kind), true);
                            apply_state(body, &state);
                            body.set_enabled(enabled);
                        }

                        self.mark_dirty(id);
                    }
                }
                None => {
                    if let Some(handle) = self.insert_body(id, &entry.recipe, state.position, state.rotation) {
                        self.bodies.insert(id, BodyEntry { handle, recipe: entry.recipe, rewindable: entry.rewindable });
                        if let Some(body) = self.body_mut(id) {
                            body.set_body_type(body_type(kind), true);
                            apply_state(body, &state);
                            body.set_enabled(enabled);
                        }
                    }
                }
            }
        }

        self.restore_joints(snapshot.joints);
        self.restore_effectors(snapshot.effectors);
        let ids: Vec<u32> = self.bodies.keys().copied().collect();
        for id in ids {
            self.refresh_pair_hooks(id);
        }

        true
    }

    fn hash(&self) -> u64 {
        let mut hasher = StableHasher::new();
        for (id, entry) in &self.bodies {
            if let Some(body) = self.physics.bodies.get(entry.handle) {
                hasher.write_u32(*id);
                hasher.write_u32(kind_of(body.body_type()));
                let state = state_of(body);
                for value in state.position.iter().chain(&[state.rotation]).chain(&state.velocity).chain(&[state.angular_velocity]) {
                    hasher.write_f32(*value);
                }
            }
        }

        hasher.finish()
    }

    fn accepts(&self, collider: &Collider, filter: &FrQueryFilter) -> bool {
        self.parent_enabled(collider)
            && (filter.include_triggers != 0 || !collider.is_sensor())
            && collider.collision_groups().memberships.bits() & filter.layer_mask != 0
            && (filter.exclude_body == 0 || self.owner_of_collider(collider) != filter.exclude_body)
    }

    fn with_pipeline<T>(&self, filter: &FrQueryFilter, bodies_only: bool, run: impl FnOnce(&QueryPipeline) -> T) -> T {
        let predicate = |handle: ColliderHandle, collider: &Collider| {
            !self.dirty.contains(&handle.into_raw_parts())
                && !self.query_colliders.contains(&handle.into_raw_parts())
                && self.accepts(collider, filter)
                && (!bodies_only || self.owner_of_collider(collider) != 0)
        };
        let pipeline = self.physics.broad_phase.as_query_pipeline(
            self.physics.narrow_phase.query_dispatcher(),
            &self.physics.bodies,
            &self.physics.colliders,
            QueryFilter::new().predicate(&predicate),
        );
        run(&pipeline)
    }

    fn dirty_colliders<'a>(&'a self, filter: &'a FrQueryFilter, bodies_only: bool) -> impl Iterator<Item = (ColliderHandle, &'a Collider, Pose)> + 'a {
        let posed = self.query_colliders.iter().filter(move |key| !self.dirty.contains(key));
        self.dirty.iter().chain(posed).filter_map(move |(index, generation)| {
            let handle = ColliderHandle::from_raw_parts(*index, *generation);
            let collider = self.physics.colliders.get(handle)?;
            if self.accepts(collider, filter) && (!bodies_only || self.owner_of_collider(collider) != 0) {
                Some((handle, collider, self.query_pose_of(collider)))
            } else {
                None
            }
        })
    }

    fn raycast(&self, origin: Vector, direction: Vector, max_distance: f32, filter: &FrQueryFilter) -> Option<FrRayHit2D> {
        let length = direction.length();
        if length == 0.0 {
            return None;
        }

        let ray = Ray::new(origin, direction / length);
        let mut best = self.with_pipeline(filter, false, |pipeline| pipeline.cast_ray_and_get_normal(&ray, max_distance, true));
        for (handle, collider, pose) in self.dirty_colliders(filter, false) {
            if let Some(hit) = collider.shape().cast_ray_and_get_normal(&pose, &ray, max_distance, true) {
                if best.map_or(true, |(_, found)| hit.time_of_impact < found.time_of_impact) {
                    best = Some((handle, hit));
                }
            }
        }

        let (collider, hit) = best?;
        let point = ray.point_at(hit.time_of_impact);
        Some(FrRayHit2D {
            body: self.owner_of(collider),
            collider: self.index_of(collider),
            point: [point.x, point.y],
            normal: [hit.normal.x, hit.normal.y],
            distance: hit.time_of_impact,
        })
    }

    fn shape_cast(&self, shape: &dyn Shape, shape_pose: Pose, direction: Vector, max_distance: f32, filter: &FrQueryFilter) -> Option<FrRayHit2D> {
        let length = direction.length();
        if length == 0.0 {
            return None;
        }

        let velocity = direction / length;
        let options = ShapeCastOptions {
            max_time_of_impact: max_distance,
            target_distance: 0.0,
            stop_at_penetration: true,
            compute_impact_geometry_on_penetration: true,
        };
        let mut best = self.with_pipeline(filter, false, |pipeline| {
            pipeline
                .cast_shape(&shape_pose, velocity, shape, options)
                .map(|(handle, hit)| (handle, hit.time_of_impact, hit.witness1, hit.normal1))
        });
        for (handle, collider, pose) in self.dirty_colliders(filter, false) {
            if let Ok(Some(hit)) = query::cast_shapes(&pose, Vector::ZERO, collider.shape(), &shape_pose, velocity, shape, options) {
                if best.map_or(true, |(_, found, _, _)| hit.time_of_impact < found) {
                    best = Some((handle, hit.time_of_impact, pose * hit.witness1, pose.rotation * hit.normal1));
                }
            }
        }

        let (collider, distance, point, normal) = best?;
        Some(FrRayHit2D {
            body: self.owner_of(collider),
            collider: self.index_of(collider),
            point: [point.x, point.y],
            normal: [normal.x, normal.y],
            distance,
        })
    }

    fn overlap(&self, shape: &dyn Shape, shape_pose: Pose, filter: &FrQueryFilter) -> Vec<u32> {
        let mut found = BTreeSet::new();
        self.with_pipeline(filter, true, |pipeline| {
            for (handle, _) in pipeline.intersect_shape(shape_pose, shape) {
                found.insert(self.owner_of(handle));
            }
        });
        for (handle, collider, pose) in self.dirty_colliders(filter, true) {
            if query::intersection_test(&shape_pose, shape, &pose, collider.shape()).is_ok_and(|hit| hit.intersecting) {
                found.insert(self.owner_of(handle));
            }
        }

        found.into_iter().collect()
    }

    fn touching(&self, body: u32, index: u32) -> Vec<FrColliderRef> {
        let handle = match self.collider_of(body, index) {
            Some(handle) if self.is_enabled(body) != Some(false) => handle,
            _ => return Vec::new(),
        };
        let narrow = &self.physics.narrow_phase;
        let mut found = BTreeSet::new();
        if self.physics.colliders.get(handle).is_some_and(|collider| collider.is_sensor()) {
            for (first, second, intersecting) in narrow.intersection_pairs_with(handle) {
                if intersecting {
                    self.insert_other(handle, first, second, &mut found);
                }
            }
        } else {
            for pair in narrow.contact_pairs_with(handle) {
                if pair.has_any_active_contact() {
                    self.insert_other(handle, pair.collider1, pair.collider2, &mut found);
                }
            }
        }

        found.into_iter().collect()
    }

    fn body_contact_points(&self, body: u32, other: u32, filter: &FrQueryFilter) -> Vec<FrContactPoint2D> {
        let mut found = Vec::new();
        if let Some(rigid_body) = self.body(body).filter(|rigid_body| rigid_body.is_enabled()) {
            for handle in rigid_body.colliders() {
                self.contact_points(*handle, |_, collider| self.owner_of_collider(collider) == other && self.accepts(collider, filter), &mut found);
            }
        }

        found
    }

    fn collider_contact_points(&self, body: u32, index: u32, other_body: u32, other_index: u32) -> Vec<FrContactPoint2D> {
        let mut found = Vec::new();
        if self.is_enabled(body) == Some(false) || self.is_enabled(other_body) == Some(false) {
            return found;
        }

        if let (Some(own), Some(other)) = (self.collider_of(body, index), self.collider_of(other_body, other_index)) {
            self.contact_points(own, |handle, _| handle == other, &mut found);
        }

        found
    }

    fn contact_points(&self, own: ColliderHandle, accepts: impl Fn(ColliderHandle, &Collider) -> bool, found: &mut Vec<FrContactPoint2D>) {
        let reach = self.physics.integration_parameters.prediction_distance();
        for pair in self.physics.narrow_phase.contact_pairs_with(own) {
            if !pair.has_any_active_contact() {
                continue;
            }

            let own_first = pair.collider1 == own;
            let other = if own_first { pair.collider2 } else { pair.collider1 };
            let (first, second) = match (self.physics.colliders.get(pair.collider1), self.physics.colliders.get(pair.collider2)) {
                (Some(first), Some(second)) => (first, second),
                _ => continue,
            };
            if !accepts(other, if own_first { second } else { first }) {
                continue;
            }

            for manifold in pair.manifolds() {
                let pose1 = manifold.subshape_pos1().map_or(*first.position(), |sub| *first.position() * *sub);
                let pose2 = manifold.subshape_pos2().map_or(*second.position(), |sub| *second.position() * *sub);
                let outward = pose1.rotation * manifold.local_n1;
                let normal = if own_first { -outward } else { outward };
                for contact in manifold.points.iter() {
                    let on_first = pose1 * contact.local_p1;
                    let on_second = pose2 * contact.local_p2;
                    let depth = (on_first - on_second).dot(outward);
                    if depth <= -reach {
                        continue;
                    }

                    let point = (on_first + on_second) * 0.5;
                    found.push(FrContactPoint2D { point: [point.x, point.y], normal: [normal.x, normal.y], depth });
                }
            }
        }
    }

    fn collider_of(&self, body: u32, index: u32) -> Option<ColliderHandle> {
        if body == 0 {
            return self.statics.get(index as usize).and_then(|slot| slot.handle);
        }

        let tag = collider_tag(body, index);
        self.body(body)?
            .colliders()
            .iter()
            .copied()
            .find(|handle| self.physics.colliders.get(*handle).is_some_and(|collider| collider.user_data == tag))
    }

    fn insert_other(&self, own: ColliderHandle, first: ColliderHandle, second: ColliderHandle, found: &mut BTreeSet<FrColliderRef>) {
        let other = if first == own { second } else { first };
        if let Some(collider) = self.physics.colliders.get(other).filter(|collider| self.parent_enabled(collider)) {
            found.insert(collider_ref(collider.user_data));
        }
    }

    fn set_query_pose(&mut self, id: u32, state: &FrBodyState2D) -> bool {
        let colliders: Vec<(u32, u32)> = match self.body(id) {
            Some(body) => body.colliders().iter().map(|handle| handle.into_raw_parts()).collect(),
            None => return false,
        };
        self.query_poses.insert(id, pose([state.position[0], state.position[1]], state.rotation));
        self.query_colliders.extend(colliders);
        true
    }

    fn clear_query_pose(&mut self, id: u32) -> bool {
        self.query_poses.remove(&id);
        let colliders: Vec<(u32, u32)> = match self.body(id) {
            Some(body) => body.colliders().iter().map(|handle| handle.into_raw_parts()).collect(),
            None => return false,
        };
        for collider in colliders {
            self.query_colliders.remove(&collider);
        }

        true
    }

    fn query_pose_of(&self, collider: &Collider) -> Pose {
        match (self.query_poses.get(&self.owner_of_collider(collider)), collider.position_wrt_parent()) {
            (Some(body), Some(local)) => *body * *local,
            _ => self.pose_of(collider),
        }
    }

    fn pose_of(&self, collider: &Collider) -> Pose {
        match (collider.parent().and_then(|parent| self.physics.bodies.get(parent)), collider.position_wrt_parent()) {
            (Some(body), Some(local)) => *body.position() * *local,
            _ => *collider.position(),
        }
    }

    fn index_of(&self, collider: ColliderHandle) -> u32 {
        self.physics
            .colliders
            .get(collider)
            .filter(|collider| self.owner_of_collider(collider) != 0)
            .map_or(u32::MAX, |collider| collider_ref(collider.user_data).index)
    }

    fn owner_of(&self, collider: ColliderHandle) -> u32 {
        self.physics.colliders.get(collider).map_or(0, |collider| self.owner_of_collider(collider))
    }

    fn owner_of_collider(&self, collider: &Collider) -> u32 {
        collider
            .parent()
            .and_then(|parent| self.physics.bodies.get(parent))
            .map(|body| body.user_data as u32)
            .unwrap_or(0)
    }
}

fn pose(position: [f32; 2], rotation: f32) -> Pose {
    Pose::from_parts(Vector::new(position[0], position[1]), Rotation::new(rotation))
}

const JOINT_AXES: [JointAxis; 3] = [JointAxis::LinX, JointAxis::LinY, JointAxis::AngX];

fn joint_load(joint: &ImpulseJoint, bodies: &RigidBodySet) -> (f32, f32) {
    let (body1, body2) = match (bodies.get(joint.body1()), bodies.get(joint.body2())) {
        (Some(body1), Some(body2)) => (body1, body2),
        _ => return (0.0, 0.0),
    };
    let data = &joint.data;
    let frame1 = *body1.position() * data.local_frame1;
    let frame2 = *body2.position() * data.local_frame2;
    let basis = [frame1.rotation * Vector::X, frame1.rotation * Vector::Y];
    let impulses = [joint.impulses.x, joint.impulses.y, joint.impulses.z];
    let coupled = data.coupled_axes.bits() as usize & JointAxesMask::LIN_AXES.bits() as usize;
    let offset = frame2.translation - frame1.translation;
    let mut coupled_direction = Vector::ZERO;
    let mut coupled_impulse = 0.0;
    let mut linear = Vector::ZERO;
    for (index, axis) in basis.iter().enumerate() {
        let solved = data.limits[index].impulse + data.motors[index].impulse;
        linear += *axis * impulses[index];
        if coupled & (1 << index) != 0 {
            coupled_direction += *axis * axis.dot(offset);
            coupled_impulse += solved;
        } else {
            linear += *axis * solved;
        }
    }

    linear += coupled_direction.normalize_or_zero() * coupled_impulse;
    let angular = impulses[2] + data.limits[2].impulse + data.motors[2].impulse;
    let (body, anchor) = if body1.is_dynamic() { (body1, frame1.translation) } else { (body2, frame2.translation) };
    let about_anchor = angular + (body.center_of_mass() - anchor).perp_dot(linear);
    (linear.length(), about_anchor.abs())
}

fn build_joint(recipe: &FrJoint2D) -> Option<GenericJoint> {
    let all = JointAxesMask::all().bits() as u32;
    let linear = JointAxesMask::LIN_AXES.bits() as u32;
    if !valid_masks(recipe.locked, recipe.limited, recipe.coupled, all, linear) || !valid_threshold(recipe.break_force, recipe.break_torque) {
        return None;
    }

    let mut joint = GenericJoint::new(JointAxesMask::from_bits_truncate(recipe.locked as u8));
    joint.coupled_axes = JointAxesMask::from_bits_truncate(recipe.coupled as u8);
    joint.set_local_frame1(pose(recipe.position1, recipe.rotation1));
    joint.set_local_frame2(pose(recipe.position2, recipe.rotation2));
    joint.set_contacts_enabled(recipe.contacts_enabled != 0);
    if recipe.softness.frequency > 0.0 {
        joint.softness = SpringCoefficients::new(recipe.softness.frequency, recipe.softness.damping_ratio);
    }

    for (index, axis) in JOINT_AXES.iter().enumerate() {
        let bit = 1u32 << index;
        if recipe.limited & bit != 0 {
            let limit = recipe.limits[index];
            if !(limit.min <= limit.max) {
                return None;
            }

            joint.set_limits(*axis, [limit.min, limit.max]);
        }

        let motor = &recipe.motors[index];
        if motor.enabled != 0 && recipe.locked & bit == 0 {
            joint.set_motor_model(*axis, MotorModel::ForceBased);
            joint.set_motor(*axis, motor.target_position, motor.target_velocity, motor.stiffness, motor.damping);
            joint.set_motor_max_force(*axis, motor.max_force);
        }
    }

    Some(joint)
}

fn character_length(length: &FrCharacterLength) -> Option<CharacterLength> {
    if !length.is_valid() {
        return None;
    }

    Some(if length.relative != 0 { CharacterLength::Relative(length.value) } else { CharacterLength::Absolute(length.value) })
}

fn controller_of(settings: &FrCharacterSettings2D) -> Option<KinematicCharacterController> {
    let up = Vector::new(settings.up[0], settings.up[1]).try_normalize()?;
    let offset = character_length(&settings.offset)?;
    if settings.offset.value <= 0.0
        || !valid_angle(settings.max_slope_climb_angle)
        || !valid_angle(settings.min_slope_slide_angle)
        || !valid_amount(settings.normal_nudge_factor)
        || !valid_amount(settings.push_mass)
    {
        return None;
    }

    let autostep = if settings.autostep.enabled != 0 {
        Some(CharacterAutostep {
            max_height: character_length(&settings.autostep.max_height)?,
            min_width: character_length(&settings.autostep.min_width)?,
            include_dynamic_bodies: settings.autostep.include_dynamic_bodies != 0,
        })
    } else {
        None
    };
    let snap_to_ground = if settings.snap_to_ground != 0 { Some(character_length(&settings.snap_distance)?) } else { None };
    Some(KinematicCharacterController {
        up,
        offset,
        slide: settings.slide != 0,
        autostep,
        max_slope_climb_angle: settings.max_slope_climb_angle,
        min_slope_slide_angle: settings.min_slope_slide_angle,
        snap_to_ground,
        normal_nudge_factor: settings.normal_nudge_factor,
    })
}

fn body_type(kind: u32) -> RigidBodyType {
    match kind {
        KIND_DYNAMIC => RigidBodyType::Dynamic,
        KIND_KINEMATIC => RigidBodyType::KinematicPositionBased,
        _ => RigidBodyType::Fixed,
    }
}

fn kind_of(body_type: RigidBodyType) -> u32 {
    match body_type {
        RigidBodyType::Dynamic => KIND_DYNAMIC,
        RigidBodyType::Fixed => KIND_STATIC,
        _ => KIND_KINEMATIC,
    }
}

fn combine_rule(rule: u32) -> CoefficientCombineRule {
    match rule {
        1 => CoefficientCombineRule::Min,
        2 => CoefficientCombineRule::Multiply,
        3 => CoefficientCombineRule::Max,
        4 => CoefficientCombineRule::GeometricMean,
        _ => CoefficientCombineRule::Average,
    }
}

fn state_of(body: &RigidBody) -> FrBodyState2D {
    let translation = body.translation();
    let velocity = body.linvel();
    FrBodyState2D {
        position: [translation.x, translation.y],
        rotation: body.rotation().angle(),
        velocity: [velocity.x, velocity.y],
        angular_velocity: body.angvel(),
    }
}

fn apply_state(body: &mut RigidBody, state: &FrBodyState2D) {
    let translation = Vector::new(state.position[0], state.position[1]);
    let rotation = Rotation::new(state.rotation);
    body.set_translation(translation, true);
    body.set_rotation(rotation, true);
    if body.is_kinematic() {
        body.set_next_kinematic_translation(translation);
        body.set_next_kinematic_rotation(rotation);
    }

    let locked = body.locked_axes();
    let mut velocity = Vector::new(state.velocity[0], state.velocity[1]);
    if locked.contains(LockedAxes::TRANSLATION_LOCKED_X) {
        velocity.x = 0.0;
    }

    if locked.contains(LockedAxes::TRANSLATION_LOCKED_Y) {
        velocity.y = 0.0;
    }

    let angular_velocity = if locked.contains(LockedAxes::ROTATION_LOCKED_Z) { 0.0 } else { state.angular_velocity };
    body.set_linvel(velocity, true);
    body.set_angvel(angular_velocity, true);
}

fn locked_axes(locks: u32) -> LockedAxes {
    let mut axes = LockedAxes::empty();
    axes.set(LockedAxes::TRANSLATION_LOCKED_X, locks & LOCK_POSITION_X != 0);
    axes.set(LockedAxes::TRANSLATION_LOCKED_Y, locks & LOCK_POSITION_Y != 0);
    axes.set(LockedAxes::ROTATION_LOCKED_Z, locks & LOCK_ROTATION != 0);
    axes
}

fn build_collider(recipe: &ColliderRecipe, layers: &[u32; 32], density: f32, tag: u128) -> Option<Collider> {
    let builder = match &recipe.shape {
        ShapeRecipe::Box(half) => ColliderBuilder::cuboid(half[0], half[1]),
        ShapeRecipe::Circle(radius) => ColliderBuilder::ball(*radius),
        ShapeRecipe::Capsule { radius, half_height } => ColliderBuilder::capsule_y(*half_height, *radius),
        ShapeRecipe::ConvexPolygon(points) => ColliderBuilder::convex_hull(points)?,
        ShapeRecipe::Polyline(points) => ColliderBuilder::polyline(points.clone(), None),
    };
    let layer = recipe.layer.min(31) as usize;
    let groups = InteractionGroups::new(
        Group::from_bits_truncate(1u32 << layer),
        Group::from_bits_truncate(layers[layer]),
        InteractionTestMode::And,
    );
    Some(
        builder
            .position(pose(recipe.position, recipe.rotation))
            .friction(recipe.friction)
            .restitution(recipe.restitution)
            .friction_combine_rule(combine_rule(recipe.friction_combine))
            .restitution_combine_rule(combine_rule(recipe.restitution_combine))
            .collision_groups(groups)
            .sensor(recipe.is_trigger)
            .active_collision_types(ActiveCollisionTypes::all() - ActiveCollisionTypes::FIXED_FIXED)
            .density(density)
            .user_data(tag)
            .build(),
    )
}

unsafe fn read_colliders(colliders: *const FrCollider2D, count: u32) -> Option<Vec<ColliderRecipe>> {
    if count == 0 {
        return Some(Vec::new());
    }

    if colliders.is_null() {
        return None;
    }

    let mut recipes = Vec::with_capacity(count as usize);
    for collider in slice::from_raw_parts(colliders, count as usize) {
        let shape = match collider.shape {
            SHAPE_BOX => ShapeRecipe::Box(collider.half_extents),
            SHAPE_CIRCLE => ShapeRecipe::Circle(collider.radius),
            SHAPE_CAPSULE => ShapeRecipe::Capsule { radius: collider.radius, half_height: collider.half_height },
            SHAPE_CONVEX_POLYGON => ShapeRecipe::ConvexPolygon(read_points(collider.points, collider.point_count, 3)?),
            SHAPE_POLYLINE => ShapeRecipe::Polyline(read_points(collider.points, collider.point_count, 2)?),
            _ => return None,
        };
        recipes.push(ColliderRecipe {
            shape,
            position: collider.position,
            rotation: collider.rotation,
            friction: collider.friction,
            restitution: collider.restitution,
            friction_combine: collider.friction_combine,
            restitution_combine: collider.restitution_combine,
            layer: collider.layer,
            is_trigger: collider.is_trigger != 0,
        });
    }

    Some(recipes)
}

unsafe fn read_points(points: *const f32, count: u32, minimum: u32) -> Option<Vec<Vector>> {
    if count < minimum || points.is_null() {
        return None;
    }

    let values = slice::from_raw_parts(points, count as usize * 2);
    Some(values.chunks_exact(2).map(|point| Vector::new(point[0], point[1])).collect())
}

unsafe fn world<'a>(world: *mut World2D) -> Option<&'a mut World2D> {
    world.as_mut()
}

#[no_mangle]
pub extern "C" fn fr2_world_create(gravity_x: f32, gravity_y: f32) -> *mut World2D {
    Box::into_raw(Box::new(World2D::new(Vector::new(gravity_x, gravity_y))))
}

#[no_mangle]
pub unsafe extern "C" fn fr2_world_destroy(world: *mut World2D) {
    if !world.is_null() {
        drop(Box::from_raw(world));
    }
}

#[no_mangle]
pub unsafe extern "C" fn fr2_world_set_layers(world_ptr: *mut World2D, masks: *const u32) -> bool {
    match (world(world_ptr), masks.is_null()) {
        (Some(world), false) => {
            world.layers.copy_from_slice(slice::from_raw_parts(masks, 32));
            true
        }
        _ => false,
    }
}

#[no_mangle]
pub unsafe extern "C" fn fr2_world_step(world_ptr: *mut World2D, seconds: f32) {
    if let Some(world) = world(world_ptr) {
        world.step(seconds);
    }
}

#[no_mangle]
pub unsafe extern "C" fn fr2_world_add_static(world_ptr: *mut World2D, colliders: *const FrCollider2D, count: u32, first: *mut u32) -> u32 {
    let added = match (world(world_ptr), read_colliders(colliders, count)) {
        (Some(world), Some(recipes)) => world.add_static(recipes),
        _ => None,
    };
    match (added, first.as_mut()) {
        (Some((group, index)), Some(out)) => {
            *out = index;
            group
        }
        _ => 0,
    }
}

#[no_mangle]
pub unsafe extern "C" fn fr2_world_remove_static(world_ptr: *mut World2D, group: u32) -> bool {
    world(world_ptr).map_or(false, |world| world.remove_static(group))
}

#[no_mangle]
pub unsafe extern "C" fn fr2_body_create(
    world_ptr: *mut World2D,
    kind: u32,
    x: f32,
    y: f32,
    rotation: f32,
    mass: f32,
    locks: u32,
    gravity_scale: f32,
    linear_damping: f32,
    angular_damping: f32,
    ccd: bool,
    colliders: *const FrCollider2D,
    count: u32,
) -> u32 {
    let world = match world(world_ptr) {
        Some(world) => world,
        None => return 0,
    };
    if count == 0 {
        return 0;
    }

    match read_colliders(colliders, count) {
        Some(recipes) => world.create_body(BodyRecipe { kind: kind.min(KIND_STATIC), mass, locks, gravity_scale, linear_damping, angular_damping, ccd, colliders: recipes }, [x, y], rotation),
        None => 0,
    }
}

#[no_mangle]
pub unsafe extern "C" fn fr2_body_remove(world_ptr: *mut World2D, body: u32) -> bool {
    world(world_ptr).map_or(false, |world| world.remove_body(body))
}

#[no_mangle]
pub unsafe extern "C" fn fr2_joint_create(world_ptr: *mut World2D, body1: u32, body2: u32, joint: *const FrJoint2D) -> u32 {
    match (world(world_ptr), joint.as_ref()) {
        (Some(world), Some(joint)) => world.create_joint(body1, body2, *joint),
        _ => 0,
    }
}

#[no_mangle]
pub unsafe extern "C" fn fr2_joint_remove(world_ptr: *mut World2D, joint: u32) -> bool {
    world(world_ptr).map_or(false, |world| world.remove_joint(joint))
}

#[no_mangle]
pub unsafe extern "C" fn fr2_joint_contains(world_ptr: *mut World2D, joint: u32) -> bool {
    world(world_ptr).map_or(false, |world| world.joints.contains_key(&joint))
}

#[no_mangle]
pub unsafe extern "C" fn fr2_joint_is_broken(world_ptr: *mut World2D, joint: u32) -> bool {
    world(world_ptr).is_some_and(|world| world.joints.get(&joint).is_some_and(|entry| entry.broken))
}

#[no_mangle]
pub unsafe extern "C" fn fr2_joint_broken(world_ptr: *mut World2D, out: *mut u32, capacity: u32) -> u32 {
    let world = match world(world_ptr) {
        Some(world) => world,
        None => return 0,
    };
    let count = world.broken.len().min(capacity as usize);
    if count > 0 && !out.is_null() {
        slice::from_raw_parts_mut(out, count).copy_from_slice(&world.broken[..count]);
    }

    world.broken.len() as u32
}

#[no_mangle]
pub unsafe extern "C" fn fr2_joint_set(world_ptr: *mut World2D, joint: u32, recipe: *const FrJoint2D) -> bool {
    match (world(world_ptr), recipe.as_ref()) {
        (Some(world), Some(recipe)) => world.set_joint(joint, *recipe),
        _ => false,
    }
}

#[no_mangle]
pub unsafe extern "C" fn fr2_effector_add(world_ptr: *mut World2D, body: u32, colliders: *const u32, count: u32, effector: *const FrEffector2D) -> u32 {
    match (world(world_ptr), effector.as_ref(), colliders.is_null() || count == 0) {
        (Some(world), Some(effector), false) => world.add_effector(body, 0, slice::from_raw_parts(colliders, count as usize), *effector),
        _ => 0,
    }
}

#[no_mangle]
pub unsafe extern "C" fn fr2_effector_add_static(world_ptr: *mut World2D, group: u32, colliders: *const u32, count: u32, effector: *const FrEffector2D) -> u32 {
    match (world(world_ptr), effector.as_ref(), colliders.is_null() || count == 0) {
        (Some(world), Some(effector), false) => world.add_effector(0, group, slice::from_raw_parts(colliders, count as usize), *effector),
        _ => 0,
    }
}

#[no_mangle]
pub unsafe extern "C" fn fr2_effector_remove(world_ptr: *mut World2D, effector: u32) -> bool {
    world(world_ptr).map_or(false, |world| world.remove_effector(effector))
}

#[no_mangle]
pub unsafe extern "C" fn fr2_effector_contains(world_ptr: *mut World2D, effector: u32) -> bool {
    world(world_ptr).map_or(false, |world| world.effectors.contains_key(&effector))
}

#[no_mangle]
pub unsafe extern "C" fn fr2_effector_set(world_ptr: *mut World2D, effector: u32, recipe: *const FrEffector2D) -> bool {
    match (world(world_ptr), recipe.as_ref()) {
        (Some(world), Some(recipe)) => world.set_effector(effector, *recipe),
        _ => false,
    }
}

#[no_mangle]
pub unsafe extern "C" fn fr2_body_contains(world_ptr: *mut World2D, body: u32) -> bool {
    world(world_ptr).map_or(false, |world| world.body(body).is_some())
}

#[no_mangle]
pub unsafe extern "C" fn fr2_body_get(world_ptr: *mut World2D, body: u32, state: *mut FrBodyState2D) -> bool {
    match (world(world_ptr).and_then(|world| world.state(body)), state.as_mut()) {
        (Some(found), Some(out)) => {
            *out = found;
            true
        }
        _ => false,
    }
}

#[no_mangle]
pub unsafe extern "C" fn fr2_body_set(world_ptr: *mut World2D, body: u32, state: *const FrBodyState2D) -> bool {
    match (world(world_ptr), state.as_ref()) {
        (Some(world), Some(state)) => world.set_state(body, state),
        _ => false,
    }
}

#[no_mangle]
pub unsafe extern "C" fn fr2_body_set_query_pose(world_ptr: *mut World2D, body: u32, state: *const FrBodyState2D) -> bool {
    match (world(world_ptr), state.as_ref()) {
        (Some(world), Some(state)) => world.set_query_pose(body, state),
        _ => false,
    }
}

#[no_mangle]
pub unsafe extern "C" fn fr2_body_clear_query_pose(world_ptr: *mut World2D, body: u32) -> bool {
    match world(world_ptr) {
        Some(world) => world.clear_query_pose(body),
        None => false,
    }
}

#[no_mangle]
pub unsafe extern "C" fn fr2_body_kind(world_ptr: *mut World2D, body: u32) -> i32 {
    world(world_ptr).and_then(|world| world.kind(body)).map_or(-1, |kind| kind as i32)
}

#[no_mangle]
pub unsafe extern "C" fn fr2_body_set_kind(world_ptr: *mut World2D, body: u32, kind: u32) -> bool {
    world(world_ptr).map_or(false, |world| world.set_kind(body, kind))
}

#[no_mangle]
pub unsafe extern "C" fn fr2_body_mass(world_ptr: *mut World2D, body: u32) -> f32 {
    world(world_ptr).and_then(|world| world.body(body)).map_or(0.0, |body| body.mass())
}

#[no_mangle]
pub unsafe extern "C" fn fr2_body_set_rewindable(world_ptr: *mut World2D, body: u32, rewindable: bool) -> bool {
    match world(world_ptr).and_then(|world| world.bodies.get_mut(&body)) {
        Some(entry) => {
            entry.rewindable = rewindable;
            true
        }
        None => false,
    }
}

#[no_mangle]
pub unsafe extern "C" fn fr2_body_set_enabled(world_ptr: *mut World2D, body: u32, enabled: bool) -> bool {
    world(world_ptr).map_or(false, |world| world.set_enabled(body, enabled))
}

#[no_mangle]
pub unsafe extern "C" fn fr2_body_is_enabled(world_ptr: *mut World2D, body: u32) -> i32 {
    world(world_ptr).and_then(|world| world.is_enabled(body)).map_or(-1, i32::from)
}

#[no_mangle]
pub unsafe extern "C" fn fr2_body_set_collision_ignored(world_ptr: *mut World2D, first: u32, second: u32, ignored: bool) -> i32 {
    world(world_ptr).map_or(IGNORE_UNKNOWN_BODY, |world| world.set_collision_ignored(first, second, ignored))
}

#[no_mangle]
pub unsafe extern "C" fn fr2_body_bounds(world_ptr: *mut World2D, body: u32, bounds: *mut f32) -> bool {
    match (world(world_ptr).and_then(|world| world.bounds(body)), bounds.is_null()) {
        (Some(found), false) => {
            slice::from_raw_parts_mut(bounds, 4).copy_from_slice(&found);
            true
        }
        _ => false,
    }
}

#[no_mangle]
pub unsafe extern "C" fn fr2_body_add_force(world_ptr: *mut World2D, body: u32, x: f32, y: f32) -> bool {
    match world(world_ptr).and_then(|world| world.enabled_body_mut(body)) {
        Some(None) => true,
        Some(Some(body)) => {
            body.add_force(Vector::new(x, y), true);
            true
        }
        None => false,
    }
}

#[no_mangle]
pub unsafe extern "C" fn fr2_body_add_impulse(world_ptr: *mut World2D, body: u32, x: f32, y: f32) -> bool {
    match world(world_ptr).and_then(|world| world.enabled_body_mut(body)) {
        Some(None) => true,
        Some(Some(body)) => {
            body.apply_impulse(Vector::new(x, y), true);
            true
        }
        None => false,
    }
}

#[no_mangle]
pub unsafe extern "C" fn fr2_body_add_torque(world_ptr: *mut World2D, body: u32, torque: f32) -> bool {
    match world(world_ptr).and_then(|world| world.enabled_body_mut(body)) {
        Some(None) => true,
        Some(Some(body)) => {
            body.add_torque(torque, true);
            true
        }
        None => false,
    }
}

#[no_mangle]
pub unsafe extern "C" fn fr2_body_add_torque_impulse(world_ptr: *mut World2D, body: u32, torque_impulse: f32) -> bool {
    match world(world_ptr).and_then(|world| world.enabled_body_mut(body)) {
        Some(None) => true,
        Some(Some(body)) => {
            body.apply_torque_impulse(torque_impulse, true);
            true
        }
        None => false,
    }
}

#[no_mangle]
pub unsafe extern "C" fn fr2_body_add_force_at_point(world_ptr: *mut World2D, body: u32, fx: f32, fy: f32, px: f32, py: f32) -> bool {
    match world(world_ptr).and_then(|world| world.enabled_body_mut(body)) {
        Some(None) => true,
        Some(Some(body)) => {
            body.add_force_at_point(Vector::new(fx, fy), Vector::new(px, py), true);
            true
        }
        None => false,
    }
}

#[no_mangle]
pub unsafe extern "C" fn fr2_body_add_impulse_at_point(world_ptr: *mut World2D, body: u32, ix: f32, iy: f32, px: f32, py: f32) -> bool {
    match world(world_ptr).and_then(|world| world.enabled_body_mut(body)) {
        Some(None) => true,
        Some(Some(body)) => {
            body.apply_impulse_at_point(Vector::new(ix, iy), Vector::new(px, py), true);
            true
        }
        None => false,
    }
}

fn query_shape(shape: &FrQueryShape2D) -> Option<SharedShape> {
    match shape.shape {
        SHAPE_BOX => Some(SharedShape::cuboid(shape.half_extents[0], shape.half_extents[1])),
        SHAPE_CIRCLE => Some(SharedShape::ball(shape.radius)),
        SHAPE_CAPSULE => Some(SharedShape::capsule_y(shape.half_height, shape.radius)),
        _ => None,
    }
}

unsafe fn write_hit(found: Option<FrRayHit2D>, hit: *mut FrRayHit2D) -> bool {
    match (found, hit.as_mut()) {
        (Some(found), Some(out)) => {
            *out = found;
            true
        }
        _ => false,
    }
}

#[no_mangle]
pub unsafe extern "C" fn fr2_character_move(
    world_ptr: *mut World2D,
    body: u32,
    desired_x: f32,
    desired_y: f32,
    seconds: f32,
    settings: *const FrCharacterSettings2D,
    filter: *const FrQueryFilter,
    moved: *mut FrCharacterMove2D,
) -> bool {
    let found = match (world(world_ptr), settings.as_ref(), filter.as_ref()) {
        (Some(world), Some(settings), Some(filter)) => world.move_character(body, Vector::new(desired_x, desired_y), seconds, settings, filter),
        _ => None,
    };
    match (found, moved.as_mut()) {
        (Some(found), Some(out)) => {
            *out = found;
            true
        }
        _ => false,
    }
}

#[no_mangle]
pub unsafe extern "C" fn fr2_world_raycast(
    world_ptr: *mut World2D,
    origin_x: f32,
    origin_y: f32,
    direction_x: f32,
    direction_y: f32,
    max_distance: f32,
    filter: *const FrQueryFilter,
    hit: *mut FrRayHit2D,
) -> bool {
    let found = match (world(world_ptr), filter.as_ref()) {
        (Some(world), Some(filter)) => world.raycast(Vector::new(origin_x, origin_y), Vector::new(direction_x, direction_y), max_distance, filter),
        _ => None,
    };
    write_hit(found, hit)
}

#[no_mangle]
pub unsafe extern "C" fn fr2_world_shape_cast(
    world_ptr: *mut World2D,
    shape: *const FrQueryShape2D,
    x: f32,
    y: f32,
    rotation: f32,
    direction_x: f32,
    direction_y: f32,
    max_distance: f32,
    filter: *const FrQueryFilter,
    hit: *mut FrRayHit2D,
) -> bool {
    let shape = match shape.as_ref().and_then(query_shape) {
        Some(shape) => shape,
        None => return false,
    };
    let found = match (world(world_ptr), filter.as_ref()) {
        (Some(world), Some(filter)) => world.shape_cast(&*shape, pose([x, y], rotation), Vector::new(direction_x, direction_y), max_distance, filter),
        _ => None,
    };
    write_hit(found, hit)
}

#[no_mangle]
pub unsafe extern "C" fn fr2_world_overlap(
    world_ptr: *mut World2D,
    shape: *const FrQueryShape2D,
    x: f32,
    y: f32,
    rotation: f32,
    filter: *const FrQueryFilter,
    bodies: *mut u32,
    capacity: u32,
) -> u32 {
    let shape = match shape.as_ref().and_then(query_shape) {
        Some(shape) => shape,
        None => return 0,
    };
    let found = match (world(world_ptr), filter.as_ref()) {
        (Some(world), Some(filter)) => world.overlap(&*shape, pose([x, y], rotation), filter),
        _ => return 0,
    };
    let count = found.len().min(capacity as usize);
    if count > 0 && !bodies.is_null() {
        slice::from_raw_parts_mut(bodies, count).copy_from_slice(&found[..count]);
    }

    count as u32
}

#[no_mangle]
pub unsafe extern "C" fn fr2_collider_touching(world_ptr: *mut World2D, body: u32, index: u32, out: *mut FrColliderRef, capacity: u32) -> u32 {
    match world(world_ptr) {
        Some(world) => write_refs(&world.touching(body, index), out, capacity),
        None => 0,
    }
}

#[no_mangle]
pub unsafe extern "C" fn fr2_body_contact_points(world_ptr: *mut World2D, body: u32, other: u32, filter: &FrQueryFilter, out: *mut FrContactPoint2D, capacity: u32) -> u32 {
    match world(world_ptr) {
        Some(world) => write_items(&world.body_contact_points(body, other, filter), out, capacity),
        None => 0,
    }
}

#[no_mangle]
pub unsafe extern "C" fn fr2_collider_contact_points(
    world_ptr: *mut World2D,
    body: u32,
    index: u32,
    other_body: u32,
    other_index: u32,
    out: *mut FrContactPoint2D,
    capacity: u32,
) -> u32 {
    match world(world_ptr) {
        Some(world) => write_items(&world.collider_contact_points(body, index, other_body, other_index), out, capacity),
        None => 0,
    }
}

#[no_mangle]
pub unsafe extern "C" fn fr2_world_moved(world_ptr: *mut World2D) -> u32 {
    world(world_ptr).map_or(0, |world| world.collect_moved() as u32)
}

#[no_mangle]
pub unsafe extern "C" fn fr2_world_moved_copy(world_ptr: *mut World2D, bodies: *mut u32, capacity: u32) -> u32 {
    let world = match world(world_ptr) {
        Some(world) => world,
        None => return 0,
    };
    let count = world.moved.len().min(capacity as usize);
    if count > 0 && !bodies.is_null() {
        slice::from_raw_parts_mut(bodies, count).copy_from_slice(&world.moved[..count]);
    }

    count as u32
}

#[no_mangle]
pub unsafe extern "C" fn fr2_world_snapshot(world_ptr: *mut World2D) -> u32 {
    world(world_ptr).map_or(0, |world| world.snapshot() as u32)
}

#[no_mangle]
pub unsafe extern "C" fn fr2_world_snapshot_copy(world_ptr: *mut World2D, bytes: *mut u8, length: u32) -> bool {
    match world(world_ptr) {
        Some(world) if !bytes.is_null() && length as usize == world.scratch.len() => {
            slice::from_raw_parts_mut(bytes, length as usize).copy_from_slice(&world.scratch);
            true
        }
        _ => false,
    }
}

#[no_mangle]
pub unsafe extern "C" fn fr2_world_load(world_ptr: *mut World2D, bytes: *const u8, length: u32) -> bool {
    match world(world_ptr) {
        Some(world) if !bytes.is_null() && length > 0 => world.load(slice::from_raw_parts(bytes, length as usize)),
        _ => false,
    }
}

#[no_mangle]
pub unsafe extern "C" fn fr2_world_hash(world_ptr: *mut World2D) -> u64 {
    world(world_ptr).map_or(0, |world| world.hash())
}
