using System;
using System.Collections.Generic;
using System.Globalization;
using Fomoxa.Networking;
using Fomoxa.Networking.Rapier;
using UnityEngine;

namespace Fomoxa.Unity.Rapier
{
    public static class JointDescriptions
    {
        private const float RelativeTolerance = 1e-5f;

        private static readonly JointAxis[] Axes = (JointAxis[])Enum.GetValues(typeof(JointAxis));

        private static readonly JointAxis2D[] Axes2D = (JointAxis2D[])Enum.GetValues(typeof(JointAxis2D));

        public static IReadOnlyList<string> Compare(GameObject prefab, IReadOnlyList<PrefabJoint> joints)
        {
            Check(prefab, joints);
            var lines = new List<string>();
            var parts = new List<Transform>();
            if (!Parts(prefab, parts, lines))
            {
                return lines;
            }

            var found = new List<(string Name, PrefabJoint Joint)>();
            var ignored = new List<string>();
            for (int index = 0; index < parts.Count; index++)
            {
                foreach (Joint joint in parts[index].GetComponents<Joint>())
                {
                    string name = $"{joint.GetType().Name} on {joint.name}";
                    Transform connected = joint.connectedBody != null ? joint.connectedBody.transform : null;
                    int connectedIndex = connected != null ? parts.IndexOf(connected) : PrefabJoint.World;
                    if (joint.connectedArticulationBody != null || (connected != null && connectedIndex < 0))
                    {
                        lines.Add($"{name}: the connected body is not a body of the prefab");
                        continue;
                    }

                    ignored.Clear();
                    if (!RapierJoints.TryDescribe(joint, connected, ignored, out JointDesc desc))
                    {
                        lines.Add($"{name}: Rapier does not support this joint");
                        continue;
                    }

                    found.Add((name, new PrefabJoint(index, connectedIndex, desc).WithAutoConfigure(joint.autoConfigureConnectedAnchor)));
                }
            }

            Value(lines, "Joints.Count", found.Count, joints.Count);
            for (int index = 0; index < Math.Min(found.Count, joints.Count); index++)
            {
                string path = $"Joints[{index}] ({found[index].Name})";
                PrefabJoint actual = found[index].Joint;
                PrefabJoint expected = joints[index];
                Value(lines, path + ".Body", actual.Body, expected.Body);
                Value(lines, path + ".ConnectedBody", actual.ConnectedBody, expected.ConnectedBody);
                bool atRest = Value(lines, path + ".AutoConfigure", actual.AutoConfigure, expected.AutoConfigure) && actual.AutoConfigure;
                JointDesc a = actual.Desc;
                JointDesc e = expected.Desc;
                Numbers(lines, path + ".AnchorA", Of(a.AnchorA), Of(e.AnchorA));
                Numbers(lines, path + ".FrameA", Of(a.FrameA), Of(e.FrameA));
                if (!atRest)
                {
                    Numbers(lines, path + ".AnchorB", Of(a.AnchorB), Of(e.AnchorB));
                    Numbers(lines, path + ".FrameB", Of(a.FrameB), Of(e.FrameB));
                }

                foreach (JointAxis axis in Axes)
                {
                    Axis(lines, $"{path}.{axis}", a.MotionOf(axis), e.MotionOf(axis), a.LimitOf(axis), e.LimitOf(axis), a.MotorOf(axis), e.MotorOf(axis));
                }

                Common(lines, path, (a.CoupledLinearAxes, a.Softness, a.ContactsEnabled, a.BreakForce, a.BreakTorque, a.BreakReportsOnly), (e.CoupledLinearAxes, e.Softness, e.ContactsEnabled, e.BreakForce, e.BreakTorque, e.BreakReportsOnly));
            }

            return lines;
        }

        public static IReadOnlyList<string> Compare(GameObject prefab, IReadOnlyList<PrefabJoint2D> joints)
        {
            Check(prefab, joints);
            var lines = new List<string>();
            var parts = new List<Transform>();
            if (!Parts2D(prefab, parts, lines))
            {
                return lines;
            }

            var found = new List<(string Name, PrefabJoint2D Joint)>();
            var ignored = new List<string>();
            for (int index = 0; index < parts.Count; index++)
            {
                foreach (Joint2D joint in parts[index].GetComponents<Joint2D>())
                {
                    string name = $"{joint.GetType().Name} on {joint.name}";
                    Transform connected = joint.connectedBody != null ? joint.connectedBody.transform : null;
                    int connectedIndex = connected != null ? parts.IndexOf(connected) : PrefabJoint2D.World;
                    if (connected != null && connectedIndex < 0)
                    {
                        lines.Add($"{name}: the connected body is not a body of the prefab");
                        continue;
                    }

                    ignored.Clear();
                    if (!RapierJoints.TryDescribe2D(joint, connected, ignored, out JointDesc2D desc))
                    {
                        lines.Add($"{name}: Rapier does not support this joint");
                        continue;
                    }

                    found.Add((name, new PrefabJoint2D(index, connectedIndex, desc).WithAutoConfigure(joint is AnchoredJoint2D anchored && anchored.autoConfigureConnectedAnchor)));
                }
            }

            Value(lines, "Joints.Count", found.Count, joints.Count);
            for (int index = 0; index < Math.Min(found.Count, joints.Count); index++)
            {
                string path = $"Joints[{index}] ({found[index].Name})";
                PrefabJoint2D actual = found[index].Joint;
                PrefabJoint2D expected = joints[index];
                Value(lines, path + ".Body", actual.Body, expected.Body);
                Value(lines, path + ".ConnectedBody", actual.ConnectedBody, expected.ConnectedBody);
                bool atRest = Value(lines, path + ".AutoConfigure", actual.AutoConfigure, expected.AutoConfigure) && actual.AutoConfigure;
                JointDesc2D a = actual.Desc;
                JointDesc2D e = expected.Desc;
                Numbers(lines, path + ".AnchorA", new[] { a.AnchorA.X, a.AnchorA.Y }, new[] { e.AnchorA.X, e.AnchorA.Y });
                Numbers(lines, path + ".FrameA", new[] { a.FrameA }, new[] { e.FrameA });
                if (!atRest)
                {
                    Numbers(lines, path + ".AnchorB", new[] { a.AnchorB.X, a.AnchorB.Y }, new[] { e.AnchorB.X, e.AnchorB.Y });
                    Numbers(lines, path + ".FrameB", new[] { a.FrameB }, new[] { e.FrameB });
                }

                foreach (JointAxis2D axis in Axes2D)
                {
                    Axis(lines, $"{path}.{axis}", a.MotionOf(axis), e.MotionOf(axis), a.LimitOf(axis), e.LimitOf(axis), a.MotorOf(axis), e.MotorOf(axis));
                }

                Common(lines, path, (a.CoupledLinearAxes, a.Softness, a.ContactsEnabled, a.BreakForce, a.BreakTorque, a.BreakReportsOnly), (e.CoupledLinearAxes, e.Softness, e.ContactsEnabled, e.BreakForce, e.BreakTorque, e.BreakReportsOnly));
            }

            return lines;
        }

        private static void Check(GameObject prefab, object joints)
        {
            if (prefab == null)
            {
                throw new ArgumentNullException(nameof(prefab));
            }

            if (joints == null)
            {
                throw new ArgumentNullException(nameof(joints));
            }
        }

        private static bool Parts(GameObject prefab, List<Transform> parts, List<string> lines)
        {
            NetworkObject owner = prefab.GetComponentInParent<NetworkObject>(true);
            try
            {
                if (BodyDescriptions.TryDescribe(prefab, out _))
                {
                    parts.Add(prefab.transform);
                }

                foreach (Rigidbody rigidbody in prefab.GetComponentsInChildren<Rigidbody>(true))
                {
                    if (rigidbody.gameObject != prefab && ActiveInTree(rigidbody.transform, prefab.transform) && rigidbody.GetComponentInParent<NetworkObject>(true) == owner && BodyDescriptions.TryDescribe(rigidbody.gameObject, out _))
                    {
                        parts.Add(rigidbody.transform);
                    }
                }
            }
            catch (NotSupportedException exception)
            {
                lines.Add($"Bodies: {exception.Message}");
                return false;
            }

            return true;
        }

        private static bool Parts2D(GameObject prefab, List<Transform> parts, List<string> lines)
        {
            NetworkObject owner = prefab.GetComponentInParent<NetworkObject>(true);
            try
            {
                if ((!prefab.TryGetComponent(out Rigidbody2D root) || root.simulated) && BodyDescriptions.TryDescribe2D(prefab, out _))
                {
                    parts.Add(prefab.transform);
                }

                foreach (Rigidbody2D rigidbody in prefab.GetComponentsInChildren<Rigidbody2D>(true))
                {
                    if (rigidbody.gameObject != prefab && rigidbody.simulated && ActiveInTree(rigidbody.transform, prefab.transform) && rigidbody.GetComponentInParent<NetworkObject>(true) == owner && BodyDescriptions.TryDescribe2D(rigidbody.gameObject, out _))
                    {
                        parts.Add(rigidbody.transform);
                    }
                }
            }
            catch (NotSupportedException exception)
            {
                lines.Add($"Bodies2D: {exception.Message}");
                return false;
            }

            return true;
        }

        private static bool ActiveInTree(Transform node, Transform root)
        {
            for (Transform current = node; current != root; current = current.parent)
            {
                if (!current.gameObject.activeSelf)
                {
                    return false;
                }
            }

            return true;
        }

        private static void Axis(List<string> lines, string path, JointMotion motion, JointMotion expectedMotion, JointLimit limit, JointLimit expectedLimit, JointMotorDesc motor, JointMotorDesc expectedMotor)
        {
            if (Value(lines, path + ".Motion", motion, expectedMotion) && motion == JointMotion.Limited)
            {
                Numbers(lines, path + ".Limit", new[] { limit.Min, limit.Max }, new[] { expectedLimit.Min, expectedLimit.Max });
            }

            if (Value(lines, path + ".Motor.IsEnabled", motor.IsEnabled, expectedMotor.IsEnabled) && motor.IsEnabled)
            {
                Numbers(lines, path + ".Motor", new[] { motor.TargetPosition, motor.TargetVelocity, motor.Stiffness, motor.Damping, motor.MaxForce }, new[] { expectedMotor.TargetPosition, expectedMotor.TargetVelocity, expectedMotor.Stiffness, expectedMotor.Damping, expectedMotor.MaxForce });
            }
        }

        private static void Common(List<string> lines, string path, (bool Coupled, JointSoftness Softness, bool Contacts, float BreakForce, float BreakTorque, bool ReportsOnly) actual, (bool Coupled, JointSoftness Softness, bool Contacts, float BreakForce, float BreakTorque, bool ReportsOnly) expected)
        {
            Value(lines, path + ".CoupledLinearAxes", actual.Coupled, expected.Coupled);
            Numbers(lines, path + ".Softness", new[] { actual.Softness.Frequency, actual.Softness.DampingRatio }, new[] { expected.Softness.Frequency, expected.Softness.DampingRatio });
            Value(lines, path + ".ContactsEnabled", actual.Contacts, expected.Contacts);
            Numbers(lines, path + ".Break", new[] { actual.BreakForce, actual.BreakTorque }, new[] { expected.BreakForce, expected.BreakTorque });
            Value(lines, path + ".BreakReportsOnly", actual.ReportsOnly, expected.ReportsOnly);
        }

        private static float[] Of(System.Numerics.Vector3 value) => new[] { value.X, value.Y, value.Z };

        private static float[] Of(System.Numerics.Quaternion value) => new[] { value.X, value.Y, value.Z, value.W };

        private static bool Value<T>(List<string> lines, string path, T actual, T expected)
        {
            if (EqualityComparer<T>.Default.Equals(actual, expected))
            {
                return true;
            }

            lines.Add($"{path}: prefab {Convert.ToString(actual, CultureInfo.InvariantCulture)}, description {Convert.ToString(expected, CultureInfo.InvariantCulture)}");
            return false;
        }

        private static void Numbers(List<string> lines, string path, float[] actual, float[] expected)
        {
            for (int index = 0; index < actual.Length; index++)
            {
                if (Differs(actual[index], expected[index]))
                {
                    lines.Add($"{path}: prefab {Format(actual)}, description {Format(expected)}");
                    return;
                }
            }
        }

        private static bool Differs(float actual, float expected)
        {
            if (float.IsInfinity(actual) || float.IsInfinity(expected))
            {
                return actual != expected;
            }

            return Math.Abs(actual - expected) > RelativeTolerance * Math.Max(1f, Math.Max(Math.Abs(actual), Math.Abs(expected)));
        }

        private static string Format(float[] values)
        {
            var parts = new string[values.Length];
            for (int index = 0; index < values.Length; index++)
            {
                parts[index] = values[index].ToString("R", CultureInfo.InvariantCulture);
            }

            return values.Length == 1 ? parts[0] : $"<{string.Join(", ", parts)}>";
        }
    }
}
