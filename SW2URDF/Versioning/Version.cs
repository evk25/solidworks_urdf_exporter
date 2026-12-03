using SW2URDF.Utilities;
using System.Diagnostics;
using System.Reflection;

namespace SW2URDF.Versioning
{
    internal class Version
    {
        public static string GetCommitVersion()
        {
            // Getting commit version which is attached to the latest git commit
            Assembly assembly = typeof(Logger).Assembly;
            string infoVersion = assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            if (!string.IsNullOrWhiteSpace(infoVersion))
            {
                return infoVersion;
            }

            string location = assembly.Location;
            if (!string.IsNullOrEmpty(location))
            {
                string productVersion = FileVersionInfo.GetVersionInfo(location).ProductVersion;
                if (!string.IsNullOrWhiteSpace(productVersion))
                {
                    return productVersion;
                }
            }

            return "unknown";
        }

        public static string GetBuildVersion()
        {
            // Getting AssemblyVersion which is auto incremented for each build. See the AssemblyInfo.cs
            return typeof(Logger).Assembly.GetName().Version?.ToString() ?? "unknown";
        }
    }
}