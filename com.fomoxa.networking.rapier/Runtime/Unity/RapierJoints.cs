using System.Collections.Generic;
using Fomoxa.Networking.Rapier;
using UnityEngine;
using NumericsQuaternion = System.Numerics.Quaternion;
using NumericsVector3 = System.Numerics.Vector3;

namespace Fomoxa.Unity.Rapier
{
    internal static class RapierJoints
    {
        private delegate JointDesc Shape(NumericsVector3 anchorA, NumericsQuaternion frameA, NumericsVector3 anchorB, NumericsQuaternion frameB);

        private delegate JointDesc2D Shape2D(System.Numerics.Vector2 anchorA, float frameA, System.Numerics.Vector2 anchorB, float frameB);

        public static bool TryDescribe(Joint joint, Transform connected, List<string> ignored, out JointDesc desc)
        {
            if (!TryDescribeShape(joint, connected, ignored, out desc))
            {
                return false;
            }

            if (Breaks(joint))
            {
                desc = desc.WithBreak(joint.breakForce, joint.breakTorque);
            }

            return true;
        }

        public static bool TryDescribe2D(Joint2D joint, Transform connected, List<string> ignored, out JointDesc2D desc)
        {
            if (!TryDescribeShape2D(joint, connected, ignored, out desc))
            {
                return false;
            }

            if (Breaks(joint))
            {
                desc = joint.breakAction == JointBreakAction2D.CallbackOnly ? desc.WithBreakReport(joint.breakForce, joint.breakTorque) : desc.WithBreak(joint.breakForce, joint.breakTorque);
            }

            return true;
        }

        public static bool Breaks(Joint joint) => !float.IsPositiveInfinity(joint.breakForce) || !float.IsPositiveInfinity(joint.breakTorque);

        public static bool Breaks(Joint2D joint) =>
            joint.breakAction != JointBreakAction2D.Ignore
            && (!float.IsPositiveInfinity(joint.breakForce) || !float.IsPositiveInfinity(joint.breakTorque));

        private static bool TryDescribeShape(Joint joint, Transform connected, List<string> ignored, out JointDesc desc)
        {
            Transform self = joint.transform;
            Vector3 anchor = self.TransformPoint(joint.anchor);
            Vector3 connectedAnchor = ConnectedAnchor(joint, connected, anchor);
            Quaternion frame = Frame(self.TransformDirection(joint.axis), self.TransformDirection(Vector3.up));
            IgnoredOfJoint(joint, ignored);
            switch (joint)
            {
                case CharacterJoint character:
                    desc = Describe(JointDesc.Spherical, self, connected, anchor, connectedAnchor, Frame(self.TransformDirection(character.axis), self.TransformDirection(character.swingAxis)), joint.enableCollision)
                        .WithLimit(JointAxis.AngularX, Mathf.Min(character.lowTwistLimit.limit, character.highTwistLimit.limit) * Mathf.Deg2Rad, Mathf.Max(character.lowTwistLimit.limit, character.highTwistLimit.limit) * Mathf.Deg2Rad)
                        .WithLimit(JointAxis.AngularY, -Mathf.Abs(character.swing1Limit.limit) * Mathf.Deg2Rad, Mathf.Abs(character.swing1Limit.limit) * Mathf.Deg2Rad)
                        .WithLimit(JointAxis.AngularZ, -Mathf.Abs(character.swing2Limit.limit) * Mathf.Deg2Rad, Mathf.Abs(character.swing2Limit.limit) * Mathf.Deg2Rad);
                    IgnoredOfCharacter(character, ignored);
                    return true;
                case ConfigurableJoint configurable:
                    desc = Configurable(configurable, self, connected, anchor, connectedAnchor, ignored);
                    return true;
                case HingeJoint hinge:
                    desc = Describe(JointDesc.Revolute, self, connected, anchor, connectedAnchor, frame, joint.enableCollision);
                    if (hinge.useLimits)
                    {
                        desc = desc.WithLimit(JointAxis.AngularX, Mathf.Min(-hinge.limits.max, -hinge.limits.min) * Mathf.Deg2Rad, Mathf.Max(-hinge.limits.max, -hinge.limits.min) * Mathf.Deg2Rad);
                        IgnoredOfLimits(hinge.limits, ignored);
                    }

                    if (hinge.useMotor)
                    {
                        desc = desc.WithMotor(JointAxis.AngularX, JointMotorDesc.Velocity(-hinge.motor.targetVelocity * Mathf.Deg2Rad, float.MaxValue, hinge.motor.force));
                        if (hinge.motor.freeSpin)
                        {
                            ignored.Add("motor.freeSpin");
                        }

                        if (hinge.useSpring)
                        {
                            ignored.Add("useSpring with useMotor");
                        }
                    }
                    else if (hinge.useSpring)
                    {
                        JointSpring spring = hinge.spring;
                        desc = desc.WithMotor(JointAxis.AngularX, JointMotorDesc.Position(-spring.targetPosition * Mathf.Deg2Rad, spring.spring, spring.damper, float.MaxValue));
                    }

                    return true;
                case SpringJoint spring:
                    desc = JointDesc.Spring(Local(self, anchor), Local(connected, connectedAnchor), spring.maxDistance + spring.tolerance, spring.spring, spring.damper)
                        .WithContacts(joint.enableCollision);
                    if (spring.minDistance != 0f)
                    {
                        ignored.Add("minDistance");
                    }

                    return true;
                case FixedJoint _:
                    desc = Describe(JointDesc.Fixed, self, connected, anchor, connectedAnchor, self.rotation, joint.enableCollision);
                    return true;
                default:
                    desc = default;
                    return false;
            }
        }

        private static bool TryDescribeShape2D(Joint2D joint, Transform connected, List<string> ignored, out JointDesc2D desc)
        {
            Transform self = joint.transform;
            var anchored = joint as AnchoredJoint2D;
            Vector2 anchor = self.TransformPoint(anchored != null ? (Vector3)anchored.anchor : Vector3.zero);
            Vector2 connectedAnchor = anchored == null || anchored.autoConfigureConnectedAnchor
                ? anchor
                : connected != null ? (Vector2)connected.TransformPoint(anchored.connectedAnchor) : anchored.connectedAnchor;
            float angle = Angle(self);
            switch (joint)
            {
                case FixedJoint2D weld:
                    desc = Describe2D(JointDesc2D.Fixed, self, connected, anchor, connectedAnchor, angle, joint.enableCollision);
                    if (weld.frequency > 0f)
                    {
                        desc = desc.WithSoftness(new JointSoftness(weld.frequency, weld.dampingRatio));
                    }

                    return true;
                case HingeJoint2D hinge:
                    desc = Describe2D(JointDesc2D.Revolute, self, connected, anchor, connectedAnchor, angle, joint.enableCollision);
                    if (hinge.useLimits)
                    {
                        desc = desc.WithLimit(JointAxis2D.Angular, Mathf.Min(hinge.limits.min, hinge.limits.max) * Mathf.Deg2Rad, Mathf.Max(hinge.limits.min, hinge.limits.max) * Mathf.Deg2Rad);
                    }

                    if (hinge.useMotor)
                    {
                        desc = desc.WithMotor(JointAxis2D.Angular, JointMotorDesc.Velocity(hinge.motor.motorSpeed * Mathf.Deg2Rad, float.MaxValue, hinge.motor.maxMotorTorque));
                    }

                    return true;
                case SliderJoint2D slider:
                    desc = Describe2D(JointDesc2D.Prismatic, self, connected, anchor, connectedAnchor, angle + (slider.angle * Mathf.Deg2Rad), joint.enableCollision);
                    if (slider.useLimits)
                    {
                        desc = desc.WithLimit(JointAxis2D.LinearX, slider.limits.min, slider.limits.max);
                    }

                    if (slider.useMotor)
                    {
                        desc = desc.WithMotor(JointAxis2D.LinearX, JointMotorDesc.Velocity(slider.motor.motorSpeed, float.MaxValue, slider.motor.maxMotorTorque));
                    }

                    return true;
                case SpringJoint2D spring:
                    float distance = spring.autoConfigureDistance ? Vector2.Distance(anchor, connectedAnchor) : spring.distance;
                    if (spring.frequency > 0f)
                    {
                        float mass = ReducedMass(self, connected);
                        float omega = 2f * Mathf.PI * spring.frequency;
                        desc = JointDesc2D.Spring(Local2D(self, anchor), Local2D(connected, connectedAnchor), distance, mass * omega * omega, 2f * mass * spring.dampingRatio * omega);
                    }
                    else
                    {
                        desc = JointDesc2D.Rope(Local2D(self, anchor), Local2D(connected, connectedAnchor), distance).WithLimit(JointAxis2D.LinearX, distance, distance);
                    }

                    desc = desc.WithContacts(joint.enableCollision);
                    return true;
                case DistanceJoint2D rope:
                    float length = rope.autoConfigureDistance ? Vector2.Distance(anchor, connectedAnchor) : rope.distance;
                    desc = JointDesc2D.Rope(Local2D(self, anchor), Local2D(connected, connectedAnchor), length).WithContacts(joint.enableCollision);
                    if (!rope.maxDistanceOnly)
                    {
                        desc = desc.WithLimit(JointAxis2D.LinearX, length, length);
                    }

                    return true;
                default:
                    desc = default;
                    return false;
            }
        }

        private static JointDesc Describe(Shape shape, Transform self, Transform connected, Vector3 anchor, Vector3 connectedAnchor, Quaternion frame, bool contacts) =>
            shape(Local(self, anchor), (Quaternion.Inverse(self.rotation) * frame).ToNumerics(), Local(connected, connectedAnchor), (Quaternion.Inverse(RotationOf(connected)) * frame).ToNumerics())
                .WithContacts(contacts);

        private static JointDesc2D Describe2D(Shape2D shape, Transform self, Transform connected, Vector2 anchor, Vector2 connectedAnchor, float frame, bool contacts) =>
            shape(Local2D(self, anchor), frame - Angle(self), Local2D(connected, connectedAnchor), frame - (connected != null ? Angle(connected) : 0f))
                .WithContacts(contacts);

        private static JointDesc Configurable(ConfigurableJoint joint, Transform self, Transform connected, Vector3 anchor, Vector3 connectedAnchor, List<string> ignored)
        {
            Quaternion frame = Frame(self.TransformDirection(joint.axis), self.TransformDirection(joint.secondaryAxis));
            JointDesc desc = Describe((a, fa, b, fb) => new JointDesc(a, fa, b, fb), self, connected, anchor, connectedAnchor, frame, joint.enableCollision);
            ConfigurableJointMotion[] linear = { joint.xMotion, joint.yMotion, joint.zMotion };
            JointAxis[] linearAxes = { JointAxis.LinearX, JointAxis.LinearY, JointAxis.LinearZ };
            float radius = joint.linearLimit.limit;
            int limitedCount = 0;
            for (int index = 0; index < linear.Length; index++)
            {
                limitedCount += linear[index] == ConfigurableJointMotion.Limited ? 1 : 0;
            }

            bool coupled = limitedCount >= 2;
            for (int index = 0; index < linear.Length; index++)
            {
                desc = linear[index] == ConfigurableJointMotion.Limited
                    ? desc.WithLimit(linearAxes[index], coupled ? 0f : -radius, radius)
                    : desc.WithAxis(linearAxes[index], Motion(linear[index]));
            }

            if (coupled)
            {
                desc = desc.WithCoupledLinearAxes(true).WithLimit(JointAxis.LinearX, 0f, radius);
                if (limitedCount == 2)
                {
                    ignored.Add("the cylinder of two limited linear axes (Rapier limits a sphere of radius linearLimit)");
                }
            }

            desc = joint.angularXMotion == ConfigurableJointMotion.Limited
                ? desc.WithLimit(JointAxis.AngularX, Mathf.Min(joint.lowAngularXLimit.limit, joint.highAngularXLimit.limit) * Mathf.Deg2Rad, Mathf.Max(joint.lowAngularXLimit.limit, joint.highAngularXLimit.limit) * Mathf.Deg2Rad)
                : desc.WithAxis(JointAxis.AngularX, Motion(joint.angularXMotion));
            desc = joint.angularYMotion == ConfigurableJointMotion.Limited
                ? desc.WithLimit(JointAxis.AngularY, -Mathf.Abs(joint.angularYLimit.limit) * Mathf.Deg2Rad, Mathf.Abs(joint.angularYLimit.limit) * Mathf.Deg2Rad)
                : desc.WithAxis(JointAxis.AngularY, Motion(joint.angularYMotion));
            desc = joint.angularZMotion == ConfigurableJointMotion.Limited
                ? desc.WithLimit(JointAxis.AngularZ, -Mathf.Abs(joint.angularZLimit.limit) * Mathf.Deg2Rad, Mathf.Abs(joint.angularZLimit.limit) * Mathf.Deg2Rad)
                : desc.WithAxis(JointAxis.AngularZ, Motion(joint.angularZMotion));

            JointDrive[] linearDrives = { joint.xDrive, joint.yDrive, joint.zDrive };
            for (int index = 0; index < linearDrives.Length; index++)
            {
                if (!Drives(linearDrives[index]))
                {
                    continue;
                }

                if (coupled)
                {
                    ignored.Add("linear drives with two or three limited linear axes");
                    break;
                }

                desc = desc.WithMotor(linearAxes[index], Motor(linearDrives[index], joint.targetPosition[index], joint.targetVelocity[index]));
            }

            if (joint.rotationDriveMode == RotationDriveMode.Slerp)
            {
                ignored.Add("rotationDriveMode Slerp");
            }
            else
            {
                Vector3 target = Euler(joint.targetRotation);
                if (Drives(joint.angularXDrive))
                {
                    desc = desc.WithMotor(JointAxis.AngularX, Motor(joint.angularXDrive, target.x, -joint.targetAngularVelocity.x));
                }

                if (Drives(joint.angularYZDrive))
                {
                    desc = desc
                        .WithMotor(JointAxis.AngularY, Motor(joint.angularYZDrive, target.y, -joint.targetAngularVelocity.y))
                        .WithMotor(JointAxis.AngularZ, Motor(joint.angularYZDrive, target.z, -joint.targetAngularVelocity.z));
                }
            }

            IgnoredOfConfigurable(joint, ignored);
            return desc;
        }

        private static JointMotion Motion(ConfigurableJointMotion motion) =>
            motion == ConfigurableJointMotion.Locked ? JointMotion.Locked : motion == ConfigurableJointMotion.Limited ? JointMotion.Limited : JointMotion.Free;

        private static bool Drives(JointDrive drive) => drive.positionSpring > 0f || drive.positionDamper > 0f;

        private static JointMotorDesc Motor(JointDrive drive, float targetPosition, float targetVelocity) =>
            new JointMotorDesc(targetPosition, targetVelocity, drive.positionSpring, drive.positionDamper, drive.maximumForce);

        private static Vector3 Euler(Quaternion rotation)
        {
            Vector3 degrees = rotation.eulerAngles;
            return new Vector3(Mathf.DeltaAngle(0f, degrees.x), Mathf.DeltaAngle(0f, degrees.y), Mathf.DeltaAngle(0f, degrees.z)) * Mathf.Deg2Rad;
        }

        private static Vector3 ConnectedAnchor(Joint joint, Transform connected, Vector3 anchor)
        {
            if (joint.autoConfigureConnectedAnchor)
            {
                return anchor;
            }

            return connected != null ? connected.TransformPoint(joint.connectedAnchor) : joint.connectedAnchor;
        }

        private static Quaternion Frame(Vector3 axis, Vector3 secondary)
        {
            Vector3 x = axis.sqrMagnitude > 0f ? axis.normalized : Vector3.right;
            Vector3 y = secondary - (Vector3.Dot(secondary, x) * x);
            if (y.sqrMagnitude < 1e-8f)
            {
                y = Vector3.Cross(x, Mathf.Abs(x.y) < 0.9f ? Vector3.up : Vector3.forward);
            }

            y.Normalize();
            return Quaternion.LookRotation(Vector3.Cross(x, y), y);
        }

        private static System.Numerics.Vector3 Local(Transform body, Vector3 point) =>
            body != null ? (Quaternion.Inverse(body.rotation) * (point - body.position)).ToNumerics() : point.ToNumerics();

        private static System.Numerics.Vector2 Local2D(Transform body, Vector2 point)
        {
            if (body == null)
            {
                return new System.Numerics.Vector2(point.x, point.y);
            }

            Vector2 offset = point - (Vector2)body.position;
            float angle = -Angle(body);
            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);
            return new System.Numerics.Vector2((offset.x * cos) - (offset.y * sin), (offset.x * sin) + (offset.y * cos));
        }

        private static Quaternion RotationOf(Transform body) => body != null ? body.rotation : Quaternion.identity;

        private static float Angle(Transform body) => body.eulerAngles.z * Mathf.Deg2Rad;

        private static float ReducedMass(Transform self, Transform connected)
        {
            float own = self.TryGetComponent(out Rigidbody2D body) ? body.mass : 1f;
            if (connected == null || !connected.TryGetComponent(out Rigidbody2D other))
            {
                return own;
            }

            return own * other.mass / (own + other.mass);
        }

        private static void IgnoredOfJoint(Joint joint, List<string> ignored)
        {
            if (joint.massScale != 1f)
            {
                ignored.Add("massScale");
            }

            if (joint.connectedMassScale != 1f)
            {
                ignored.Add("connectedMassScale");
            }

            if (!joint.enablePreprocessing)
            {
                ignored.Add("enablePreprocessing");
            }
        }

        private static void IgnoredOfLimits(JointLimits limits, List<string> ignored)
        {
            if (limits.bounciness != 0f || limits.bounceMinVelocity != 0.2f || limits.contactDistance != 0f)
            {
                ignored.Add("limits.bounciness");
            }
        }

        private static void IgnoredOfConfigurable(ConfigurableJoint joint, List<string> ignored)
        {
            if (joint.configuredInWorldSpace)
            {
                ignored.Add("configuredInWorldSpace");
            }

            if (joint.swapBodies)
            {
                ignored.Add("swapBodies");
            }

            if (joint.projectionMode != JointProjectionMode.None)
            {
                ignored.Add("projectionMode");
            }

            if (Soft(joint.linearLimitSpring) || Soft(joint.angularXLimitSpring) || Soft(joint.angularYZLimitSpring))
            {
                ignored.Add("limit springs");
            }

            if (joint.linearLimit.bounciness != 0f || joint.lowAngularXLimit.bounciness != 0f || joint.highAngularXLimit.bounciness != 0f || joint.angularYLimit.bounciness != 0f || joint.angularZLimit.bounciness != 0f)
            {
                ignored.Add("limit bounciness");
            }
        }

        private static bool Soft(SoftJointLimitSpring spring) => spring.spring != 0f || spring.damper != 0f;

        private static void IgnoredOfCharacter(CharacterJoint joint, List<string> ignored)
        {
            if (joint.lowTwistLimit.bounciness != 0f || joint.highTwistLimit.bounciness != 0f || joint.swing1Limit.bounciness != 0f || joint.swing2Limit.bounciness != 0f)
            {
                ignored.Add("limit bounciness");
            }

            if (joint.twistLimitSpring.spring != 0f || joint.swingLimitSpring.spring != 0f)
            {
                ignored.Add("limit springs");
            }

            if (joint.enableProjection)
            {
                ignored.Add("enableProjection");
            }
        }
    }
}
