using Fomoxa.Networking.Rapier;
using UnityEngine;

namespace Fomoxa.Unity.Rapier
{
    public static class NetworkJoints
    {
        public static JointDesc Create(Vector3 anchorA, Quaternion frameA, Vector3 anchorB, Quaternion frameB) =>
            new JointDesc(anchorA.ToNumerics(), frameA.ToNumerics(), anchorB.ToNumerics(), frameB.ToNumerics());

        public static JointDesc Fixed(Vector3 anchorA, Quaternion frameA, Vector3 anchorB, Quaternion frameB) =>
            JointDesc.Fixed(anchorA.ToNumerics(), frameA.ToNumerics(), anchorB.ToNumerics(), frameB.ToNumerics());

        public static JointDesc Revolute(Vector3 anchorA, Quaternion frameA, Vector3 anchorB, Quaternion frameB) =>
            JointDesc.Revolute(anchorA.ToNumerics(), frameA.ToNumerics(), anchorB.ToNumerics(), frameB.ToNumerics());

        public static JointDesc Prismatic(Vector3 anchorA, Quaternion frameA, Vector3 anchorB, Quaternion frameB) =>
            JointDesc.Prismatic(anchorA.ToNumerics(), frameA.ToNumerics(), anchorB.ToNumerics(), frameB.ToNumerics());

        public static JointDesc Spherical(Vector3 anchorA, Quaternion frameA, Vector3 anchorB, Quaternion frameB) =>
            JointDesc.Spherical(anchorA.ToNumerics(), frameA.ToNumerics(), anchorB.ToNumerics(), frameB.ToNumerics());

        public static JointDesc Rope(Vector3 anchorA, Vector3 anchorB, float maxLength) =>
            JointDesc.Rope(anchorA.ToNumerics(), anchorB.ToNumerics(), maxLength);

        public static JointDesc Spring(Vector3 anchorA, Vector3 anchorB, float restLength, float stiffness, float damping) =>
            JointDesc.Spring(anchorA.ToNumerics(), anchorB.ToNumerics(), restLength, stiffness, damping);

        public static JointDesc2D Create2D(Vector2 anchorA, float frameA, Vector2 anchorB, float frameB) =>
            new JointDesc2D(anchorA.ToNumerics(), frameA, anchorB.ToNumerics(), frameB);

        public static JointDesc2D Fixed2D(Vector2 anchorA, float frameA, Vector2 anchorB, float frameB) =>
            JointDesc2D.Fixed(anchorA.ToNumerics(), frameA, anchorB.ToNumerics(), frameB);

        public static JointDesc2D Revolute2D(Vector2 anchorA, float frameA, Vector2 anchorB, float frameB) =>
            JointDesc2D.Revolute(anchorA.ToNumerics(), frameA, anchorB.ToNumerics(), frameB);

        public static JointDesc2D Prismatic2D(Vector2 anchorA, float frameA, Vector2 anchorB, float frameB) =>
            JointDesc2D.Prismatic(anchorA.ToNumerics(), frameA, anchorB.ToNumerics(), frameB);

        public static JointDesc2D Rope2D(Vector2 anchorA, Vector2 anchorB, float maxLength) =>
            JointDesc2D.Rope(anchorA.ToNumerics(), anchorB.ToNumerics(), maxLength);

        public static JointDesc2D Spring2D(Vector2 anchorA, Vector2 anchorB, float restLength, float stiffness, float damping) =>
            JointDesc2D.Spring(anchorA.ToNumerics(), anchorB.ToNumerics(), restLength, stiffness, damping);
    }
}
