using System;

namespace Fomoxa.Networking.Rapier
{
    public static class RapierPackage
    {
        public const string CoreVersion = "0.15.0";

        public static void CheckCore()
        {
            if (!NetworkRuntime.IsCompatible(NetworkRuntime.Version, CoreVersion))
            {
                throw new InvalidOperationException($"com.fomoxa.networking.rapier needs com.fomoxa.networking {CoreVersion} or a later patch of the same minor version; the project has {NetworkRuntime.Version}");
            }
        }
    }
}
