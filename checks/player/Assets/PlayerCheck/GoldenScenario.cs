using System;
using System.Collections.Generic;
using System.Numerics;
using Fomoxa.Networking.Rapier;
using Fomoxa.Networking.Simulation;

namespace Fomoxa.Rapier.PlayerCheck
{
    public static class GoldenScenario
    {
        private const int Steps = 900;
        private const int ReportEvery = 150;
        private const int SnapshotAt = 450;
        private const int BodyCount = 60;
        private const float Seconds = 1f / 30f;
        private const int ForceSteps = 60;
        private const int CcdSteps = 3;
        private const int JointSteps = 120;
        private const int JointSnapshotAt = 60;
        private const int JointRetuneAt = 70;
        private const int CharacterSteps = 120;
        private const int CharacterSnapshotAt = 60;
        private const int CharacterLayer = 1;
        private const int SkippedLayer = 2;
        private const int BreakSteps = 120;
        private const int BreakSnapshotAt = 30;
        private const int EffectorSteps = 120;
        private const int EffectorSnapshotAt = 60;
        private const int EffectorRetuneAt = 70;

        private static readonly ColliderMaterial Material = new ColliderMaterial(0.6f, 0.1f, CombineRule.Average, CombineRule.Average);
        private static readonly Quaternion Turned = new Quaternion(0.6f, 0f, 0f, 0.8f);
        private static readonly Vector3 LinkA = new Vector3(0.5f, 0f, 0f);
        private static readonly Vector3 LinkB = new Vector3(-0.5f, 0f, 0f);
        private static readonly Vector2 LinkA2D = new Vector2(0.5f, 0f);
        private static readonly Vector2 LinkB2D = new Vector2(-0.5f, 0f);

        public static List<string> Run()
        {
            var lines = new List<string>();
            Run3D(lines);
            Joints3D(lines);
            JointBreak3D(lines);
            Character3D(lines);
            Run2D(lines);
            Joints2D(lines);
            JointBreak2D(lines);
            Character2D(lines);
            Effectors2D(lines);
            return lines;
        }

        private static void Run3D(List<string> lines)
        {
            using (var world = new RapierWorld(new Vector3(0f, -9.81f, 0f)))
            {
                Vector3[] groundPoints = { new Vector3(-50f, 0f, -50f), new Vector3(50f, 2f, -50f), new Vector3(50f, 0f, 50f), new Vector3(-50f, 3f, 50f) };
                int[] groundTriangles = { 0, 2, 1, 0, 3, 2 };
                world.AddStatic(new[] { Collider(BodyShape.TriangleMesh(groundPoints, groundTriangles)) });

                Vector3[] hullPoints = { new Vector3(0.4f, 0f, 0f), new Vector3(-0.4f, 0f, 0f), new Vector3(0f, 0.5f, 0f), new Vector3(0f, -0.5f, 0.1f), new Vector3(0f, 0f, 0.6f), new Vector3(0.1f, 0.1f, -0.6f) };
                var rotation = new Quaternion(0.1f, 0.2f, 0.3f, 0.92736185f);
                var motion = new BodyMotion(BodyLocks.None, true, 0.02f, 0.03f);
                var bodies = new BodyHandle[BodyCount];
                for (int index = 0; index < BodyCount; index++)
                {
                    var position = new Vector3(index % 7 * 1.125f - 3f, 6f + index * 0.875f, index % 5 * 0.875f - 2f);
                    float mass = 1f + index * 0.0625f;
                    bodies[index] = world.CreateBody(new BodyDesc(BodyKind.Dynamic, new[] { Collider(Shape3D(index, hullPoints)) }, position, rotation, mass, motion));
                }

                PhysicsSnapshot saved = world.CreateSnapshot();
                ulong atEnd = 0;
                for (int tick = 1; tick <= Steps; tick++)
                {
                    Step3D(world, bodies, tick);
                    if (tick % ReportEvery == 0)
                    {
                        lines.Add($"3d {tick} {world.StateHash:x16}");
                    }

                    if (tick == SnapshotAt)
                    {
                        world.Save(saved);
                    }

                    if (tick == Steps)
                    {
                        atEnd = world.StateHash;
                    }
                }

                world.Load(saved);
                for (int tick = SnapshotAt + 1; tick <= Steps; tick++)
                {
                    Step3D(world, bodies, tick);
                }

                lines.Add($"3d replay {Flag(world.StateHash == atEnd)}");
                Queries3D(world, bodies[0], lines);
                Forces3D(world, bodies, lines);
                Ccd3D(world, lines);
                Contacts3D(world, bodies, lines);
            }
        }

        private static void Run2D(List<string> lines)
        {
            using (var world = new RapierWorld2D(new Vector2(0f, -9.81f)))
            {
                Vector2[] groundPoints = { new Vector2(-50f, 3f), new Vector2(-10f, 0f), new Vector2(10f, 0.5f), new Vector2(50f, 2f) };
                world.AddStatic(new[] { Collider(BodyShape2D.Polyline(groundPoints)) });

                Vector2[] polygonPoints = { new Vector2(-0.4f, -0.3f), new Vector2(0.4f, -0.3f), new Vector2(0.5f, 0.2f), new Vector2(0f, 0.5f), new Vector2(-0.5f, 0.2f) };
                var motion = new BodyMotion2D(BodyLocks2D.None, 1f, 0.02f, 0.03f);
                var bodies = new BodyHandle[BodyCount];
                for (int index = 0; index < BodyCount; index++)
                {
                    var position = new Vector2(index % 9 * 1.125f - 4f, 6f + index * 0.875f);
                    float mass = 1f + index * 0.0625f;
                    bodies[index] = world.CreateBody(new BodyDesc2D(BodyKind.Dynamic, new[] { Collider(Shape2D(index, polygonPoints)) }, position, index * 0.125f, mass, motion));
                }

                PhysicsSnapshot saved = world.CreateSnapshot();
                ulong atEnd = 0;
                for (int tick = 1; tick <= Steps; tick++)
                {
                    Step2D(world, bodies, tick);
                    if (tick % ReportEvery == 0)
                    {
                        lines.Add($"2d {tick} {world.StateHash:x16}");
                    }

                    if (tick == SnapshotAt)
                    {
                        world.Save(saved);
                    }

                    if (tick == Steps)
                    {
                        atEnd = world.StateHash;
                    }
                }

                world.Load(saved);
                for (int tick = SnapshotAt + 1; tick <= Steps; tick++)
                {
                    Step2D(world, bodies, tick);
                }

                lines.Add($"2d replay {Flag(world.StateHash == atEnd)}");
                Queries2D(world, bodies[0], lines);
                Forces2D(world, bodies, lines);
                Ccd2D(world, lines);
                Contacts2D(world, bodies, lines);
            }
        }

        private static void Queries3D(RapierWorld world, BodyHandle moved, List<string> lines)
        {
            var origin = new Vector3(0.5f, 40f, 0.25f);
            var direction = new Vector3(0.02f, -1f, 0.01f);
            RayHit hit = Ray3D(world, "ray", origin, direction, QueryFilter.All, lines);
            Ray3D(world, "ray-skip", origin, direction, new QueryFilter(-1, hit.Body, true), lines);
            Ray3D(world, "ray-layer", origin, direction, new QueryFilter(1 << 1, default, true), lines);

            bool found = world.ShapeCast(BodyShape.Box(new Vector3(0.25f, 0.125f, 0.375f)), origin, Turned, direction, 100f, QueryFilter.All, out RayHit cast);
            lines.Add($"3d cast {Flag(found)} {cast.Body.Value} {cast.ColliderIndex} {Bits(cast.Distance)}");

            var overlapped = new BodyHandle[64];
            int count = world.Overlap(BodyShape.Capsule(1.5f, 1f), new Vector3(0f, 2f, 0f), Turned, QueryFilter.All, overlapped);
            lines.Add($"3d overlap {count} {Ids(overlapped, count)}");

            world.SetBody(moved, new BodyState { Position = new Vector3(20f, 30f, 20f), Rotation = Quaternion.Identity });
            Ray3D(world, "moved", new Vector3(20f, 40f, 20f), new Vector3(0f, -1f, 0f), QueryFilter.All, lines);
            Ray3D(world, "inside", new Vector3(20f, 30f, 20f), new Vector3(0f, -1f, 0f), QueryFilter.All, lines);
        }

        private static void Queries2D(RapierWorld2D world, BodyHandle moved, List<string> lines)
        {
            var origin = new Vector2(0.5f, 40f);
            var direction = new Vector2(0.02f, -1f);
            RayHit2D hit = Ray2D(world, "ray", origin, direction, QueryFilter.All, lines);
            Ray2D(world, "ray-skip", origin, direction, new QueryFilter(-1, hit.Body, true), lines);
            Ray2D(world, "ray-layer", origin, direction, new QueryFilter(1 << 1, default, true), lines);

            bool found = world.ShapeCast(BodyShape2D.Circle(0.375f), origin, 0f, direction, 100f, QueryFilter.All, out RayHit2D cast);
            lines.Add($"2d cast {Flag(found)} {cast.Body.Value} {cast.ColliderIndex} {Bits(cast.Distance)}");

            var overlapped = new BodyHandle[64];
            int count = world.Overlap(BodyShape2D.Box(new Vector2(2f, 1f)), new Vector2(0f, 2f), 0.5f, QueryFilter.All, overlapped);
            lines.Add($"2d overlap {count} {Ids(overlapped, count)}");

            world.SetBody(moved, new BodyState2D { Position = new Vector2(20f, 30f) });
            Ray2D(world, "moved", new Vector2(20f, 40f), new Vector2(0f, -1f), QueryFilter.All, lines);
            Ray2D(world, "inside", new Vector2(20f, 30f), new Vector2(0f, -1f), QueryFilter.All, lines);
        }

        private static void Forces3D(RapierWorld world, BodyHandle[] bodies, List<string> lines)
        {
            for (int tick = 1; tick <= ForceSteps; tick++)
            {
                world.AddTorque(bodies[tick % bodies.Length], new Vector3(0.5f, -1.25f, 0.75f));
                BodyHandle pushed = bodies[tick * 5 % bodies.Length];
                world.AddForceAtPoint(pushed, new Vector3(3f, 0f, -1.5f), world.GetBody(pushed).Position + new Vector3(0.3f, 0.2f, 0.1f));
                if (tick % 10 == 0)
                {
                    world.AddTorqueImpulse(bodies[tick * 7 % bodies.Length], new Vector3(0.25f, 0.5f, -0.125f));
                    BodyHandle struck = bodies[tick * 11 % bodies.Length];
                    world.AddImpulseAtPoint(struck, new Vector3(0.5f, 1f, 0f), world.GetBody(struck).Position + new Vector3(-0.2f, 0f, 0.3f));
                }

                world.Step(Seconds);
            }

            lines.Add($"3d forces {world.StateHash:x16}");
        }

        private static void Forces2D(RapierWorld2D world, BodyHandle[] bodies, List<string> lines)
        {
            for (int tick = 1; tick <= ForceSteps; tick++)
            {
                world.AddTorque(bodies[tick % bodies.Length], -0.75f);
                BodyHandle pushed = bodies[tick * 5 % bodies.Length];
                world.AddForceAtPoint(pushed, new Vector2(3f, -1.5f), world.GetBody(pushed).Position + new Vector2(0.3f, 0.2f));
                if (tick % 10 == 0)
                {
                    world.AddTorqueImpulse(bodies[tick * 7 % bodies.Length], 0.25f);
                    BodyHandle struck = bodies[tick * 11 % bodies.Length];
                    world.AddImpulseAtPoint(struck, new Vector2(0.5f, 1f), world.GetBody(struck).Position + new Vector2(-0.2f, 0.3f));
                }

                world.Step(Seconds);
            }

            lines.Add($"2d forces {world.StateHash:x16}");
        }

        private static void Joints3D(List<string> lines)
        {
            using (var world = new RapierWorld(new Vector3(0f, -9.81f, 0f)))
            {
                var motion = new BodyMotion(BodyLocks.None, true, 0f, 0f);
                var links = new BodyHandle[6];
                for (int index = 0; index < links.Length; index++)
                {
                    links[index] = world.CreateBody(new BodyDesc(BodyKind.Dynamic, new[] { Collider(BodyShape.Box(new Vector3(0.4f, 0.1f, 0.1f))) }, new Vector3(0.5f + index, 10f, 0f), Quaternion.Identity, 1f, motion));
                }

                var alongZ = new Quaternion(0f, -0.70710677f, 0f, 0.70710677f);
                JointDesc hinge = JointDesc.Revolute(new Vector3(-0.5f, 0f, 0f), alongZ, new Vector3(0f, 10f, 0f), alongZ)
                    .WithLimit(JointAxis.AngularX, -1.2f, 1.2f)
                    .WithMotor(JointAxis.AngularX, VelocityMotor(0.5f));
                JointHandle hingeJoint = world.CreateJoint(links[0], default, hinge);
                world.CreateJoint(links[0], links[1], JointDesc.Spherical(LinkA, Quaternion.Identity, LinkB, Quaternion.Identity).WithLimit(JointAxis.AngularX, -0.3f, 0.3f).WithLimit(JointAxis.AngularY, -0.6f, 0.6f).WithLimit(JointAxis.AngularZ, -0.6f, 0.6f));
                world.CreateJoint(links[1], links[2], JointDesc.Prismatic(LinkA, Quaternion.Identity, LinkB, Quaternion.Identity).WithLimit(JointAxis.LinearX, -0.2f, 0.2f).WithMotor(JointAxis.LinearX, PositionMotor(0.1f)));
                world.CreateJoint(links[2], links[3], JointDesc.Fixed(LinkA, Quaternion.Identity, LinkB, Quaternion.Identity).WithSoftness(new JointSoftness(10f, 1f)));
                JointHandle rope = world.CreateJoint(links[3], links[4], JointDesc.Rope(new Vector3(0.5f, 0f, 0f), new Vector3(-0.5f, 0f, 0f), 1.5f));
                world.CreateJoint(links[4], links[5], JointDesc.Spring(new Vector3(0.5f, 0f, 0f), new Vector3(-0.5f, 0f, 0f), 1f, 30f, 2f));

                PhysicsSnapshot saved = world.CreateSnapshot();
                JointHandle late = default;
                ulong atSnapshot = 0;
                for (int tick = 1; tick <= JointSteps; tick++)
                {
                    if (tick == JointSnapshotAt + 1)
                    {
                        late = world.CreateJoint(links[5], default, JointDesc.Rope(new Vector3(0.5f, 0f, 0f), new Vector3(8f, 12f, 0f), 3f));
                    }

                    if (tick == JointRetuneAt)
                    {
                        hinge = hinge.WithMotor(JointAxis.AngularX, VelocityMotor(-1f));
                        world.SetJoint(hingeJoint, hinge);
                    }

                    world.Step(Seconds);
                    if (tick == JointSnapshotAt)
                    {
                        atSnapshot = world.StateHash;
                        world.Save(saved);
                    }
                }

                ulong atEnd = world.StateHash;
                lines.Add($"3d joints {atSnapshot:x16} {atEnd:x16}");
                world.Load(saved);
                for (int tick = JointSnapshotAt + 1; tick <= JointSteps; tick++)
                {
                    if (tick == JointRetuneAt)
                    {
                        world.SetJoint(hingeJoint, hinge);
                    }

                    world.Step(Seconds);
                }

                lines.Add($"3d joints replay {Flag(world.StateHash == atEnd)}");
                world.RemoveJoint(rope);
                world.Load(saved);
                lines.Add($"3d joints load {Flag(world.Contains(late))} {Flag(world.Contains(rope))}");
            }
        }

        private static void Joints2D(List<string> lines)
        {
            using (var world = new RapierWorld2D(new Vector2(0f, -9.81f)))
            {
                var motion = new BodyMotion2D(BodyLocks2D.None, 1f, 0f, 0f);
                var links = new BodyHandle[5];
                for (int index = 0; index < links.Length; index++)
                {
                    links[index] = world.CreateBody(new BodyDesc2D(BodyKind.Dynamic, new[] { Collider(BodyShape2D.Box(new Vector2(0.4f, 0.1f))) }, new Vector2(0.5f + index, 10f), 0f, 1f, motion));
                }

                JointDesc2D hinge = JointDesc2D.Revolute(new Vector2(-0.5f, 0f), 0f, new Vector2(0f, 10f), 0f)
                    .WithLimit(JointAxis2D.Angular, -1.2f, 1.2f)
                    .WithMotor(JointAxis2D.Angular, VelocityMotor(0.5f));
                JointHandle hingeJoint = world.CreateJoint(links[0], default, hinge);
                world.CreateJoint(links[0], links[1], JointDesc2D.Prismatic(LinkA2D, 0f, LinkB2D, 0f).WithLimit(JointAxis2D.LinearX, -0.2f, 0.2f).WithMotor(JointAxis2D.LinearX, PositionMotor(0.1f)));
                world.CreateJoint(links[1], links[2], JointDesc2D.Fixed(LinkA2D, 0f, LinkB2D, 0f).WithSoftness(new JointSoftness(10f, 1f)));
                JointHandle rope = world.CreateJoint(links[2], links[3], JointDesc2D.Rope(new Vector2(0.5f, 0f), new Vector2(-0.5f, 0f), 1.5f));
                world.CreateJoint(links[3], links[4], JointDesc2D.Spring(new Vector2(0.5f, 0f), new Vector2(-0.5f, 0f), 1f, 30f, 2f));

                PhysicsSnapshot saved = world.CreateSnapshot();
                JointHandle late = default;
                ulong atSnapshot = 0;
                for (int tick = 1; tick <= JointSteps; tick++)
                {
                    if (tick == JointSnapshotAt + 1)
                    {
                        late = world.CreateJoint(links[4], default, JointDesc2D.Rope(new Vector2(0.5f, 0f), new Vector2(7f, 12f), 3f));
                    }

                    if (tick == JointRetuneAt)
                    {
                        hinge = hinge.WithMotor(JointAxis2D.Angular, VelocityMotor(-1f));
                        world.SetJoint(hingeJoint, hinge);
                    }

                    world.Step(Seconds);
                    if (tick == JointSnapshotAt)
                    {
                        atSnapshot = world.StateHash;
                        world.Save(saved);
                    }
                }

                ulong atEnd = world.StateHash;
                lines.Add($"2d joints {atSnapshot:x16} {atEnd:x16}");
                world.Load(saved);
                for (int tick = JointSnapshotAt + 1; tick <= JointSteps; tick++)
                {
                    if (tick == JointRetuneAt)
                    {
                        world.SetJoint(hingeJoint, hinge);
                    }

                    world.Step(Seconds);
                }

                lines.Add($"2d joints replay {Flag(world.StateHash == atEnd)}");
                world.RemoveJoint(rope);
                world.Load(saved);
                lines.Add($"2d joints load {Flag(world.Contains(late))} {Flag(world.Contains(rope))}");
            }
        }

        private static void Character3D(List<string> lines)
        {
            using (var world = new RapierWorld(new Vector3(0f, -9.81f, 0f)))
            {
                world.SetLayerCollisions(CharacterLayers());
                world.AddStatic(new[] { Placed(BodyShape.Box(new Vector3(20f, 0.5f, 5f)), new Vector3(8f, -0.5f, 0f), 0, false) });
                world.AddStatic(new[] { Placed(BodyShape.Box(new Vector3(0.3f, 1f, 1f)), new Vector3(2f, 1f, 0f), 0, true) });
                world.AddStatic(new[] { Placed(BodyShape.Box(new Vector3(1f, 0.15f, 2f)), new Vector3(4f, 0.15f, 0f), 0, false) });
                world.AddStatic(new[] { Placed(BodyShape.Box(new Vector3(0.1f, 1.5f, 2f)), new Vector3(9f, 1.5f, 0f), SkippedLayer, false) });

                var motion = new BodyMotion(BodyLocks.None, true, 0f, 0f);
                BodyHandle character = world.CreateBody(new BodyDesc(BodyKind.Kinematic, new[] { Placed(BodyShape.Capsule(0.3f, 0.5f), Vector3.Zero, CharacterLayer, false) }, new Vector3(0f, 0.81f, 0f), Quaternion.Identity, 1f, motion));
                BodyHandle gate = world.CreateBody(new BodyDesc(BodyKind.Kinematic, new[] { Collider(BodyShape.Box(new Vector3(0.1f, 1f, 1f))) }, new Vector3(0f, 1f, 10f), Quaternion.Identity, 1f, motion));
                world.CreateBody(new BodyDesc(BodyKind.Dynamic, new[] { Collider(BodyShape.Box(new Vector3(0.3f, 0.3f, 0.3f))) }, new Vector3(10.5f, 0.3f, 0f), Quaternion.Identity, 1f, motion));

                PhysicsSnapshot saved = world.CreateSnapshot();
                ulong atSnapshot = 0;
                int grounded = 0;
                for (int tick = 1; tick <= CharacterSteps; tick++)
                {
                    grounded += CharacterTick3D(world, character, gate, tick);
                    if (tick == CharacterSnapshotAt)
                    {
                        atSnapshot = world.StateHash;
                        world.Save(saved);
                    }
                }

                ulong atEnd = world.StateHash;
                lines.Add($"3d character {atSnapshot:x16} {atEnd:x16} {Bits(world.GetBody(character).Position.X)} {grounded}");
                world.Load(saved);
                for (int tick = CharacterSnapshotAt + 1; tick <= CharacterSteps; tick++)
                {
                    CharacterTick3D(world, character, gate, tick);
                }

                lines.Add($"3d character replay {Flag(world.StateHash == atEnd)}");
            }
        }

        private static void Character2D(List<string> lines)
        {
            using (var world = new RapierWorld2D(new Vector2(0f, -9.81f)))
            {
                world.SetLayerCollisions(CharacterLayers());
                world.AddStatic(new[] { Placed(BodyShape2D.Box(new Vector2(20f, 0.5f)), new Vector2(8f, -0.5f), 0, false) });
                world.AddStatic(new[] { Placed(BodyShape2D.Box(new Vector2(0.3f, 1f)), new Vector2(2f, 1f), 0, true) });
                world.AddStatic(new[] { Placed(BodyShape2D.Box(new Vector2(1f, 0.15f)), new Vector2(4f, 0.15f), 0, false) });
                world.AddStatic(new[] { Placed(BodyShape2D.Box(new Vector2(0.1f, 1.5f)), new Vector2(9f, 1.5f), SkippedLayer, false) });

                var motion = new BodyMotion2D(BodyLocks2D.None, 1f, 0f, 0f);
                BodyHandle character = world.CreateBody(new BodyDesc2D(BodyKind.Kinematic, new[] { Placed(BodyShape2D.Capsule(0.3f, 0.5f), Vector2.Zero, CharacterLayer, false) }, new Vector2(0f, 0.81f), 0f, 1f, motion));
                BodyHandle gate = world.CreateBody(new BodyDesc2D(BodyKind.Kinematic, new[] { Collider(BodyShape2D.Box(new Vector2(0.1f, 1f))) }, new Vector2(0f, 10f), 0f, 1f, motion));
                world.CreateBody(new BodyDesc2D(BodyKind.Dynamic, new[] { Collider(BodyShape2D.Box(new Vector2(0.3f, 0.3f))) }, new Vector2(10.5f, 0.3f), 0f, 1f, motion));

                PhysicsSnapshot saved = world.CreateSnapshot();
                ulong atSnapshot = 0;
                int grounded = 0;
                for (int tick = 1; tick <= CharacterSteps; tick++)
                {
                    grounded += CharacterTick2D(world, character, gate, tick);
                    if (tick == CharacterSnapshotAt)
                    {
                        atSnapshot = world.StateHash;
                        world.Save(saved);
                    }
                }

                ulong atEnd = world.StateHash;
                lines.Add($"2d character {atSnapshot:x16} {atEnd:x16} {Bits(world.GetBody(character).Position.X)} {grounded}");
                world.Load(saved);
                for (int tick = CharacterSnapshotAt + 1; tick <= CharacterSteps; tick++)
                {
                    CharacterTick2D(world, character, gate, tick);
                }

                lines.Add($"2d character replay {Flag(world.StateHash == atEnd)}");
            }
        }

        private static void Effectors2D(List<string> lines)
        {
            using (var world = new RapierWorld2D(new Vector2(0f, -9.81f)))
            {
                StaticGroup group = world.AddStatic(new[]
                {
                    Collider(BodyShape2D.Box(new Vector2(20f, 0.5f)), new Vector2(0f, -0.5f), false),
                    Collider(BodyShape2D.Box(new Vector2(1.5f, 0.1f)), new Vector2(-6f, 2f), false),
                    Collider(BodyShape2D.Box(new Vector2(2f, 2f)), new Vector2(6f, 3f), true),
                    Collider(BodyShape2D.Box(new Vector2(3f, 1.5f)), new Vector2(-12f, 1.5f), true),
                });
                world.AddEffector(group, new[] { 0 }, EffectorDesc2D.Surface(2f, 0.5f, false, true, true));
                world.AddEffector(group, new[] { 1 }, EffectorDesc2D.Platform(true, false, 0f, MathF.PI, true, true, 0f).WithFrame(new Vector2(-6f, 2f), 0f));
                EffectorHandle gust = world.AddEffector(group, new[] { 2 }, Wind(8f));
                world.AddEffector(group, new[] { 3 }, EffectorDesc2D.Buoyancy(1.5f, 2f, 1f, 1f, 0f, 1f).WithFrame(new Vector2(-12f, 1.5f), 0f));

                var motion = new BodyMotion2D(BodyLocks2D.None, 1f, 0f, 0f);
                BodyHandle magnet = world.CreateBody(new BodyDesc2D(BodyKind.Kinematic, new[] { Collider(BodyShape2D.Circle(3f), Vector2.Zero, true) }, new Vector2(12f, 6f), 0f, 1f, motion));
                world.AddEffector(magnet, new[] { 0 }, EffectorDesc2D.Point(-12f, 1f, EffectorSelection.Rigidbody, EffectorSelection.Rigidbody, EffectorForceMode.InverseLinear, 0f, 0f));
                BodyHandle crate = world.CreateBody(new BodyDesc2D(BodyKind.Dynamic, new[] { Collider(BodyShape2D.Box(new Vector2(0.4f, 0.4f))) }, new Vector2(-1f, 0.4f), 0f, 1f, motion));
                BodyHandle jumper = world.CreateBody(new BodyDesc2D(BodyKind.Dynamic, new[] { Collider(BodyShape2D.Box(new Vector2(0.3f, 0.3f))) }, new Vector2(-7f, 0.3f), 0f, 1f, motion));
                world.SetBody(jumper, new BodyState2D { Position = new Vector2(-7f, 0.3f), Velocity = new Vector2(0f, 9f) });
                world.CreateBody(new BodyDesc2D(BodyKind.Dynamic, new[] { Collider(BodyShape2D.Circle(0.3f)) }, new Vector2(5f, 3f), 0f, 1f, motion));
                world.CreateBody(new BodyDesc2D(BodyKind.Dynamic, new[] { Collider(BodyShape2D.Box(new Vector2(0.5f, 0.5f))) }, new Vector2(-12f, 3.5f), 0f, 1f, motion));
                world.CreateBody(new BodyDesc2D(BodyKind.Dynamic, new[] { Collider(BodyShape2D.Circle(0.25f)) }, new Vector2(10f, 6f), 0f, 1f, new BodyMotion2D(BodyLocks2D.None, 0f, 0f, 0f)));

                PhysicsSnapshot saved = world.CreateSnapshot();
                ulong atSnapshot = 0;
                for (int tick = 1; tick <= EffectorSteps; tick++)
                {
                    EffectorTick2D(world, gust, tick);
                    if (tick == EffectorSnapshotAt)
                    {
                        atSnapshot = world.StateHash;
                        world.Save(saved);
                    }
                }

                ulong atEnd = world.StateHash;
                lines.Add($"2d effectors {atSnapshot:x16} {atEnd:x16} {Bits(world.GetBody(crate).Position.X)} {Bits(world.GetBody(jumper).Position.Y)}");
                world.Load(saved);
                for (int tick = EffectorSnapshotAt + 1; tick <= EffectorSteps; tick++)
                {
                    EffectorTick2D(world, gust, tick);
                }

                lines.Add($"2d effectors replay {Flag(world.StateHash == atEnd)}");
            }
        }

        private static void EffectorTick2D(RapierWorld2D world, EffectorHandle gust, int tick)
        {
            if (tick == EffectorRetuneAt)
            {
                world.SetEffector(gust, Wind(-8f));
            }

            world.Step(Seconds);
        }

        private static EffectorDesc2D Wind(float forceMagnitude) =>
            EffectorDesc2D.Area(0f, true, forceMagnitude, EffectorSelection.Rigidbody, 0f, 0f).WithFrame(new Vector2(6f, 3f), 0f);

        private static int CharacterTick3D(RapierWorld world, BodyHandle character, BodyHandle gate, int tick)
        {
            if (tick >= 40 && tick <= 50)
            {
                float x = world.GetBody(character).Position.X;
                world.SetBody(gate, new BodyState { Position = new Vector3(x + 0.7f, 1f, 0f), Rotation = Quaternion.Identity });
            }
            else if (tick == 51)
            {
                world.SetBody(gate, new BodyState { Position = new Vector3(0f, 1f, 10f), Rotation = Quaternion.Identity });
            }

            CharacterMove move = world.MoveCharacter(character, new Vector3(0.1f, -0.02f, 0f), Seconds, CharacterSettings3D());
            world.Step(Seconds);
            return move.Grounded ? 1 : 0;
        }

        private static int CharacterTick2D(RapierWorld2D world, BodyHandle character, BodyHandle gate, int tick)
        {
            if (tick >= 40 && tick <= 50)
            {
                float x = world.GetBody(character).Position.X;
                world.SetBody(gate, new BodyState2D { Position = new Vector2(x + 0.7f, 1f) });
            }
            else if (tick == 51)
            {
                world.SetBody(gate, new BodyState2D { Position = new Vector2(0f, 10f) });
            }

            CharacterMove2D move = world.MoveCharacter(character, new Vector2(0.1f, -0.02f), Seconds, CharacterSettings2DOf());
            world.Step(Seconds);
            return move.Grounded ? 1 : 0;
        }

        private static CharacterAutostep Autostep() => new CharacterAutostep(CharacterLength.Relative(0.25f), CharacterLength.Relative(0.5f), false);

        private static CharacterSettings CharacterSettings3D() => CharacterSettings.Default.WithAutostep(Autostep()).WithPushMass(2f);

        private static CharacterSettings2D CharacterSettings2DOf() => CharacterSettings2D.Default.WithAutostep(Autostep()).WithPushMass(2f);

        private static uint[] CharacterLayers()
        {
            var layers = new uint[32];
            for (int layer = 0; layer < layers.Length; layer++)
            {
                layers[layer] = uint.MaxValue;
            }

            layers[CharacterLayer] = ~(1u << SkippedLayer);
            layers[SkippedLayer] = ~(1u << CharacterLayer);
            return layers;
        }

        private static ColliderDesc Placed(BodyShape shape, Vector3 position, int layer, bool isTrigger) => new ColliderDesc(shape, position, Quaternion.Identity, Material, layer, isTrigger);

        private static ColliderDesc2D Placed(BodyShape2D shape, Vector2 position, int layer, bool isTrigger) => new ColliderDesc2D(shape, position, 0f, Material, layer, isTrigger);

        private static void JointBreak3D(List<string> lines)
        {
            using (var world = new RapierWorld(new Vector3(0f, -9.81f, 0f)))
            {
                var motion = new BodyMotion(BodyLocks.None, true, 0f, 0f);
                BodyHandle body = world.CreateBody(new BodyDesc(BodyKind.Dynamic, new[] { Collider(BodyShape.Box(new Vector3(0.4f, 0.1f, 0.1f))) }, new Vector3(0.5f, 10f, 0f), Quaternion.Identity, 1f, motion));
                JointDesc weld = JointDesc.Fixed(new Vector3(-0.5f, 0f, 0f), Quaternion.Identity, new Vector3(0f, 10f, 0f), Quaternion.Identity).WithBreak(40f, float.PositiveInfinity);
                JointHandle joint = world.CreateJoint(body, default, weld);
                int before = BreakSteps3D(world, body, joint, 1, BreakSnapshotAt);
                PhysicsSnapshot saved = world.CreateSnapshot();
                world.Save(saved);
                int brokeAt = BreakSteps3D(world, body, joint, BreakSnapshotAt + 1, BreakSteps);
                ulong atEnd = world.StateHash;
                PhysicsSnapshot after = world.CreateSnapshot();
                world.Save(after);
                lines.Add($"3d joint break {before} {brokeAt} {atEnd:x16}");
                world.Load(saved);
                bool loadedBroken = world.IsBroken(joint);
                int replayed = BreakSteps3D(world, body, joint, BreakSnapshotAt + 1, BreakSteps);
                lines.Add($"3d joint break replay {Flag(replayed == brokeAt)} {Flag(world.StateHash == atEnd)}");
                world.Load(after);
                lines.Add($"3d joint break load {Flag(loadedBroken)} {Flag(world.IsBroken(joint))} {Flag(world.Contains(joint))}");
            }
        }

        private static void JointBreak2D(List<string> lines)
        {
            using (var world = new RapierWorld2D(new Vector2(0f, -9.81f)))
            {
                var motion = new BodyMotion2D(BodyLocks2D.None, 1f, 0f, 0f);
                BodyHandle body = world.CreateBody(new BodyDesc2D(BodyKind.Dynamic, new[] { Collider(BodyShape2D.Box(new Vector2(0.4f, 0.1f))) }, new Vector2(0.5f, 10f), 0f, 1f, motion));
                JointDesc2D weld = JointDesc2D.Fixed(new Vector2(-0.5f, 0f), 0f, new Vector2(0f, 10f), 0f).WithBreak(float.PositiveInfinity, 20f);
                JointHandle joint = world.CreateJoint(body, default, weld);
                int before = BreakSteps2D(world, body, joint, 1, BreakSnapshotAt);
                PhysicsSnapshot saved = world.CreateSnapshot();
                world.Save(saved);
                int brokeAt = BreakSteps2D(world, body, joint, BreakSnapshotAt + 1, BreakSteps);
                ulong atEnd = world.StateHash;
                PhysicsSnapshot after = world.CreateSnapshot();
                world.Save(after);
                lines.Add($"2d joint break {before} {brokeAt} {atEnd:x16}");
                world.Load(saved);
                bool loadedBroken = world.IsBroken(joint);
                int replayed = BreakSteps2D(world, body, joint, BreakSnapshotAt + 1, BreakSteps);
                lines.Add($"2d joint break replay {Flag(replayed == brokeAt)} {Flag(world.StateHash == atEnd)}");
                world.Load(after);
                lines.Add($"2d joint break load {Flag(loadedBroken)} {Flag(world.IsBroken(joint))} {Flag(world.Contains(joint))}");
            }
        }

        private static int BreakSteps3D(RapierWorld world, BodyHandle body, JointHandle joint, int first, int last)
        {
            var broken = new List<JointHandle>();
            int brokeAt = 0;
            for (int tick = first; tick <= last; tick++)
            {
                world.AddForce(body, new Vector3(0f, -tick * 0.5f, 0f));
                world.Step(Seconds);
                broken.Clear();
                world.CollectBrokenJoints(broken);
                if (broken.Count == 1 && broken[0].Equals(joint))
                {
                    brokeAt = tick;
                }
            }

            return brokeAt;
        }

        private static int BreakSteps2D(RapierWorld2D world, BodyHandle body, JointHandle joint, int first, int last)
        {
            var broken = new List<JointHandle>();
            int brokeAt = 0;
            for (int tick = first; tick <= last; tick++)
            {
                world.AddForce(body, new Vector2(0f, -tick * 0.5f));
                world.Step(Seconds);
                broken.Clear();
                world.CollectBrokenJoints(broken);
                if (broken.Count == 1 && broken[0].Equals(joint))
                {
                    brokeAt = tick;
                }
            }

            return brokeAt;
        }

        private static JointMotorDesc VelocityMotor(float targetVelocity) => JointMotorDesc.Velocity(targetVelocity, 50f, 20f);

        private static JointMotorDesc PositionMotor(float targetPosition) => JointMotorDesc.Position(targetPosition, 40f, 4f, 100f);

        private static void Ccd3D(RapierWorld world, List<string> lines)
        {
            var still = new BodyMotion(BodyLocks.None, false, 0f, 0f);
            world.CreateBody(new BodyDesc(BodyKind.Kinematic, new[] { Collider(BodyShape.Box(new Vector3(0.05f, 2f, 2f))) }, new Vector3(205f, 50f, 0f), Quaternion.Identity, 0f, still));
            BodyHandle continuous = CcdBall3D(world, -1f, true);
            BodyHandle discrete = CcdBall3D(world, 1f, false);
            for (int tick = 0; tick < CcdSteps; tick++)
            {
                world.Step(Seconds);
            }

            lines.Add($"3d ccd {Bits(world.GetBody(continuous).Position.X)} {Bits(world.GetBody(discrete).Position.X)}");
        }

        private static void Ccd2D(RapierWorld2D world, List<string> lines)
        {
            var still = new BodyMotion2D(BodyLocks2D.None, 0f, 0f, 0f);
            world.CreateBody(new BodyDesc2D(BodyKind.Kinematic, new[] { Collider(BodyShape2D.Box(new Vector2(0.05f, 2f))) }, new Vector2(205f, 50f), 0f, 0f, still));
            BodyHandle continuous = CcdBall2D(world, 49f, true);
            BodyHandle discrete = CcdBall2D(world, 51f, false);
            for (int tick = 0; tick < CcdSteps; tick++)
            {
                world.Step(Seconds);
            }

            lines.Add($"2d ccd {Bits(world.GetBody(continuous).Position.X)} {Bits(world.GetBody(discrete).Position.X)}");
        }

        private static void Contacts3D(RapierWorld world, BodyHandle[] bodies, List<string> lines)
        {
            var points = new List<ContactPointInfo>();
            int total = 0;
            float depth = 0f;
            foreach (BodyHandle body in bodies)
            {
                total += world.GetContactPoints(body, default, QueryFilter.All, points);
                foreach (ContactPointInfo point in points)
                {
                    depth += point.Depth;
                }
            }

            lines.Add($"3d contacts {total} {Bits(depth)}");
        }

        private static void Contacts2D(RapierWorld2D world, BodyHandle[] bodies, List<string> lines)
        {
            var points = new List<ContactPointInfo2D>();
            int total = 0;
            float depth = 0f;
            foreach (BodyHandle body in bodies)
            {
                total += world.GetContactPoints(body, default, QueryFilter.All, points);
                foreach (ContactPointInfo2D point in points)
                {
                    depth += point.Depth;
                }
            }

            lines.Add($"2d contacts {total} {Bits(depth)}");
        }

        private static BodyHandle CcdBall3D(RapierWorld world, float z, bool continuous)
        {
            var motion = new BodyMotion(BodyLocks.None, false, 0f, 0f, continuous);
            BodyHandle ball = world.CreateBody(new BodyDesc(BodyKind.Dynamic, new[] { Collider(BodyShape.Sphere(0.1f)) }, new Vector3(200f, 50f, z), Quaternion.Identity, 1f, motion));
            world.AddImpulse(ball, new Vector3(300f, 0f, 0f));
            return ball;
        }

        private static BodyHandle CcdBall2D(RapierWorld2D world, float y, bool continuous)
        {
            var motion = new BodyMotion2D(BodyLocks2D.None, 0f, 0f, 0f, continuous);
            BodyHandle ball = world.CreateBody(new BodyDesc2D(BodyKind.Dynamic, new[] { Collider(BodyShape2D.Circle(0.1f)) }, new Vector2(200f, y), 0f, 1f, motion));
            world.AddImpulse(ball, new Vector2(300f, 0f));
            return ball;
        }

        private static RayHit Ray3D(RapierWorld world, string label, Vector3 origin, Vector3 direction, in QueryFilter filter, List<string> lines)
        {
            bool found = world.Raycast(origin, direction, 100f, filter, out RayHit hit);
            lines.Add($"3d {label} {Flag(found)} {hit.Body.Value} {hit.ColliderIndex} {Bits(hit.Distance)}");
            return hit;
        }

        private static RayHit2D Ray2D(RapierWorld2D world, string label, Vector2 origin, Vector2 direction, in QueryFilter filter, List<string> lines)
        {
            bool found = world.Raycast(origin, direction, 100f, filter, out RayHit2D hit);
            lines.Add($"2d {label} {Flag(found)} {hit.Body.Value} {hit.ColliderIndex} {Bits(hit.Distance)}");
            return hit;
        }

        private static void Step3D(RapierWorld world, BodyHandle[] bodies, int tick)
        {
            if (tick % 37 == 0)
            {
                world.AddImpulse(bodies[tick % bodies.Length], new Vector3(1.5f, 3.25f, -0.75f));
            }

            world.AddForce(bodies[tick * 3 % bodies.Length], new Vector3(4f, 0f, 2.5f));
            world.Step(Seconds);
        }

        private static void Step2D(RapierWorld2D world, BodyHandle[] bodies, int tick)
        {
            if (tick % 37 == 0)
            {
                world.AddImpulse(bodies[tick % bodies.Length], new Vector2(1.5f, 3.25f));
            }

            world.AddForce(bodies[tick * 3 % bodies.Length], new Vector2(4f, 0f));
            world.Step(Seconds);
        }

        private static BodyShape Shape3D(int index, Vector3[] hullPoints)
        {
            switch (index % 4)
            {
                case 0: return BodyShape.Box(new Vector3(0.4f, 0.3f, 0.5f));
                case 1: return BodyShape.Sphere(0.45f);
                case 2: return BodyShape.Capsule(0.3f, 0.4f);
                default: return BodyShape.ConvexHull(hullPoints);
            }
        }

        private static BodyShape2D Shape2D(int index, Vector2[] polygonPoints)
        {
            switch (index % 4)
            {
                case 0: return BodyShape2D.Box(new Vector2(0.4f, 0.3f));
                case 1: return BodyShape2D.Circle(0.45f);
                case 2: return BodyShape2D.Capsule(0.3f, 0.4f);
                default: return BodyShape2D.ConvexPolygon(polygonPoints);
            }
        }

        private static ColliderDesc Collider(BodyShape shape) => new ColliderDesc(shape, Vector3.Zero, Quaternion.Identity, Material, 0, false);

        private static ColliderDesc2D Collider(BodyShape2D shape) => new ColliderDesc2D(shape, Vector2.Zero, 0f, Material, 0, false);

        private static ColliderDesc2D Collider(BodyShape2D shape, Vector2 position, bool isTrigger) => new ColliderDesc2D(shape, position, 0f, Material, 0, isTrigger);

        private static string Flag(bool value) => value ? "true" : "false";

        private static string Bits(float value) => BitConverter.SingleToInt32Bits(value).ToString("x8");

        private static string Ids(BodyHandle[] bodies, int count)
        {
            var ids = new string[count];
            for (int index = 0; index < count; index++)
            {
                ids[index] = bodies[index].Value.ToString();
            }

            return string.Join(",", ids);
        }
    }
}
