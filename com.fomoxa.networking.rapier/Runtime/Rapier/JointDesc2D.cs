using System;
using System.Numerics;

namespace Fomoxa.Networking.Rapier
{
    public readonly struct JointDesc2D
    {
        internal const int AxisCount = 3;
        internal const int LinearAxes = 0b011;
        internal const int AllAxes = 0b111;

        private readonly int locked;
        private readonly int limited;
        private readonly JointAxes<JointLimit> limits;
        private readonly JointAxes<JointMotorDesc> motors;
        private readonly bool breaks;
        private readonly bool reportsOnly;
        private readonly float breakForce;
        private readonly float breakTorque;

        public JointDesc2D(Vector2 anchorA, float frameA, Vector2 anchorB, float frameB)
            : this(anchorA, frameA, anchorB, frameB, 0, 0, default, default, false, default, false, false, false, 0f, 0f)
        {
        }

        private JointDesc2D(
            Vector2 anchorA,
            float frameA,
            Vector2 anchorB,
            float frameB,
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

        public Vector2 AnchorA { get; }

        public float FrameA { get; }

        public Vector2 AnchorB { get; }

        public float FrameB { get; }

        public bool CoupledLinearAxes { get; }

        public JointSoftness Softness { get; }

        public bool ContactsEnabled { get; }

        public float BreakForce => breaks ? breakForce : float.PositiveInfinity;

        public float BreakTorque => breaks ? breakTorque : float.PositiveInfinity;

        public bool BreakReportsOnly => breaks && reportsOnly;

        internal int LockedMask => locked;

        internal int LimitedMask => limited;

        public static JointDesc2D Fixed(Vector2 anchorA, float frameA, Vector2 anchorB, float frameB) =>
            new JointDesc2D(anchorA, frameA, anchorB, frameB).Locking(AllAxes);

        public static JointDesc2D Revolute(Vector2 anchorA, float frameA, Vector2 anchorB, float frameB) =>
            new JointDesc2D(anchorA, frameA, anchorB, frameB).Locking(LinearAxes);

        public static JointDesc2D Prismatic(Vector2 anchorA, float frameA, Vector2 anchorB, float frameB) =>
            new JointDesc2D(anchorA, frameA, anchorB, frameB).Locking(AllAxes & ~Bit(JointAxis2D.LinearX));

        public static JointDesc2D Rope(Vector2 anchorA, Vector2 anchorB, float maxLength)
        {
            if (!(maxLength > 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(maxLength), maxLength, "a rope needs a positive length");
            }

            return new JointDesc2D(anchorA, 0f, anchorB, 0f)
                .WithCoupledLinearAxes(true)
                .WithLimit(JointAxis2D.LinearX, 0f, maxLength);
        }

        public static JointDesc2D Spring(Vector2 anchorA, Vector2 anchorB, float restLength, float stiffness, float damping)
        {
            if (!(restLength >= 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(restLength), restLength, "a spring needs a rest length that is not negative");
            }

            return new JointDesc2D(anchorA, 0f, anchorB, 0f)
                .WithCoupledLinearAxes(true)
                .WithMotor(JointAxis2D.LinearX, new JointMotorDesc(restLength, 0f, stiffness, damping, float.MaxValue));
        }

        public JointMotion MotionOf(JointAxis2D axis)
        {
            int bit = Bit(axis);
            return (locked & bit) != 0 ? JointMotion.Locked : (limited & bit) != 0 ? JointMotion.Limited : JointMotion.Free;
        }

        public JointLimit LimitOf(JointAxis2D axis)
        {
            Bit(axis);
            return limits[(int)axis];
        }

        public JointMotorDesc MotorOf(JointAxis2D axis)
        {
            Bit(axis);
            return motors[(int)axis];
        }

        public JointDesc2D WithAxis(JointAxis2D axis, JointMotion motion)
        {
            int bit = Bit(axis);
            JointChecks.Motion(motion);
            int newLocked = motion == JointMotion.Locked ? locked | bit : locked & ~bit;
            int newLimited = motion == JointMotion.Limited ? limited | bit : limited & ~bit;
            return new JointDesc2D(AnchorA, FrameA, AnchorB, FrameB, newLocked, newLimited, limits, motors, CoupledLinearAxes, Softness, ContactsEnabled, breaks, reportsOnly, breakForce, breakTorque);
        }

        public JointDesc2D WithLimit(JointAxis2D axis, float min, float max)
        {
            int bit = Bit(axis);
            var limit = new JointLimit(min, max);
            return new JointDesc2D(AnchorA, FrameA, AnchorB, FrameB, locked & ~bit, limited | bit, limits.With((int)axis, limit), motors, CoupledLinearAxes, Softness, ContactsEnabled, breaks, reportsOnly, breakForce, breakTorque);
        }

        public JointDesc2D WithMotor(JointAxis2D axis, JointMotorDesc motor)
        {
            Bit(axis);
            return new JointDesc2D(AnchorA, FrameA, AnchorB, FrameB, locked, limited, limits, motors.With((int)axis, motor), CoupledLinearAxes, Softness, ContactsEnabled, breaks, reportsOnly, breakForce, breakTorque);
        }

        public JointDesc2D WithCoupledLinearAxes(bool coupled) =>
            new JointDesc2D(AnchorA, FrameA, AnchorB, FrameB, locked, limited, limits, motors, coupled, Softness, ContactsEnabled, breaks, reportsOnly, breakForce, breakTorque);

        public JointDesc2D WithSoftness(JointSoftness softness) =>
            new JointDesc2D(AnchorA, FrameA, AnchorB, FrameB, locked, limited, limits, motors, CoupledLinearAxes, softness, ContactsEnabled, breaks, reportsOnly, breakForce, breakTorque);

        public JointDesc2D WithContacts(bool enabled) =>
            new JointDesc2D(AnchorA, FrameA, AnchorB, FrameB, locked, limited, limits, motors, CoupledLinearAxes, Softness, enabled, breaks, reportsOnly, breakForce, breakTorque);

        public JointDesc2D WithBreak(float force, float torque)
        {
            JointChecks.Threshold(force, nameof(force));
            JointChecks.Threshold(torque, nameof(torque));
            return new JointDesc2D(AnchorA, FrameA, AnchorB, FrameB, locked, limited, limits, motors, CoupledLinearAxes, Softness, ContactsEnabled, true, false, force, torque);
        }

        public JointDesc2D WithBreakReport(float force, float torque)
        {
            JointChecks.Threshold(force, nameof(force));
            JointChecks.Threshold(torque, nameof(torque));
            return new JointDesc2D(AnchorA, FrameA, AnchorB, FrameB, locked, limited, limits, motors, CoupledLinearAxes, Softness, ContactsEnabled, true, true, force, torque);
        }

        internal JointDesc2D WithB(Vector2 anchorB, float frameB) =>
            new JointDesc2D(AnchorA, FrameA, anchorB, frameB, locked, limited, limits, motors, CoupledLinearAxes, Softness, ContactsEnabled, breaks, reportsOnly, breakForce, breakTorque);

        private JointDesc2D Locking(int mask) =>
            new JointDesc2D(AnchorA, FrameA, AnchorB, FrameB, mask, limited & ~mask, limits, motors, CoupledLinearAxes, Softness, ContactsEnabled, breaks, reportsOnly, breakForce, breakTorque);

        private static int Bit(JointAxis2D axis) => JointChecks.Bit((int)axis, AxisCount, nameof(axis));
    }
}
