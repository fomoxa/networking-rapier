using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using BundleFixture;
using Fomoxa.Net;
using Fomoxa.Net.Transports;
using Fomoxa.Networking.Messaging;
using Fomoxa.Networking.Objects;
using Fomoxa.Networking.Sessions;
using Fomoxa.Networking.Simulation;
using Fomoxa.Networking.Standalone;
using Fomoxa.Networking.Transports;
using NUnit.Framework;

namespace Fomoxa.Networking.Rapier.Tests
{
    public sealed class RapierScenesTest
    {
        private const uint ArenaSceneId = 0x00A1_E7A0;
        private const uint LobbySceneId = 0x00B0_B000;
        private static readonly NetworkScene ArenaScene = new NetworkScene(1);
        private static readonly NetworkScene LobbyScene = new NetworkScene(2);
        private const uint BallPrefabId = 0x0000_0B01;
        private const uint SyncedBallPrefabId = 0x0000_0B02;
        private const uint CratePrefabId = 0x0000_0B03;
        private const uint PendulumPrefabId = 0x0000_0B04;
        private const uint Pendulum2DPrefabId = 0x0000_0B05;
        private const float Tick = 1f / 60f;

        [Test]
        public void ASceneFileBuildsTheStaticGeometryOfTheWorldOfItsScene()
        {
            using (var scenes = new RapierScenes())
            {
                scenes.LoadScene(ArenaScene, Arena(ArenaSceneId));
                PhysicsBody ball = scenes.AddBody(Entity(), ArenaScene, Ball(new Vector3(0f, 5f, 0f)));

                Run(scenes, 300);

                CollectionAssert.AreEqual(new[] { ArenaScene }, scenes.Scenes);
                Assert.AreEqual(0.5f, ball.Position.Y, 0.05f);
                Assert.AreEqual(PhysicsBackend.Rapier, scenes.Backend);
            }
        }

        [Test]
        public void TwoInstancesOfOneSceneFileGetTwoWorldsAndUnloadAlone()
        {
            using (var scenes = new RapierScenes())
            {
                scenes.LoadScene(ArenaScene, Arena(ArenaSceneId));
                scenes.LoadScene(LobbyScene, Arena(ArenaSceneId));
                PhysicsBody first = scenes.AddBody(Entity(), ArenaScene, Ball(new Vector3(0f, 2f, 0f)));
                PhysicsBody second = scenes.AddBody(Entity(), LobbyScene, Ball(new Vector3(0f, 2f, 0f)));

                Run(scenes, 120);

                Assert.AreNotSame(scenes.WorldOf(ArenaScene), scenes.WorldOf(LobbyScene));
                Assert.AreEqual(0.5f, first.Position.Y, 0.05f);
                Assert.AreEqual(0.5f, second.Position.Y, 0.05f);

                scenes.UnloadScene(ArenaScene);
                Run(scenes, 60);

                CollectionAssert.AreEqual(new[] { LobbyScene }, scenes.Scenes);
                Assert.AreEqual(0.5f, second.Position.Y, 0.05f);
            }
        }

        [Test]
        public void TheDefaultWorldHoldsTheFilesOfSeveralScenesAndDropsOneOnItsOwn()
        {
            using (var scenes = new RapierScenes())
            {
                SceneFile far = Arena(LobbySceneId);
                far.Colliders[0] = SceneFileGeometry.ToFile(new ColliderDesc(BodyShape.Box(new Vector3(10f, 0.5f, 10f)), new Vector3(100f, -0.5f, 0f), Quaternion.Identity, ColliderMaterial.Default, 0, false));
                scenes.LoadScene(default, Arena(ArenaSceneId));
                scenes.LoadScene(default, far);
                PhysicsBody near = scenes.AddBody(Entity(), default, Ball(new Vector3(0f, 2f, 0f)));
                PhysicsBody away = scenes.AddBody(Entity(), default, Ball(new Vector3(100f, 2f, 0f)));

                Assert.IsTrue(scenes.TryGetFileStatics(default, LobbySceneId, out StaticGroup statics, out StaticGroup statics2D));
                Assert.AreEqual((1, 1), (statics.FirstIndex, statics.Count));
                Assert.IsFalse(statics2D.IsValid);
                Assert.Throws<ArgumentException>(() => scenes.LoadScene(default, Arena(ArenaSceneId)));
                Run(scenes, 120);
                scenes.UnloadSceneFile(LobbySceneId);
                Run(scenes, 120);

                Assert.AreEqual(0.5f, near.Position.Y, 0.05f);
                Assert.Less(away.Position.Y, -1f);
                Assert.IsFalse(scenes.TryGetFileStatics(default, LobbySceneId, out _, out _));
                CollectionAssert.AreEqual(new[] { default(NetworkScene) }, scenes.Scenes);
            }
        }

        [Test]
        public void BodiesOfDifferentScenesLiveInDifferentWorlds()
        {
            using (var scenes = new RapierScenes())
            {
                scenes.LoadScene(ArenaScene, Arena(ArenaSceneId));
                StandaloneEntity inArena = Entity();
                StandaloneEntity inLobby = Entity();
                PhysicsBody resting = scenes.AddBody(inArena, ArenaScene, Ball(new Vector3(0f, 2f, 0f)));
                PhysicsBody falling = scenes.AddBody(inLobby, LobbyScene, Ball(new Vector3(0f, 2f, 0f)));
                var worlds = new List<IPhysicsSimulation>();

                Run(scenes, 120);
                scenes.WorldsOf(inLobby, worlds);

                Assert.AreEqual(0.5f, resting.Position.Y, 0.05f);
                Assert.Less(falling.Position.Y, -1f);
                CollectionAssert.AreEqual(new IPhysicsSimulation[] { scenes.WorldOf(LobbyScene) }, worlds);
                CollectionAssert.AreEqual(new[] { ArenaScene, LobbyScene }, scenes.Scenes);
            }
        }

        [Test]
        public void UnloadingASceneDisposesItsWorldAndRemovingAnEntityRemovesItsBodies()
        {
            using (var scenes = new RapierScenes())
            {
                scenes.LoadScene(ArenaScene, Arena(ArenaSceneId));
                StandaloneEntity left = Entity();
                PhysicsBody first = scenes.AddBody(left, ArenaScene, Ball(Vector3.Zero));
                PhysicsBody second = scenes.AddBody(left, ArenaScene, Ball(Vector3.UnitX * 3f));
                PhysicsBody other = scenes.AddBody(Entity(), ArenaScene, Ball(Vector3.UnitX * 6f));

                scenes.RemoveBodies(left);
                bool otherBeforeUnload = other.IsValid;
                scenes.UnloadScene(ArenaScene);
                var stepping = new List<IPhysicsSimulation>();
                scenes.WorldsToStep(stepping);

                Assert.IsFalse(first.IsValid);
                Assert.IsFalse(second.IsValid);
                Assert.IsTrue(otherBeforeUnload);
                Assert.IsFalse(other.IsValid);
                Assert.IsEmpty(stepping);
                CollectionAssert.IsEmpty(scenes.Scenes);
            }
        }

        [Test]
        public void MovedBodiesLeadBackToTheirEntitiesAndEntitiesThatLoseTheirBodiesAreReportedOnce()
        {
            using (var scenes = new RapierScenes())
            {
                scenes.LoadScene(ArenaScene, Arena(ArenaSceneId));
                StandaloneEntity falling = Entity();
                StandaloneEntity removed = Entity();
                StandaloneEntity unowned = Entity();
                StandaloneEntity flat = Entity();
                scenes.AddBody(falling, ArenaScene, Ball(new Vector3(0f, 3f, 0f)));
                scenes.AddBody2D(flat, ArenaScene, new BodyDesc2D(BodyKind.Dynamic, BodyShape2D.Circle(0.5f), new Vector2(0f, 3f), 0f, 1f));
                scenes.AddBody(falling, ArenaScene, Ball(new Vector3(0f, 5f, 0f)));
                scenes.AddBody(removed, ArenaScene, Ball(new Vector3(4f, 3f, 0f)));
                scenes.AddBody(ArenaScene, Ball(new Vector3(-4f, 3f, 0f)));

                Run(scenes, 1);
                List<INetworkEntity> moving = Moved(scenes);
                scenes.RemoveBodies(removed);
                List<INetworkEntity> afterRemove = Moved(scenes);
                bool removedReports = scenes.ReportsMotion(removed);
                List<INetworkEntity> onceRemoved = Moved(scenes);
                bool fallingReportsBeforeUnload = scenes.ReportsMotion(falling);
                scenes.UnloadScene(ArenaScene);
                List<INetworkEntity> afterUnload = Moved(scenes);

                CollectionAssert.AreEquivalent(new[] { falling, falling, removed, flat }, moving);
                CollectionAssert.AreEquivalent(new[] { falling, falling, removed, flat }, afterRemove);
                Assert.IsFalse(removedReports);
                CollectionAssert.AreEquivalent(new[] { falling, falling, flat }, onceRemoved);
                Assert.IsTrue(fallingReportsBeforeUnload);
                Assert.IsFalse(scenes.ReportsMotion(unowned));
                CollectionAssert.AreEquivalent(new[] { falling, falling, flat }, afterUnload);
                Assert.IsFalse(scenes.ReportsMotion(falling));
            }
        }

        [Test]
        public void AColliderTouchingTheGroundLeadsBackToItsEntityUntilItsBodiesAreRemoved()
        {
            using (var scenes = new RapierScenes())
            {
                scenes.LoadScene(ArenaScene, Arena(ArenaSceneId));
                StandaloneEntity entity = Entity();
                scenes.AddBody(entity, ArenaScene, Ball(new Vector3(0f, 1f, 0f)));
                RapierWorld world = scenes.WorldOf(ArenaScene);
                Run(scenes, 60);
                var touching = new List<RapierCollider>();

                world.Touching(RapierCollider.Static(0), touching);

                Assert.AreEqual(1, touching.Count);
                Assert.AreSame(entity, scenes.EntityOf(world, touching[0].Body));
                Assert.IsNull(scenes.EntityOf(null, touching[0].Body));

                scenes.RemoveBodies(entity);

                Assert.IsNull(scenes.EntityOf(world, touching[0].Body));
            }
        }

        [Test]
        public void AProxyIsKinematicAndKeepsItsStateWhenTheWorldIsLoaded()
        {
            using (var scenes = new RapierScenes())
            {
                StandaloneEntity entity = Entity();
                PhysicsBody body = scenes.AddBody(entity, ArenaScene, Ball(Vector3.Zero));
                RapierWorld world = scenes.WorldOf(ArenaScene);
                PhysicsHistory history = scenes.HistoryOf(world, 4);

                scenes.PlaceProxy(entity, body);
                PhysicsSnapshot snapshot = world.CreateSnapshot();
                world.Save(snapshot);
                body.Position = new Vector3(4f, 0f, 0f);
                world.Load(snapshot);
                bool proxyKinematic = body.IsKinematic;
                scenes.EndProxy(entity);

                Assert.IsTrue(proxyKinematic);
                Assert.AreEqual(4f, body.Position.X, 1e-5f);
                Assert.IsFalse(body.IsKinematic);
                Assert.AreSame(history, scenes.HistoryOf(world, 4));
            }
        }

        [Test]
        public void OnlyTheNamedBodyOfAnEntityBecomesAProxy()
        {
            using (var scenes = new RapierScenes())
            {
                StandaloneEntity entity = Entity();
                PhysicsBody root = scenes.AddBody(entity, ArenaScene, Ball(Vector3.Zero));
                PhysicsBody limb = scenes.AddBody(entity, ArenaScene, Ball(new Vector3(3f, 0f, 0f)));
                PhysicsBody2D tail = scenes.AddBody2D(entity, ArenaScene, new BodyDesc2D(BodyKind.Dynamic, BodyShape2D.Circle(0.5f), Vector2.Zero, 0f, 1f));
                PhysicsBody other = scenes.AddBody(Entity(), ArenaScene, Ball(new Vector3(6f, 0f, 0f)));

                scenes.PlaceProxy(entity, limb);
                scenes.PlaceProxy(entity, other);
                bool[] proxied = { root.IsKinematic, limb.IsKinematic, tail.IsKinematic, other.IsKinematic };
                scenes.EndProxy(entity);

                CollectionAssert.AreEqual(new[] { false, true, false, false }, proxied);
                Assert.IsFalse(limb.IsKinematic);
            }
        }

        [Test]
        public void AJointOfAnEntityNeedsOneOfItsBodiesAndGoesAwayWithThem()
        {
            using (var scenes = new RapierScenes())
            {
                StandaloneEntity entity = Entity();
                PhysicsBody root = scenes.AddBody(entity, ArenaScene, Ball(new Vector3(0f, 5f, 0f)));
                PhysicsBody limb = scenes.AddBody(entity, ArenaScene, Ball(new Vector3(2f, 5f, 0f)));
                PhysicsBody stranger = scenes.AddBody(Entity(), ArenaScene, Ball(new Vector3(6f, 5f, 0f)));
                RapierWorld world = scenes.WorldOf(ArenaScene);

                JointHandle joint = scenes.CreateJoint(entity, root, limb, JointDesc.Rope(Vector3.Zero, Vector3.Zero, 2f));
                JointHandle anchored = scenes.CreateJoint(entity, root, default, JointDesc.Rope(Vector3.Zero, new Vector3(0f, 6f, 0f), 1f));
                Run(scenes, 60);
                float fromAnchor = Vector3.Distance(root.Position, new Vector3(0f, 6f, 0f));
                float fromLimb = Vector3.Distance(root.Position, limb.Position);
                scenes.RemoveBodies(entity);

                Assert.LessOrEqual(fromAnchor, 1.01f);
                Assert.LessOrEqual(fromLimb, 2.01f);
                Assert.Throws<ArgumentException>(() => scenes.CreateJoint(entity, stranger, root, JointDesc.Rope(Vector3.Zero, Vector3.Zero, 1f)));
                Assert.Throws<ArgumentException>(() => scenes.CreateJoint(entity, default(PhysicsBody2D), default, JointDesc2D.Rope(Vector2.Zero, Vector2.Zero, 1f)));
                Assert.IsFalse(world.Contains(joint));
                Assert.IsFalse(world.Contains(anchored));
            }
        }

        [Test]
        public void ABrokenJointIsReportedWithTheEntityThatOwnsIt()
        {
            using (var scenes = new RapierScenes())
            {
                StandaloneEntity entity = Entity();
                PhysicsBody ball = scenes.AddBody(entity, ArenaScene, Ball(new Vector3(0f, 5f, 0f)));
                PhysicsBody2D disc = scenes.AddBody2D(entity, ArenaScene, new BodyDesc2D(BodyKind.Dynamic, new[] { new ColliderDesc2D(BodyShape2D.Circle(0.5f), Vector2.Zero, 0f, ColliderMaterial.Default, 0, false) }, new Vector2(4f, 5f), 0f, 1f));
                var reports = new List<(INetworkEntity Owner, JointHandle Joint)>();
                scenes.JointBroken += (owner, joint) => reports.Add((owner, joint));
                JointHandle snapping = scenes.CreateJoint(entity, ball, default, JointDesc.Fixed(Vector3.Zero, Quaternion.Identity, new Vector3(0f, 5f, 0f), Quaternion.Identity).WithBreak(1f, float.PositiveInfinity));
                JointHandle snapping2D = scenes.CreateJoint(entity, disc, default, JointDesc2D.Fixed(Vector2.Zero, 0f, new Vector2(4f, 5f), 0f).WithBreak(1f, float.PositiveInfinity));

                Run(scenes, 3);

                CollectionAssert.AreEquivalent(new[] { ((INetworkEntity)entity, snapping), ((INetworkEntity)entity, snapping2D) }, reports);
            }
        }

        [Test]
        public void AnEntityMovesItsOwnCharacterBodyOnly()
        {
            using (var scenes = new RapierScenes())
            {
                StandaloneEntity entity = Entity();
                StandaloneEntity other = Entity();
                var capsule = new ColliderDesc(BodyShape.Capsule(0.3f, 0.5f), Vector3.Zero, Quaternion.Identity, ColliderMaterial.Default, 0, false);
                PhysicsBody character = scenes.AddBody(entity, ArenaScene, new BodyDesc(BodyKind.Kinematic, new[] { capsule }, new Vector3(0f, 5f, 0f), Quaternion.Identity, 1f));
                PhysicsBody stranger = scenes.AddBody(other, ArenaScene, new BodyDesc(BodyKind.Kinematic, new[] { capsule }, new Vector3(5f, 5f, 0f), Quaternion.Identity, 1f));
                var flat = new ColliderDesc2D(BodyShape2D.Capsule(0.3f, 0.5f), Vector2.Zero, 0f, ColliderMaterial.Default, 0, false);
                PhysicsBody2D character2D = scenes.AddBody2D(entity, ArenaScene, new BodyDesc2D(BodyKind.Kinematic, new[] { flat }, new Vector2(0f, 5f), 0f, 1f));

                CharacterMove move = scenes.MoveCharacter(entity, character, new Vector3(1f, 0f, 0f), 1f / 60f, CharacterSettings.Default);
                CharacterMove2D move2D = scenes.MoveCharacter(entity, character2D, new Vector2(1f, 0f), 1f / 60f, CharacterSettings2D.Default);
                Run(scenes, 1);

                Assert.AreEqual(1f, move.Moved.X, 1e-3f);
                Assert.AreEqual(1f, character.Position.X, 1e-3f);
                Assert.AreEqual(1f, move2D.Moved.X, 1e-3f);
                Assert.AreEqual(1f, character2D.Position.X, 1e-3f);
                Assert.Throws<ArgumentException>(() => scenes.MoveCharacter(entity, stranger, Vector3.UnitX, 1f / 60f, CharacterSettings.Default));
                Assert.Throws<ArgumentException>(() => scenes.MoveCharacter(entity, default(PhysicsBody2D), Vector2.UnitX, 1f / 60f, CharacterSettings2D.Default));
            }
        }

        [Test]
        public void BrokenGeometryAsksForANewExport()
        {
            using (var scenes = new RapierScenes())
            {
                var broken = new SceneFile { SceneId = LobbySceneId };
                Vector3[] point = { Vector3.One, Vector3.One, Vector3.One, Vector3.One };
                broken.Colliders.Add(SceneFileGeometry.ToFile(new ColliderDesc(BodyShape.ConvexHull(point), Vector3.Zero, Quaternion.Identity, ColliderMaterial.Default, 0, false)));

                InvalidDataException exception = Assert.Throws<InvalidDataException>(() => scenes.LoadScene(LobbyScene, broken));
                StringAssert.Contains("export the scene again", exception.Message);
            }
        }

        [Test]
        public void TheEffectorsOfASceneFileActOnItsGeometryAndOnTheBodiesOfItsSceneObjects()
        {
            SceneFile flatland = Flatland(ArenaSceneId);
            SceneFileCollider2D wind = SceneFileGeometry.ToFile(new ColliderDesc2D(BodyShape2D.Box(new Vector2(1.5f, 1.5f)), new Vector2(-6f, 3f), 0f, ColliderMaterial.Default, 0, true));
            wind.Effector = 1;
            flatland.Colliders2D.Add(wind);
            flatland.Effectors2D.Add(new SceneFileEffector2D { Kind = (byte)EffectorKind2D.Area, ForceMagnitude = 10f, GlobalAngle = true, OriginX = -6f, OriginY = 3f });
            flatland.Effectors2D.Add(new SceneFileEffector2D { Kind = (byte)EffectorKind2D.Surface, Speed = 2f, ForceScale = 0.5f, Friction = true });
            var floating = new BodyMotion2D(BodyLocks2D.None, 0f, 0f, 0f);
            flatland.Objects.Add(new SceneFileObject
            {
                SceneObjectId = 31,
                Fingerprint = 0xC1,
                Pose = new SceneFilePose { PositionX = -6f, PositionY = 3f, RotationW = 1f, ScaleX = 1f, ScaleY = 1f, ScaleZ = 1f },
                Body2D = SceneFileGeometry.ToFile(new BodyDesc2D(BodyKind.Dynamic, new[] { new ColliderDesc2D(BodyShape2D.Circle(0.5f), Vector2.Zero, 0f, ColliderMaterial.Default, 0, false) }, new Vector2(-6f, 3f), 0f, 1f, floating)),
            });
            SceneFileBody2D belt = SceneFileGeometry.ToFile(new BodyDesc2D(BodyKind.Kinematic, BodyShape2D.Box(new Vector2(3f, 0.25f)), Vector2.Zero, 0f, 0f));
            belt.Colliders[0].Effector = 2;
            var conveyor = new SceneFileObject
            {
                SceneObjectId = 32,
                Fingerprint = 0xC2,
                Pose = new SceneFilePose { PositionX = 5f, PositionY = 4f, RotationW = 1f, ScaleX = 1f, ScaleY = 1f, ScaleZ = 1f },
                Body2D = SceneFileGeometry.ToFile(new BodyDesc2D(BodyKind.Kinematic, BodyShape2D.Box(new Vector2(0.25f, 0.25f)), new Vector2(5f, 4f), 0f, 0f)),
            };
            conveyor.ChildBodies2D.Add(new SceneFileChildBody2D { PositionY = -3f, Body = belt });
            flatland.Objects.Add(conveyor);
            flatland.Objects.Add(new SceneFileObject
            {
                SceneObjectId = 33,
                Fingerprint = 0xC3,
                Pose = new SceneFilePose { PositionX = 5f, PositionY = 1.75f, RotationW = 1f, ScaleX = 1f, ScaleY = 1f, ScaleZ = 1f },
                Body2D = SceneFileGeometry.ToFile(new BodyDesc2D(BodyKind.Dynamic, BodyShape2D.Box(new Vector2(0.5f, 0.5f)), new Vector2(5f, 1.75f), 0f, 1f)),
            });
            var files = new SceneFiles();
            files.Add(flatland);
            var logged = new List<Exception>();
            var log = new NetworkLog(logged.Add, message => { });
            var settings = new NetworkSettings { PhysicsBackend = PhysicsBackend.Rapier };
            TimeSpan now = TimeSpan.Zero;
            using (var physics = new RapierScenes())
            {
                NetworkRuntime server = StandaloneRuntime.Create(TestObjects.Registry(), settings, new LoopbackFactory(), new StandalonePrefabs(), new StandaloneBehaviours(), files, () => now, log, physics);
                server.ServerManager.StartConnection(7777);
                server.ServerManager.Scenes.LoadGlobal(new[] { ArenaSceneId });
                for (int frame = 0; frame < 60; frame++)
                {
                    now += TimeSpan.FromSeconds(Tick);
                    server.BeginFrame(now, Tick);
                    server.EndFrame();
                }

                var objects = new Dictionary<ulong, StandaloneEntity>();
                foreach (INetworkEntity entity in server.ServerManager.Spawned.Values)
                {
                    objects.Add(entity.SceneObjectId, (StandaloneEntity)entity);
                }

                Assert.IsEmpty(logged);
                Assert.Greater(objects[31].Position.X, -4f);
                Assert.AreEqual(3f, objects[31].Position.Y, 1e-3f);
                Assert.Greater(objects[33].Position.X, 5.5f);
                Assert.AreEqual(1.75f, objects[33].Position.Y, 0.05f);
            }
        }

        [Test]
        public void AnEntityAddsEffectorsToItsOwnBodiesAndTheyLeaveWithThem()
        {
            using (var scenes = new RapierScenes())
            {
                StandaloneEntity entity = Entity();
                StandaloneEntity other = Entity();
                var zone = new ColliderDesc2D(BodyShape2D.Box(new Vector2(3f, 3f)), Vector2.Zero, 0f, ColliderMaterial.Default, 0, true);
                PhysicsBody2D pad = scenes.AddBody2D(entity, ArenaScene, new BodyDesc2D(BodyKind.Kinematic, new[] { zone }, Vector2.Zero, 0f, 0f));
                PhysicsBody2D ball = scenes.AddBody2D(other, ArenaScene, new BodyDesc2D(BodyKind.Dynamic, BodyShape2D.Circle(0.25f), Vector2.Zero, 0f, 1f));
                EffectorDesc2D push = EffectorDesc2D.Area(0f, true, 10f, EffectorSelection.Rigidbody, 0f, 0f);

                EffectorHandle effector = scenes.AddEffector(entity, pad, new[] { 0 }, push);
                Run(scenes, 30);

                Assert.IsTrue(scenes.WorldOf2D(ArenaScene).Contains(effector));
                Assert.Greater(ball.Position.X, 0.5f);
                Assert.Throws<ArgumentException>(() => scenes.AddEffector(entity, ball, new[] { 0 }, push));
                Assert.Throws<ArgumentException>(() => scenes.AddEffector(entity, default, new[] { 0 }, push));

                scenes.RemoveBodies(entity);

                Assert.IsFalse(scenes.WorldOf2D(ArenaScene).Contains(effector));
            }
        }

        [Test]
        public void StaticGroupsAndUnownedBodiesOfTheScenesCarryEffectorsThatLeaveWithThem()
        {
            using (var scenes = new RapierScenes())
            {
                scenes.LoadScene(ArenaScene, Flatland(ArenaSceneId));
                var zone = new ColliderDesc2D(BodyShape2D.Box(new Vector2(2f, 2f)), new Vector2(-6f, 3f), 0f, ColliderMaterial.Default, 0, true);
                StaticGroup wind = scenes.AddStatic2D(ArenaScene, new[] { zone });
                EffectorHandle gust = scenes.AddEffector(wind, new[] { 0 }, EffectorDesc2D.Area(0f, true, 10f, EffectorSelection.Rigidbody, 0f, 0f));
                PhysicsBody2D belt = scenes.AddBody2D(ArenaScene, new BodyDesc2D(BodyKind.Kinematic, BodyShape2D.Box(new Vector2(3f, 0.25f)), new Vector2(5f, 1f), 0f, 0f));
                EffectorHandle carry = scenes.AddEffector(belt, new[] { 0 }, EffectorDesc2D.Surface(2f, 0.5f, false, true, true));
                var floating = new BodyMotion2D(BodyLocks2D.None, 0f, 0f, 0f);
                PhysicsBody2D kite = scenes.AddBody2D(ArenaScene, new BodyDesc2D(BodyKind.Dynamic, new[] { new ColliderDesc2D(BodyShape2D.Circle(0.25f), Vector2.Zero, 0f, ColliderMaterial.Default, 0, false) }, new Vector2(-6f, 3f), 0f, 1f, floating));
                PhysicsBody2D crate = scenes.AddBody2D(ArenaScene, new BodyDesc2D(BodyKind.Dynamic, BodyShape2D.Box(new Vector2(0.5f, 0.5f)), new Vector2(5f, 1.75f), 0f, 1f));
                PhysicsBody2D owned = scenes.AddBody2D(Entity(), ArenaScene, new BodyDesc2D(BodyKind.Kinematic, BodyShape2D.Box(Vector2.One), new Vector2(0f, 8f), 0f, 0f));
                StaticGroup solid = scenes.AddStatic(LobbyScene, new[] { new ColliderDesc(BodyShape.Box(Vector3.One), Vector3.Zero, Quaternion.Identity, ColliderMaterial.Default, 0, false) });
                RapierWorld2D world = scenes.WorldOf2D(ArenaScene);

                Run(scenes, 60);

                Assert.Greater(kite.Position.X, -5f);
                Assert.Greater(crate.Position.X, 5.5f);
                Assert.AreEqual(1.75f, crate.Position.Y, 0.05f);
                Assert.Throws<ArgumentException>(() => scenes.AddEffector(owned, new[] { 0 }, EffectorDesc2D.Surface(1f, 0.1f, false, true, true)));
                Assert.Throws<ArgumentException>(() => scenes.AddEffector(solid, new[] { 0 }, EffectorDesc2D.Surface(1f, 0.1f, false, true, true)));

                scenes.RemoveStatic(wind);
                scenes.RemoveBody2D(belt);

                Assert.IsFalse(world.Contains(gust));
                Assert.IsFalse(world.Contains(carry));
            }
        }

        [Test]
        public void AnEffectorTheSceneFileDoesNotHaveAsksForANewExport()
        {
            using (var scenes = new RapierScenes())
            {
                SceneFile missing = Flatland(LobbySceneId);
                missing.Colliders2D[0].Effector = 1;
                SceneFile unknown = Flatland(LobbySceneId);
                unknown.Colliders2D[0].Effector = 1;
                unknown.Effectors2D.Add(new SceneFileEffector2D { Kind = 9 });

                StringAssert.Contains("export the scene again", Assert.Throws<InvalidDataException>(() => scenes.LoadScene(LobbyScene, missing)).Message);
                StringAssert.Contains("export the scene again", Assert.Throws<InvalidDataException>(() => scenes.LoadScene(LobbyScene, unknown)).Message);
                CollectionAssert.IsEmpty(scenes.Scenes2D);
            }
        }

        [Test]
        public void AConsoleServerSimulatesTheSceneAndItsClientFollowsWithAProxy()
        {
            var files = new SceneFiles();
            files.Add(Arena(ArenaSceneId));
            var prefabs = new StandalonePrefabs();
            prefabs.Register(BallPrefabId, 0xBA11, () => new BallEntity());
            var logged = new List<Exception>();
            var log = new NetworkLog(logged.Add, message => { });
            var settings = new NetworkSettings { PhysicsBackend = PhysicsBackend.Rapier };
            var factory = new LoopbackFactory();
            TimeSpan now = TimeSpan.Zero;
            using (var serverPhysics = new RapierScenes())
            using (var clientPhysics = new RapierScenes())
            {
                NetworkRuntime server = StandaloneRuntime.Create(TestObjects.Registry(), settings, factory, prefabs, new StandaloneBehaviours(), files, () => now, log, serverPhysics);
                NetworkRuntime client = StandaloneRuntime.Create(TestObjects.Registry(), settings, factory, prefabs, new StandaloneBehaviours(), files, () => now, log, clientPhysics);
                void Frames(int count)
                {
                    for (int frame = 0; frame < count; frame++)
                    {
                        now += TimeSpan.FromSeconds(Tick);
                        server.BeginFrame(now, Tick);
                        client.BeginFrame(now, Tick);
                        server.EndFrame();
                        client.EndFrame();
                    }
                }

                server.ServerManager.StartConnection(7777);
                client.ClientManager.StartConnection("127.0.0.1", 7777);
                Frames(10);
                NetworkScene arena = server.ServerManager.Scenes.LoadGlobal(new[] { ArenaSceneId })[0];
                Frames(10);
                var ball = new BallEntity { Scene = arena, Position = new Vector3(0f, 5f, 0f) };
                server.ServerManager.Spawn(ball);
                Frames(180);

                var onClient = (StandaloneEntity)client.ClientManager.Spawned[ball.Record.ObjectId];
                Assert.AreEqual(ConnectionState.Started, client.ClientManager.State);
                Assert.IsEmpty(logged);
                Assert.AreEqual(0.5f, ball.Position.Y, 0.05f);
                Assert.IsTrue(onClient.Body.IsValid);
                Assert.IsTrue(onClient.Body.IsKinematic);
                CollectionAssert.AreEqual(new[] { arena }, clientPhysics.Scenes);
            }
        }

        [Test]
        public void AConsoleBallMovedToAnotherInstanceKeepsItsMotionInTheOtherWorldAndLosesItsCodeJoints()
        {
            var files = new SceneFiles();
            files.Add(Arena(ArenaSceneId));
            var prefabs = new StandalonePrefabs();
            prefabs.Register(BallPrefabId, 0xBA11, () => new BallEntity());
            var logged = new List<Exception>();
            var log = new NetworkLog(logged.Add, message => { });
            var settings = new NetworkSettings { PhysicsBackend = PhysicsBackend.Rapier };
            var factory = new LoopbackFactory();
            TimeSpan now = TimeSpan.Zero;
            using (var serverPhysics = new RapierScenes())
            using (var clientPhysics = new RapierScenes())
            {
                NetworkRuntime server = StandaloneRuntime.Create(TestObjects.Registry(), settings, factory, prefabs, new StandaloneBehaviours(), files, () => now, log, serverPhysics);
                NetworkRuntime client = StandaloneRuntime.Create(TestObjects.Registry(), settings, factory, prefabs, new StandaloneBehaviours(), files, () => now, log, clientPhysics);
                void Frames(int count)
                {
                    for (int frame = 0; frame < count; frame++)
                    {
                        now += TimeSpan.FromSeconds(Tick);
                        server.BeginFrame(now, Tick);
                        client.BeginFrame(now, Tick);
                        server.EndFrame();
                        client.EndFrame();
                    }
                }

                server.ServerManager.StartConnection(7777);
                client.ClientManager.StartConnection("127.0.0.1", 7777);
                Frames(10);
                ulong peer = client.ClientManager.Objects.LocalPeerId;
                NetworkScene red = server.ServerManager.Scenes.Load(ArenaSceneId, new[] { peer }, ScenePhysics.Own);
                NetworkScene blue = server.ServerManager.Scenes.Load(ArenaSceneId, new[] { peer }, ScenePhysics.Own);
                Frames(10);
                var ball = new BallEntity { Scene = red, Position = new Vector3(0f, 5f, 0f) };
                server.ServerManager.Spawn(ball);
                Frames(2);
                JointHandle rope = serverPhysics.CreateJoint(ball, ball.Body, default, JointDesc.Rope(Vector3.Zero, new Vector3(0f, 6f, 0f), 1f));
                PhysicsBody body = ball.Body;
                body.Velocity = new Vector3(2f, 0f, 0f);
                Frames(30);
                BodyHandle before = ball.Body.Handle;
                Vector3 position = ball.Body.Position;
                Vector3 velocity = ball.Body.Velocity;
                Assert.Greater(position.Y, 4f);

                Assert.IsTrue(server.ServerManager.MoveToScene(ball, blue));

                Assert.IsFalse(serverPhysics.WorldOf(red).Contains(before));
                Assert.IsFalse(serverPhysics.WorldOf(red).Contains(rope));
                Assert.IsTrue(serverPhysics.WorldOf(blue).Contains(ball.Body.Handle));
                Assert.AreEqual(position, ball.Body.Position);
                Assert.AreEqual(velocity, ball.Body.Velocity);
                Frames(180);

                var onClient = (StandaloneEntity)client.ClientManager.Spawned[ball.Record.ObjectId];
                Assert.IsEmpty(logged);
                Assert.AreEqual(0.5f, ball.Position.Y, 0.05f);
                Assert.AreEqual(blue, onClient.Scene);
                Assert.IsTrue(clientPhysics.WorldOf(blue).Contains(onClient.Body.Handle));
                Assert.IsTrue(onClient.Body.IsKinematic);
            }
        }

        [Test]
        public void PrefabJointsAreBuiltWhenTheBodiesAttachAndAnAutoConfiguredJointRestsWhereTheBodyIsAgainAfterAMove()
        {
            var files = new SceneFiles();
            files.Add(Arena(ArenaSceneId));
            var prefabs = new StandalonePrefabs();
            var log = new NetworkLog(exception => throw exception, message => { });
            TimeSpan now = TimeSpan.Zero;
            prefabs.Register(PendulumPrefabId, 0xB4, () => new Pendulum());
            using (var physics = new RapierScenes())
            {
                physics.SetPrefabJoints(PendulumPrefabId, new[]
                {
                    new PrefabJoint(0, PrefabJoint.World, JointDesc.Rope(Vector3.Zero, Vector3.Zero, 0.05f)).WithAutoConfigure(true),
                    new PrefabJoint(1, 0, JointDesc.Rope(Vector3.Zero, Vector3.Zero, 1f)),
                });
                NetworkRuntime server = StandaloneRuntime.Create(TestObjects.Registry(), new NetworkSettings { PhysicsBackend = PhysicsBackend.Rapier }, new LoopbackFactory(), prefabs, new StandaloneBehaviours(), files, () => now, log, physics);
                void Frames(int count)
                {
                    for (int frame = 0; frame < count; frame++)
                    {
                        now += TimeSpan.FromSeconds(Tick);
                        server.BeginFrame(now, Tick);
                        server.EndFrame();
                    }
                }

                server.ServerManager.StartConnection(7777);
                NetworkScene red = server.ServerManager.Scenes.Load(ArenaSceneId, Array.Empty<ulong>(), ScenePhysics.Own);
                NetworkScene blue = server.ServerManager.Scenes.Load(ArenaSceneId, Array.Empty<ulong>(), ScenePhysics.Own);
                Frames(2);
                var pendulum = new Pendulum { Scene = red, Position = new Vector3(10f, 5f, 0f), Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, 1f) };
                server.ServerManager.Spawn(pendulum);
                Frames(60);

                Assert.Less(Vector3.Distance(new Vector3(10f, 5f, 0f), pendulum.Bodies[0].Position), 0.25f);
                Assert.Less(Vector3.Distance(pendulum.Bodies[0].Position, pendulum.Bodies[1].Position), 1.05f);
                Assert.Less(pendulum.Bodies[1].Position.Y, 4.5f);

                Assert.IsTrue(server.ServerManager.MoveToScene(pendulum, blue));
                Frames(60);

                Assert.Less(Vector3.Distance(new Vector3(10f, 5f, 0f), pendulum.Bodies[0].Position), 0.25f);
                Assert.Less(Vector3.Distance(pendulum.Bodies[0].Position, pendulum.Bodies[1].Position), 1.05f);
            }
        }

        [Test]
        public void PrefabJoints2DUseTheTwoDimensionalBodiesAndAWorldAnchorInWorldSpaceAndABadIndexStopsTheSpawn()
        {
            var prefabs = new StandalonePrefabs();
            var log = new NetworkLog(exception => throw exception, message => { });
            TimeSpan now = TimeSpan.Zero;
            prefabs.Register(Pendulum2DPrefabId, 0xB5, () => new Pendulum2D(Pendulum2DPrefabId));
            using (var physics = new RapierScenes())
            {
                physics.SetPrefabJoints(Pendulum2DPrefabId, new[] { new PrefabJoint2D(1, PrefabJoint2D.World, JointDesc2D.Rope(Vector2.Zero, new Vector2(-5f, 8f), 0.05f)) });
                NetworkRuntime server = StandaloneRuntime.Create(TestObjects.Registry(), new NetworkSettings { PhysicsBackend = PhysicsBackend.Rapier }, new LoopbackFactory(), prefabs, new StandaloneBehaviours(), new SceneFiles(), () => now, log, physics);
                server.ServerManager.StartConnection(7777);
                var pendulum = new Pendulum2D(Pendulum2DPrefabId) { Position = new Vector3(-4f, 8f, 0f), Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2f) };
                server.ServerManager.Spawn(pendulum);
                for (int frame = 0; frame < 60; frame++)
                {
                    now += TimeSpan.FromSeconds(Tick);
                    server.BeginFrame(now, Tick);
                    server.EndFrame();
                }

                Assert.Less(Vector2.Distance(new Vector2(-5f, 8f), pendulum.Bodies2D[1].Position), 0.1f);
                Assert.Less(pendulum.Bodies2D[0].Position.Y, 7f);

                physics.SetPrefabJoints(Pendulum2DPrefabId, new[] { new PrefabJoint2D(2, 0, JointDesc2D.Rope(Vector2.Zero, Vector2.Zero, 1f)) });
                ArgumentException wrong = Assert.Throws<ArgumentException>(() => server.ServerManager.Spawn(new Pendulum2D(Pendulum2DPrefabId)));
                StringAssert.Contains("joint 0 of prefab 0x00000B05 names body 2", wrong.Message);
                Assert.Throws<ArgumentOutOfRangeException>(() => new PrefabJoint2D(0, 0, default));
                Assert.Throws<ArgumentNullException>(() => physics.SetPrefabJoints(Pendulum2DPrefabId, (IReadOnlyList<PrefabJoint2D>)null));
            }
        }

        [Test]
        public void AConsoleBallIsNotReadWhileItSleepsAndIsReadAgainOnceItIsPushed()
        {
            var files = new SceneFiles();
            files.Add(Arena(ArenaSceneId));
            var prefabs = new StandalonePrefabs();
            var onClient = new List<SyncedBall>();
            prefabs.Register(SyncedBallPrefabId, 0xBA12, () =>
            {
                var created = new SyncedBall();
                onClient.Add(created);
                return created;
            });
            var logged = new List<Exception>();
            var log = new NetworkLog(logged.Add, message => { });
            var settings = new NetworkSettings { PhysicsBackend = PhysicsBackend.Rapier };
            var factory = new LoopbackFactory();
            TimeSpan now = TimeSpan.Zero;
            using (var serverPhysics = new RapierScenes())
            using (var clientPhysics = new RapierScenes())
            {
                NetworkRuntime server = StandaloneRuntime.Create(TestObjects.Registry(), settings, factory, prefabs, new StandaloneBehaviours(), files, () => now, log, serverPhysics);
                NetworkRuntime client = StandaloneRuntime.Create(TestObjects.Registry(), settings, factory, prefabs, new StandaloneBehaviours(), files, () => now, log, clientPhysics);
                void Frames(int count)
                {
                    for (int frame = 0; frame < count; frame++)
                    {
                        now += TimeSpan.FromSeconds(Tick);
                        server.BeginFrame(now, Tick);
                        client.BeginFrame(now, Tick);
                        server.EndFrame();
                        client.EndFrame();
                    }
                }

                server.ServerManager.StartConnection(7777);
                client.ClientManager.StartConnection("127.0.0.1", 7777);
                Frames(10);
                NetworkScene arena = server.ServerManager.Scenes.LoadGlobal(new[] { ArenaSceneId })[0];
                Frames(10);
                var ball = new SyncedBall { Scene = arena, Position = new Vector3(0f, 3f, 0f) };
                server.ServerManager.Spawn(ball);
                Frames(20);
                int whileFalling = Received(onClient).Count;
                Frames(600);
                List<TransformSample> received = Received(onClient);
                int asleep = received.Count;
                TransformSample settle = received[asleep - 1];
                Vector3 restingAt = ball.Position;
                bool trackedAtRest = ball.Record.TransformOrderNode == null;
                Frames(60);
                int stillAsleep = received.Count;
                PhysicsBody body = ball.Body;
                body.Velocity = new Vector3(3f, 0f, 0f);
                Frames(10);

                Assert.IsEmpty(logged);
                Assert.Greater(whileFalling, 1);
                Assert.IsTrue(settle.Settle);
                Assert.AreEqual(restingAt, settle.LocalPosition);
                Assert.IsTrue(trackedAtRest);
                Assert.AreEqual(asleep, stillAsleep);
                Assert.Greater(received.Count, stillAsleep + 1);
                Assert.Greater(received[received.Count - 1].LocalPosition.X, 0.1f);
            }
        }

        [Test]
        public void ATwoDimensionalSceneHasItsOwnWorldSteppedAfterTheThreeDimensionalOne()
        {
            using (var scenes = new RapierScenes())
            {
                scenes.LoadScene(ArenaScene, Flatland(ArenaSceneId));
                StandaloneEntity entity = Entity();
                PhysicsBody2D crate = scenes.AddBody2D(entity, ArenaScene, new BodyDesc2D(BodyKind.Dynamic, BodyShape2D.Box(new Vector2(0.5f)), new Vector2(0f, 4f), 0f, 1f));
                var worlds = new List<IPhysicsSimulation>();
                var stepping = new List<IPhysicsSimulation>();

                Run(scenes, 300);
                scenes.WorldsOf(entity, worlds);
                scenes.WorldsToStep(stepping);

                Assert.AreEqual(0.5f, crate.Position.Y, 0.05f);
                CollectionAssert.AreEqual(new IPhysicsSimulation[] { scenes.WorldOf2D(ArenaScene) }, worlds);
                CollectionAssert.AreEqual(new IPhysicsSimulation[] { scenes.WorldOf2D(ArenaScene) }, stepping);
                CollectionAssert.IsEmpty(scenes.Scenes);
                CollectionAssert.AreEqual(new[] { ArenaScene }, scenes.Scenes2D);
            }
        }

        [Test]
        public void AWorldCreatedAfterTheSceneLoadedGetsTheLayersOfItsSceneFile()
        {
            using (var scenes = new RapierScenes())
            {
                SceneFile file = Arena(ArenaSceneId);
                for (int layer = 0; layer < 32; layer++)
                {
                    file.LayerCollisions2D.Add(layer == 2 ? ~(1u << 3) : layer == 3 ? ~(1u << 2) : uint.MaxValue);
                }

                scenes.LoadScene(ArenaScene, file);
                bool twoDimensionalBeforeBodies = scenes.Scenes2D.GetEnumerator().MoveNext();
                PhysicsBody2D floor = scenes.AddBody2D(Entity(), ArenaScene, new BodyDesc2D(BodyKind.Static, new[] { new ColliderDesc2D(BodyShape2D.Box(new Vector2(10f, 0.5f)), Vector2.Zero, 0f, ColliderMaterial.Default, 2, false) }, new Vector2(0f, -0.5f), 0f, 0f));
                PhysicsBody2D ghost = scenes.AddBody2D(Entity(), ArenaScene, new BodyDesc2D(BodyKind.Dynamic, new[] { new ColliderDesc2D(BodyShape2D.Circle(0.5f), Vector2.Zero, 0f, ColliderMaterial.Default, 3, false) }, new Vector2(0f, 2f), 0f, 1f));

                Run(scenes, 120);

                Assert.IsFalse(twoDimensionalBeforeBodies);
                Assert.IsTrue(floor.IsValid);
                Assert.Less(ghost.Position.Y, -1f);
            }
        }

        [Test]
        public void AConsoleServerSimulatesATwoDimensionalSceneObjectFromTheSceneFile()
        {
            SceneFile flatland = Flatland(ArenaSceneId);
            flatland.Objects.Add(new SceneFileObject
            {
                SceneObjectId = 21,
                Fingerprint = 0xC0,
                Pose = new SceneFilePose { PositionY = 4f, RotationW = 1f, ScaleX = 1f, ScaleY = 1f, ScaleZ = 1f },
                Body2D = SceneFileGeometry.ToFile(new BodyDesc2D(BodyKind.Dynamic, BodyShape2D.Circle(0.5f), new Vector2(0f, 4f), 0f, 1f)),
            });
            var files = new SceneFiles();
            files.Add(flatland);
            var logged = new List<Exception>();
            var log = new NetworkLog(logged.Add, message => { });
            var settings = new NetworkSettings { PhysicsBackend = PhysicsBackend.Rapier };
            var factory = new LoopbackFactory();
            TimeSpan now = TimeSpan.Zero;
            using (var serverPhysics = new RapierScenes())
            using (var clientPhysics = new RapierScenes())
            {
                NetworkRuntime server = StandaloneRuntime.Create(TestObjects.Registry(), settings, factory, new StandalonePrefabs(), new StandaloneBehaviours(), files, () => now, log, serverPhysics);
                NetworkRuntime client = StandaloneRuntime.Create(TestObjects.Registry(), settings, factory, new StandalonePrefabs(), new StandaloneBehaviours(), files, () => now, log, clientPhysics);
                void Frames(int count)
                {
                    for (int frame = 0; frame < count; frame++)
                    {
                        now += TimeSpan.FromSeconds(Tick);
                        server.BeginFrame(now, Tick);
                        client.BeginFrame(now, Tick);
                        server.EndFrame();
                        client.EndFrame();
                    }
                }

                server.ServerManager.StartConnection(7777);
                client.ClientManager.StartConnection("127.0.0.1", 7777);
                Frames(10);
                NetworkScene arena = server.ServerManager.Scenes.LoadGlobal(new[] { ArenaSceneId })[0];
                Frames(240);

                StandaloneEntity crate = null;
                foreach (INetworkEntity entity in server.ServerManager.Spawned.Values)
                {
                    crate = (StandaloneEntity)entity;
                }

                Assert.IsEmpty(logged);
                Assert.IsNotNull(crate);
                Assert.IsTrue(crate.Body2D.IsValid);
                Assert.AreEqual(0.5f, crate.Position.Y, 0.05f);
                CollectionAssert.AreEqual(new[] { arena }, clientPhysics.Scenes2D);
            }
        }

        [Test]
        public void StaticGroupsContinueTheStaticIndicesOfTheSceneFileAndCanBeRemoved()
        {
            using (var scenes = new RapierScenes())
            {
                scenes.LoadScene(ArenaScene, Flatland(ArenaSceneId));
                StaticGroup ledge = scenes.AddStatic2D(ArenaScene, new[] { new ColliderDesc2D(BodyShape2D.Box(new Vector2(1f, 0.5f)), new Vector2(20f, 2f), 0f, ColliderMaterial.Default, 0, false) });
                StaticGroup floor = scenes.AddStatic(LobbyScene, new[] { new ColliderDesc(BodyShape.Box(new Vector3(10f, 0.5f, 10f)), new Vector3(0f, -0.5f, 0f), Quaternion.Identity, ColliderMaterial.Default, 0, false) });
                PhysicsBody2D crate = scenes.AddBody2D(ArenaScene, new BodyDesc2D(BodyKind.Dynamic, BodyShape2D.Box(new Vector2(0.5f, 0.5f)), new Vector2(20f, 5f), 0f, 1f));

                Run(scenes, 120);

                Assert.AreEqual((ArenaScene, 1, 1), (ledge.Scene, ledge.FirstIndex, ledge.Count));
                Assert.AreEqual((LobbyScene, 0, 1), (floor.Scene, floor.FirstIndex, floor.Count));
                Assert.AreNotEqual(ledge.Id, floor.Id);
                Assert.AreEqual(3f, crate.Position.Y, 0.05f);
                var touching = new List<RapierCollider>();
                scenes.WorldOf2D(ArenaScene).Touching(RapierCollider.Static(ledge.FirstIndex), touching);
                Assert.AreEqual(1, touching.Count);

                scenes.RemoveStatic(ledge);
                Run(scenes, 120);

                Assert.Less(crate.Position.Y, 1f);
            }
        }

        [Test]
        public void UnownedBodiesBelongToNoEntityAndLeaveWithTheirScene()
        {
            using (var scenes = new RapierScenes())
            {
                scenes.LoadScene(ArenaScene, Flatland(ArenaSceneId));
                StaticGroup ledge = scenes.AddStatic2D(ArenaScene, new[] { new ColliderDesc2D(BodyShape2D.Box(Vector2.One), new Vector2(5f, 5f), 0f, ColliderMaterial.Default, 0, false) });
                PhysicsBody2D lift = scenes.AddBody2D(ArenaScene, new BodyDesc2D(BodyKind.Kinematic, BodyShape2D.Box(Vector2.One), new Vector2(-5f, 1f), 0f, 0f));
                PhysicsBody2D crate = scenes.AddBody2D(ArenaScene, new BodyDesc2D(BodyKind.Dynamic, BodyShape2D.Box(new Vector2(0.5f, 0.5f)), new Vector2(-8f, 1f), 0f, 1f));
                PhysicsBody ball = scenes.AddBody(LobbyScene, Ball(Vector3.Zero));
                StandaloneEntity entity = Entity();
                scenes.AddBody(entity, ArenaScene, Ball(Vector3.Zero));
                var worlds = new List<IPhysicsSimulation>();
                var stepping = new List<IPhysicsSimulation>();

                scenes.WorldsOf(entity, worlds);
                scenes.WorldsToStep(stepping);
                lift.Position = new Vector2(-6f, 1f);
                scenes.RemoveBody2D(lift);
                scenes.RemoveBody2D(lift);

                CollectionAssert.AreEqual(new IPhysicsSimulation[] { scenes.WorldOf(ArenaScene) }, worlds);
                CollectionAssert.Contains(stepping, scenes.WorldOf(LobbyScene));
                Assert.IsFalse(lift.IsValid);
                Assert.IsTrue(crate.IsValid);
                Assert.IsTrue(ball.IsValid);

                scenes.UnloadScene(ArenaScene);

                Assert.IsFalse(crate.IsValid);
                Assert.DoesNotThrow(() => scenes.RemoveStatic(ledge));
                Assert.DoesNotThrow(() => scenes.RemoveBody2D(crate));
                Assert.IsTrue(ball.IsValid);
            }
        }

        private static SceneFile Flatland(uint sceneId)
        {
            var file = new SceneFile { SceneId = sceneId };
            file.Colliders2D.Add(SceneFileGeometry.ToFile(new ColliderDesc2D(BodyShape2D.Polyline(new[] { new Vector2(-10f, 0f), new Vector2(10f, 0f) }), Vector2.Zero, 0f, ColliderMaterial.Default, 0, false)));
            for (int layer = 0; layer < 32; layer++)
            {
                file.LayerCollisions.Add(uint.MaxValue);
                file.LayerCollisions2D.Add(uint.MaxValue);
            }

            return file;
        }

        [Test]
        public void TouchingCollidersNameTheirBodiesAndStaticCollidersTheDefaultHandle()
        {
            using (var scenes = new RapierScenes())
            {
                scenes.LoadScene(ArenaScene, Arena(ArenaSceneId));
                StandaloneEntity resting = Entity();
                StandaloneEntity sensor = Entity();
                PhysicsBody ball = scenes.AddBody(resting, ArenaScene, Ball(new Vector3(0f, 0.5f, 0f)));
                PhysicsBody area = scenes.AddBody(sensor, ArenaScene, new BodyDesc(BodyKind.Kinematic, new[] { new ColliderDesc(BodyShape.Sphere(1f), Vector3.Zero, Quaternion.Identity, ColliderMaterial.Default, 0, true) }, new Vector3(0f, 1.6f, 0f), Quaternion.Identity, 1f));
                Run(scenes, 3);
                IPhysicsWorld world = ((IPhysicsScenes)scenes).WorldOf(ArenaScene);
                var underBall = new List<BodyHandle>();
                var inArea = new List<BodyHandle>();

                scenes.CollectTouching(world, ball.Handle, 0, underBall);
                scenes.CollectTouching(world, area.Handle, 0, inArea);

                CollectionAssert.Contains(underBall, default(BodyHandle));
                CollectionAssert.DoesNotContain(underBall, area.Handle);
                CollectionAssert.AreEqual(new[] { ball.Handle }, inArea);
                Assert.Throws<ArgumentNullException>(() => scenes.CollectTouching(world, ball.Handle, 0, null));
                using (var other = new RapierScenes())
                {
                    Assert.Throws<ArgumentException>(() => scenes.CollectTouching(((IPhysicsScenes)other).WorldOf(ArenaScene), ball.Handle, 0, underBall));
                }
            }
        }

        [Test]
        public void AContactTrackerIsKeptPerWorldUntilItIsClearedOrItsSceneUnloads()
        {
            using (var scenes = new RapierScenes())
            {
                IPhysicsWorld world = scenes.WorldOf(ArenaScene);
                IPhysicsWorld2D world2D = scenes.WorldOf2D(ArenaScene);
                var tracker = new ContactTracker<BodyHandle>();

                scenes.SetContactTracker(world, tracker);
                Assert.AreSame(tracker, scenes.TrackerOf(world));
                Assert.IsNull(scenes.TrackerOf(world2D));
                scenes.SetContactTracker(world, null);
                Assert.IsNull(scenes.TrackerOf(world));
                scenes.SetContactTracker(world2D, tracker);
                scenes.UnloadScene(ArenaScene);
                Assert.IsNull(scenes.TrackerOf(world2D));
                Assert.Throws<ArgumentException>(() => scenes.SetContactTracker(world2D, tracker));
            }
        }

        [Test]
        public void AConsoleCollisionComponentReportsTheFloorAndItsContactPoints()
        {
            var files = new SceneFiles();
            files.Add(Arena(ArenaSceneId));
            var logged = new List<Exception>();
            var settings = new NetworkSettings { PhysicsBackend = PhysicsBackend.Rapier };
            TimeSpan now = TimeSpan.Zero;
            using (var physics = new RapierScenes())
            {
                var manager = new NetworkManager(TestObjects.Registry(), settings, new LoopbackFactory(), files, () => now, new NetworkLog(logged.Add, message => { }), physics, new[] { ArenaSceneId });
                manager.Prefabs.Register(BallPrefabId, 0xB1, () => new NetworkBehaviour[] { new NetworkCollision(), new NetworkTrigger() }, new PrefabOptions { Bodies = new PrefabBodies(body: Ball(Vector3.Zero)) });
                manager.ServerManager.StartConnection(7777);
                NetworkObject dropped = manager.Prefabs.Take(BallPrefabId, new Vector3(0f, 1f, 0f), Quaternion.Identity);
                var collision = dropped.GetBehaviour<NetworkCollision>();
                var entered = new List<NetworkContact>();
                var triggered = new List<NetworkContact>();
                collision.OnContactEnter += entered.Add;
                dropped.GetBehaviour<NetworkTrigger>().OnContactEnter += triggered.Add;
                manager.ServerManager.Spawn(dropped);

                for (int frame = 0; frame < 90 && entered.Count == 0; frame++)
                {
                    now += TimeSpan.FromSeconds(Tick);
                    manager.Runtime.BeginFrame(now, Tick);
                    manager.Runtime.EndFrame();
                }

                Assert.AreEqual(1, entered.Count);
                Assert.IsFalse(entered[0].Body.IsValid);
                Assert.IsNull(entered[0].Object);
                Assert.IsEmpty(triggered);
                var points = new List<ContactPointInfo>();
                Assert.Greater(collision.GetContactPoints(entered[0], points), 0);
                Assert.AreEqual(1f, points[0].Normal.Y, 1e-3f);
                Assert.IsEmpty(logged);
            }
        }

        private static SceneFile Arena(uint sceneId)
        {
            var file = new SceneFile { SceneId = sceneId };
            file.Colliders.Add(SceneFileGeometry.ToFile(new ColliderDesc(BodyShape.Box(new Vector3(10f, 0.5f, 10f)), new Vector3(0f, -0.5f, 0f), Quaternion.Identity, ColliderMaterial.Default, 0, false)));
            for (int layer = 0; layer < 32; layer++)
            {
                file.LayerCollisions.Add(uint.MaxValue);
            }

            return file;
        }

        private static BodyDesc Ball(Vector3 position) =>
            new BodyDesc(BodyKind.Dynamic, BodyShape.Sphere(0.5f), position, Quaternion.Identity, 1f);

        private static StandaloneEntity Entity() => new StandaloneEntity(1, Array.Empty<EntityBehaviour>());

        private static List<INetworkEntity> Moved(RapierScenes scenes)
        {
            var moved = new List<INetworkEntity>();
            scenes.CollectMoved(moved);
            return moved;
        }

        private static void Run(RapierScenes scenes, int ticks)
        {
            var worlds = new List<IPhysicsSimulation>();
            for (int tick = 0; tick < ticks; tick++)
            {
                worlds.Clear();
                scenes.WorldsToStep(worlds);
                foreach (IPhysicsSimulation world in worlds)
                {
                    world.Step(Tick);
                }
            }
        }

        [Test]
        public void AKinematicChildOnAConsoleServerFollowsItsMovingParentThroughEachStep()
        {
            var files = new SceneFiles();
            files.Add(Arena(ArenaSceneId));
            var prefabs = new StandalonePrefabs();
            prefabs.Register(CratePrefabId, 0xC4, () => new Crate(BodyKind.Kinematic));
            var logged = new List<Exception>();
            var log = new NetworkLog(logged.Add, message => { });
            var settings = new NetworkSettings { PhysicsBackend = PhysicsBackend.Rapier };
            TimeSpan now = TimeSpan.Zero;
            using (var physics = new RapierScenes())
            {
                NetworkRuntime server = StandaloneRuntime.Create(TestObjects.Registry(), settings, new LoopbackFactory(), prefabs, new StandaloneBehaviours(), files, () => now, log, physics, new[] { ArenaSceneId });
                server.ServerManager.StartConnection(7777);
                var parent = new Crate(BodyKind.Kinematic) { Position = new Vector3(0f, 5f, 0f) };
                var child = new Crate(BodyKind.Kinematic) { Position = new Vector3(2f, 5f, 0f) };
                var loose = new Crate(BodyKind.Dynamic) { Position = new Vector3(-4f, 5f, 0f) };
                server.ServerManager.Spawn(parent);
                server.ServerManager.Spawn(child);
                server.ServerManager.Spawn(loose);

                Assert.IsTrue(server.ServerManager.SetParent(child, parent));
                Assert.Throws<InvalidOperationException>(() => server.ServerManager.SetParent(loose, parent));
                for (int frame = 1; frame <= 30; frame++)
                {
                    parent.Position = new Vector3(frame * 0.1f, 5f, 0f);
                    now += TimeSpan.FromSeconds(Tick);
                    server.BeginFrame(now, Tick);
                    server.EndFrame();
                }

                Assert.IsEmpty(logged);
                Assert.AreEqual(3f, parent.Position.X, 1e-3f);
                Assert.AreEqual(5f, child.Position.X, 1e-3f);
                Assert.AreEqual(5f, child.Body.Position.X, 1e-3f);
                Assert.AreEqual(5f, child.Body.Position.Y, 1e-3f);
                Assert.Less(loose.Position.Y, 5f);
            }
        }

        private sealed class Crate : StandaloneEntity
        {
            public Crate(BodyKind kind)
                : base(CratePrefabId, Array.Empty<EntityBehaviour>())
            {
                Described = new PrefabBodies(body: new BodyDesc(kind, BodyShape.Sphere(0.5f), Vector3.Zero, Quaternion.Identity, 1f));
            }
        }

        private sealed class Pendulum : StandaloneEntity
        {
            public Pendulum()
                : base(PendulumPrefabId, Array.Empty<EntityBehaviour>())
            {
                Described = new PrefabBodies(body: Ball(Vector3.Zero), childBodies: new[] { Ball(new Vector3(0f, -1f, 0f)) });
            }
        }

        private sealed class Pendulum2D : StandaloneEntity
        {
            public Pendulum2D(uint prefabId)
                : base(prefabId, Array.Empty<EntityBehaviour>())
            {
                var disc = new BodyDesc2D(BodyKind.Dynamic, BodyShape2D.Circle(0.25f), Vector2.Zero, 0f, 1f);
                Described = new PrefabBodies(disc, childBodies2D: new[] { new BodyDesc2D(BodyKind.Dynamic, BodyShape2D.Circle(0.25f), new Vector2(0f, 1f), 0f, 1f) });
            }
        }

        private sealed class BallEntity : StandaloneEntity
        {
            public BallEntity()
                : base(BallPrefabId, Array.Empty<EntityBehaviour>())
            {
                Described = new PrefabBodies(body: Ball(Vector3.Zero));
            }
        }

        [Test]
        public void AConsoleBallMovedThroughItsBodyInATickHandlerIsSentInThatTick()
        {
            var files = new SceneFiles();
            files.Add(Arena(ArenaSceneId));
            var prefabs = new StandalonePrefabs();
            var onClient = new List<SyncedBall>();
            prefabs.Register(SyncedBallPrefabId, 0xBA12, () =>
            {
                var created = new SyncedBall();
                onClient.Add(created);
                return created;
            });
            var logged = new List<Exception>();
            var log = new NetworkLog(logged.Add, message => { });
            var settings = new NetworkSettings { PhysicsBackend = PhysicsBackend.Rapier };
            var factory = new LoopbackFactory();
            TimeSpan now = TimeSpan.Zero;
            using (var serverPhysics = new RapierScenes())
            using (var clientPhysics = new RapierScenes())
            {
                NetworkRuntime server = StandaloneRuntime.Create(TestObjects.Registry(), settings, factory, prefabs, new StandaloneBehaviours(), files, () => now, log, serverPhysics);
                NetworkRuntime client = StandaloneRuntime.Create(TestObjects.Registry(), settings, factory, prefabs, new StandaloneBehaviours(), files, () => now, log, clientPhysics);
                void Frames(int count)
                {
                    for (int frame = 0; frame < count; frame++)
                    {
                        now += TimeSpan.FromSeconds(Tick);
                        server.BeginFrame(now, Tick);
                        client.BeginFrame(now, Tick);
                        server.EndFrame();
                        client.EndFrame();
                    }
                }

                server.ServerManager.StartConnection(7777);
                client.ClientManager.StartConnection("127.0.0.1", 7777);
                Frames(10);
                NetworkScene arena = server.ServerManager.Scenes.LoadGlobal(new[] { ArenaSceneId })[0];
                Frames(10);
                var ball = new SyncedBall { Scene = arena, Position = new Vector3(0f, 3f, 0f) };
                server.ServerManager.Spawn(ball);
                Frames(600);
                List<TransformSample> received = Received(onClient);
                int asleep = received.Count;
                Vector3 restingAt = ball.Position;
                uint movedAt = 0;
                void Move()
                {
                    if (movedAt == 0)
                    {
                        movedAt = server.TimeManager.Tick;
                        PhysicsBody body = ball.Body;
                        body.Position = restingAt + new Vector3(2f, 0f, 0f);
                    }
                }

                server.TimeManager.OnTick += Move;
                Frames(10);
                server.TimeManager.OnTick -= Move;

                Assert.IsEmpty(logged);
                Assert.Greater(received.Count, asleep);
                Assert.AreEqual(movedAt, received[asleep].Tick);
                Assert.AreEqual(restingAt.X + 2f, received[asleep].LocalPosition.X, 1e-4f);
            }
        }

        private static List<TransformSample> Received(List<SyncedBall> onClient)
        {
            Assert.AreEqual(1, onClient.Count);
            return onClient[0].Pose.Received;
        }

        private sealed class SyncedBall : StandaloneEntity
        {
            public SyncedBall()
                : this(new PoseReceiver())
            {
            }

            private SyncedBall(PoseReceiver pose)
                : base(SyncedBallPrefabId, new EntityBehaviour[] { pose })
            {
                Pose = pose;
                Described = new PrefabBodies(body: Ball(Vector3.Zero));
            }

            public PoseReceiver Pose { get; }
        }

        private sealed class PoseReceiver : EntityBehaviour, ITransformReceiver
        {
            public PoseReceiver()
            {
                SyncTransform(new TransformSync(new TransformSyncSettings(true, true, false, 0.01f, 0.1f, 0.01f)), this);
            }

            public List<TransformSample> Received { get; } = new List<TransformSample>();

            public void ResetReceive()
            {
            }

            public void Receive(in TransformSample sample) => Received.Add(sample);
        }

        private sealed class SceneFiles : ISceneFiles
        {
            private readonly Dictionary<uint, byte[]> scenes = new Dictionary<uint, byte[]>();

            public void Add(SceneFile file) => scenes[file.SceneId] = SceneFileFormat.Write(TestObjects.Registry(), file);

            public bool Knows(uint sceneId) => scenes.ContainsKey(sceneId);

            public byte[] Read(uint sceneId) => scenes[sceneId];
        }

        private sealed class LoopbackFactory : ITransportFactory
        {
            private readonly LoopbackListener listener = new LoopbackListener(256);

            public int FrameBudget => FomoxaWire.MaxDataFrameSize;

            public IListenerTransport CreateListener(ushort port, out ushort boundPort)
            {
                boundPort = port;
                return listener;
            }

            public ITransportConnector CreateConnector(string address, ushort port) => new Connector(listener);
        }

        private sealed class Connector : ITransportConnector
        {
            private readonly LoopbackListener listener;

            public Connector(LoopbackListener listener)
            {
                this.listener = listener;
            }

            public ConnectStatus Poll(out ITransport transport)
            {
                transport = listener.Connect();
                return ConnectStatus.Connected;
            }

            public void Dispose()
            {
            }
        }
    }
}
