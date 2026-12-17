using System;
using System.Numerics;

namespace Fomoxa.Networking.Rapier
{
    public readonly struct JointDesc
    {
        internal const int AxisCount = 6;
        internal const int LinearAxes = 0b000111;
        internal const int AngularAxes = 0b111000;
        internal const int AllAxes = LinearAxes | AngularAxes;

        private readonly int locked;
        private readonly int limited;
        private readonly JointAxes<JointLimit> limits;
        private readonly JointAxes<JointMotorDesc> motors;
        private readonly bool breaks;
        private readonly bool reportsOnly;
        private readonly float breakForce;
        private readonly float breakTorque;

        public JointDesc(Vector3 anchorA, Quaternion frameA, Vector3 anchorB, Quaternion frameB)
            : this(anchorA, frameA, anchorB, frameB, 0, 0, default, default, false, default, false, false, false, 0f, 0f)
        {
        }

        private JointDesc(
            Vector3 anchorA,
            Quaternion frameA,
            Vector3 anchorB,
            Quaternion frameB,
            int locked,
            int limited,
            JointAxes<JointLimit> limits,
            JointAxes<JointMotorDesc> motors,
            bool coupledLinearAxes,
            JointSoftness softness,
            bool contactsEnabled,
            bool breaks,
            bool reportsOnly,
            float breakForce,
            float breakTorque)
        {
            AnchorA = anchorA;
            FrameA = frameA;
            AnchorB = anchorB;
            FrameB = frameB;
            this.locked = locked;
            this.limited = limited;
            this.limits = limits;
            this.motors = motors;
            CoupledLinearAxes = coupledLinearAxes;
            Softness = softness;
            ContactsEnabled = contactsEnabled;
            this.breaks = breaks;
            this.reportsOnly = reportsOnly;
            this.breakForce = breakForce;
            this.breakTorque = breakTorque;
        }

        public Vector3 AnchorA { get; }

        public Quaternion FrameA { get; }

        public Vector3 AnchorB { get; }

        public Quaternion FrameB { get; }

        public bool CoupledLinearAxes { get; }

        public JointSoftness Softness { get; }

        public bool ContactsEnabled { get; }

        public float BreakForce => breaks ? breakForce : float.PositiveInfinity;

        public float BreakTorque => breaks ? breakTorque : float.PositiveInfinity;

        public bool BreakReportsOnly => breaks && reportsOnly;

        internal int LockedMask => locked;

        internal int LimitedMask => limited;

        public static JointDesc Fixed(Vector3 anchorA, Quaternion frameA, Vector3 anchorB, Quaternion frameB) =>
            new JointDesc(anchorA, frameA, anchorB, frameB).Locking(AllAxes);

        public static JointDesc Revolute(Vector3 anchorA, Quaternion frameA, Vector3 anchorB, Quaternion frameB) =>
            new JointDesc(anchorA, frameA, anchorB, frameB).Locking(AllAxes & ~Bit(JointAxis.AngularX));

        public static JointDesc Prismatic(Vector3 anchorA, Quaternion frameA, Vector3 anchorB, Quaternion frameB) =>
            new JointDesc(anchorA, frameA, anchorB, frameB).Locking(AllAxes & ~Bit(JointAxis.LinearX));

        public static JointDesc Spherical(Vector3 anchorA, Quaternion frameA, Vector3 anchorB, Quaternion frameB) =>
            new JointDesc(anchorA, frameA, anchorB, frameB).Locking(LinearAxes);

        public static JointDesc Rope(Vector3 anchorA, Vector3 anchorB, float maxLength)
        {
            if (!(maxLength > 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(maxLength), maxLength, "a rope needs a positive length");
            }

            return new JointDesc(anchorA, Quaternion.Identity, anchorB, Quaternion.Identity)
                .WithCoupledLinearAxes(true)
                .WithLimit(JointAxis.LinearX, 0f, maxLength);
        }

        public static JointDesc Spring(Vector3 anchorA, Vector3 anchorB, float restLength, float stiffness, float damping)
        {
            if (!(restLength >= 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(restLength), restLength, "a spring needs a rest length that is not negative");
            }

            return new JointDesc(anchorA, Quaternion.Identity, anchorB, Quaternion.Identity)
                .WithCoupledLinearAxes(true)
                .WithMotor(JointAxis.LinearX, new JointMotorDesc(restLength, 0f, stiffness, damping, float.MaxValue));
        }

        public JointMotion MotionOf(JointAxis axis)
        {
            int bit = Bit(axis);
            return (locked & bit) != 0 ? JointMotion.Locked : (limited & bit) != 0 ? JointMotion.Limited : JointMotion.Free;
        }

        public JointLimit LimitOf(JointAxis axis)
        {
            Bit(axis);
            return limits[(int)axis];
        }

        public JointMotorDesc MotorOf(JointAxis axis)
        {
            Bit(axis);
            return motors[(int)axis];
        }

        public JointDesc WithAxis(JointAxis axis, JointMotion motion)
        {
            int bit = Bit(axis);
            JointChecks.Motion(motion);
            int newLocked = motion == JointMotion.Locked ? locked | bit : locked & ~bit;
            int newLimited = motion == JointMotion.Limited ? limited | bit : limited & ~bit;
            return new JointDesc(AnchorA, FrameA, AnchorB, FrameB, newLocked, newLimited, limits, motors, CoupledLinearAxes, Softness, ContactsEnabled, breaks, reportsOnly, breakForce, breakTorque);
        }

        public JointDesc WithLimit(JointAxis axis, float min, float max)
        {
            int bit = Bit(axis);
            var limit = new JointLimit(min, max);
            return new JointDesc(AnchorA, FrameA, AnchorB, FrameB, locked & ~bit, limited | bit, limits.With((int)axis, limit), motors, CoupledLinearAxes, Softness, ContactsEnabled, breaks, reportsOnly, breakForce, breakTorque);
        }

        public JointDesc WithMotor(JointAxis axis, JointMotorDesc motor)
        {
            Bit(axis);
            return new JointDesc(AnchorA, FrameA, AnchorB, FrameB, locked, limited, limits, motors.With((int)axis, motor), CoupledLinearAxes, Softness, ContactsEnabled, breaks, reportsOnly, breakForce, breakTorque);
        }

        public JointDesc WithCoupledLinearAxes(bool coupled) =>
            new JointDesc(AnchorA, FrameA, AnchorB, FrameB, locked, limited, limits, motors, coupled, Softness, ContactsEnabled, breaks, reportsOnly, breakForce, breakTorque);

        public JointDesc WithSoftness(JointSoftness softness) =>
            new JointDesc(AnchorA, FrameA, AnchorB, FrameB, locked, limited, limits, motors, CoupledLinearAxes, softness, ContactsEnabled, breaks, reportsOnly, breakForce, breakTorque);

        public JointDesc WithContacts(bool enabled) =>
            new JointDesc(AnchorA, FrameA, AnchorB, FrameB, locked, limited, limits, motors, CoupledLinearAxes, Softness, enabled, breaks, reportsOnly, breakForce, breakTorque);

        public JointDesc WithBreak(float force, float torque)
        {
            JointChecks.Threshold(force, nameof(force));
            JointChecks.Threshold(torque, nameof(torque));
            return new JointDesc(AnchorA, FrameA, AnchorB, FrameB, locked, limited, limits, motors, CoupledLinearAxes, Softness, ContactsEnabled, true, false, force, torque);
        }

        public JointDesc WithBreakReport(float force, float torque)
        {
            JointChecks.Threshold(force, nameof(force));
            JointChecks.Threshold(torque, nameof(torque));
            return new JointDesc(AnchorA, FrameA, AnchorB, FrameB, locked, limited, limits, motors, CoupledLinearAxes, Softness, ContactsEnabled, true, true, force, torque);
        }

        internal JointDesc WithB(Vector3 anchorB, Quaternion frameB) =>
            new JointDesc(AnchorA, FrameA, anchorB, frameB, locked, limited, limits, motors, CoupledLinearAxes, Softness, ContactsEnabled, breaks, reportsOnly, breakForce, breakTorque);

        private JointDesc Locking(int mask) =>
            new JointDesc(AnchorA, FrameA, AnchorB, FrameB, mask, limited & ~mask, limits, motors, CoupledLinearAxes, Softness, ContactsEnabled, breaks, reportsOnly, breakForce, breakTorque);

        private static int Bit(JointAxis axis) => JointChecks.Bit((int)axis, AxisCount, nameof(axis));
    }
}
