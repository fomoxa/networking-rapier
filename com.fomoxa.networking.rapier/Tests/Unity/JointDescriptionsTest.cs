using System;
using System.Collections.Generic;
using System.Linq;
using Fomoxa.Networking;
using Fomoxa.Networking.Rapier;
using NUnit.Framework;
using UnityEngine;

namespace Fomoxa.Unity.Rapier.Tests
{
    public sealed class JointDescriptionsTest
    {
        private readonly List<GameObject> created = new List<GameObject>();

        [TearDown]
        public void DestroyCreated()
        {
            foreach (GameObject gameObject in created)
            {
                UnityEngine.Object.DestroyImmediate(gameObject);
            }

            created.Clear();
        }

        [Test]
        public void CompareMatchesJointsInBodyOrderAndSkipsTheConnectedSideOfAnAutoConfiguredJoint()
        {
            GameObject prefab = Body("Door", null, new Vector3(5f, 1f, 0f));
            Quaternion turned = Quaternion.Euler(0f, 30f, 0f);
            prefab.transform.rotation = turned;
            prefab.AddComponent<NetworkObject>();
            var pinned = prefab.AddComponent<FixedJoint>();
            pinned.autoConfigureConnectedAnchor = false;
            pinned.connectedAnchor = new Vector3(5f, 2f, 0f);
            GameObject arm = Body("Arm", prefab.transform, new Vector3(5f, 3f, 0f));
            var hinge = arm.AddComponent<HingeJoint>();
            hinge.connectedBody = prefab.GetComponent<Rigidbody>();
            hinge.anchor = new Vector3(0f, -1f, 0f);
            Assert.IsTrue(RapierJoints.TryDescribe(hinge, prefab.transform, new List<string>(), out JointDesc hingeDesc));
            var fixedDesc = JointDesc.Fixed(System.Numerics.Vector3.Zero, System.Numerics.Quaternion.Identity, new System.Numerics.Vector3(5f, 2f, 0f), new System.Numerics.Quaternion(turned.x, turned.y, turned.z, turned.w));
            var atRest = JointDesc.Revolute(hingeDesc.AnchorA, hingeDesc.FrameA, new System.Numerics.Vector3(40f, 0f, 0f), System.Numerics.Quaternion.Identity);
            var joints = new[] { new PrefabJoint(0, PrefabJoint.World, fixedDesc), new PrefabJoint(1, 0, atRest).WithAutoConfigure(true) };

            CollectionAssert.IsEmpty(JointDescriptions.Compare(prefab, joints));
            CollectionAssert.AreEqual(new[] { "Joints.Count: prefab 2, description 0" }, JointDescriptions.Compare(prefab, Array.Empty<PrefabJoint>()));
            IReadOnlyList<string> unflagged = JointDescriptions.Compare(prefab, new[] { joints[0], new PrefabJoint(1, PrefabJoint.World, atRest) });
            CollectionAssert.Contains(unflagged, "Joints[1] (HingeJoint on Arm).ConnectedBody: prefab 0, description -1");
            CollectionAssert.Contains(unflagged, "Joints[1] (HingeJoint on Arm).AutoConfigure: prefab True, description False");
            Assert.IsTrue(unflagged.Any(line => line.StartsWith("Joints[1] (HingeJoint on Arm).AnchorB: prefab ", StringComparison.Ordinal) && line.EndsWith(", description <40, 0, 0>", StringComparison.Ordinal)));
            IReadOnlyList<string> changed = JointDescriptions.Compare(prefab, new[] { new PrefabJoint(0, PrefabJoint.World, fixedDesc.WithBreak(10f, 20f)), new PrefabJoint(1, 0, atRest.WithLimit(JointAxis.AngularX, -1f, 1f).WithMotor(JointAxis.AngularX, JointMotorDesc.Velocity(2f, 1f, 3f))).WithAutoConfigure(true) });
            CollectionAssert.AreEqual(
                new[]
                {
                    "Joints[0] (FixedJoint on Door).Break: prefab <Infinity, Infinity>, description <10, 20>",
                    "Joints[1] (HingeJoint on Arm).AngularX.Motion: prefab Free, description Limited",
                    "Joints[1] (HingeJoint on Arm).AngularX.Motor.IsEnabled: prefab False, description True",
                },
                changed);
            Assert.Throws<ArgumentNullException>(() => JointDescriptions.Compare(prefab, (IReadOnlyList<PrefabJoint>)null));
            Assert.Throws<ArgumentNullException>(() => JointDescriptions.Compare(null, joints));
        }

        [Test]
        public void Compare2DReportsAJointRapierDoesNotSupportAndAConnectionOutsideThePrefab()
        {
            GameObject prefab = Body2D("Cart", null, new Vector3(-2f, 0f, 0f));
            prefab.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
            prefab.AddComponent<NetworkObject>();
            var pin = prefab.AddComponent<HingeJoint2D>();
            pin.anchor = new Vector2(0f, 1f);
            GameObject wheel = Body2D("Wheel", prefab.transform, new Vector3(-2f, -1f, 0f));
            wheel.AddComponent<WheelJoint2D>().connectedBody = prefab.GetComponent<Rigidbody2D>();
            GameObject outside = Body2D("Outside", null, new Vector3(9f, 0f, 0f));
            wheel.AddComponent<FixedJoint2D>().connectedBody = outside.GetComponent<Rigidbody2D>();
            var expected = JointDesc2D.Revolute(new System.Numerics.Vector2(0f, 1f), 0f, new System.Numerics.Vector2(0f, 1f), 0f);

            CollectionAssert.AreEqual(
                new[] { "WheelJoint2D on Wheel: Rapier does not support this joint", "FixedJoint2D on Wheel: the connected body is not a body of the prefab" },
                JointDescriptions.Compare(prefab, new[] { new PrefabJoint2D(0, PrefabJoint2D.World, expected).WithAutoConfigure(true) }));
        }

        private GameObject Body(string name, Transform parent, Vector3 position)
        {
            var body = new GameObject(name);
            created.Add(body);
            body.transform.SetParent(parent, true);
            body.transform.position = position;
            body.AddComponent<BoxCollider>();
            body.AddComponent<Rigidbody>();
            return body;
        }

        private GameObject Body2D(string name, Transform parent, Vector3 position)
        {
            var body = new GameObject(name);
            created.Add(body);
            body.transform.SetParent(parent, true);
            body.transform.position = position;
            body.AddComponent<BoxCollider2D>();
            body.AddComponent<Rigidbody2D>();
            return body;
        }
    }
}
