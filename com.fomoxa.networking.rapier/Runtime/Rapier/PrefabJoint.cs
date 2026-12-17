using System;

namespace Fomoxa.Networking.Rapier
{
    public readonly struct PrefabJoint
    {
        public const int World = -1;

        public PrefabJoint(int body, int connectedBody, in JointDesc desc)
            : this(body, connectedBody, desc, false)
        {
        }

        private PrefabJoint(int body, int connectedBody, in JointDesc desc, bool autoConfigure)
        {
            PrefabJoints.Check(body, connectedBody);
            Body = body;
            ConnectedBody = connectedBody;
            Desc = desc;
            AutoConfigure = autoConfigure;
        }

        public int Body { get; }

        public int ConnectedBody { get; }

        public JointDesc Desc { get; }

        public bool AutoConfigure { get; }

        public PrefabJoint WithAutoConfigure(bool enabled) => new PrefabJoint(Body, ConnectedBody, Desc, enabled);
    }

    public readonly struct PrefabJoint2D
    {
        public const int World = -1;

        public PrefabJoint2D(int body, int connectedBody, in JointDesc2D desc)
            : this(body, connectedBody, desc, false)
        {
        }

        private PrefabJoint2D(int body, int connectedBody, in JointDesc2D desc, bool autoConfigure)
        {
            PrefabJoints.Check(body, connectedBody);
            Body = body;
            ConnectedBody = connectedBody;
            Desc = desc;
            AutoConfigure = autoConfigure;
        }

        public int Body { get; }

        public int ConnectedBody { get; }

        public JointDesc2D Desc { get; }

        public bool AutoConfigure { get; }

        public PrefabJoint2D WithAutoConfigure(bool enabled) => new PrefabJoint2D(Body, ConnectedBody, Desc, enabled);
    }

    internal static class PrefabJoints
    {
        public static void Check(int body, int connectedBody)
        {
            if (body < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(body), body, "a joint names a body of the object, an index of at least 0");
            }

            if (connectedBody < -1 || connectedBody == body)
            {
                throw new ArgumentOutOfRangeException(nameof(connectedBody), connectedBody, "the connected body is another body of the object, or World");
            }
        }
    }
}
