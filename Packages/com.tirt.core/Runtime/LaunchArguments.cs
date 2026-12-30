using System;

namespace Tirt.Core
{
    /// <summary>Case-insensitive command-line launch argument queries.</summary>
    public static class LaunchArguments
    {
        /// <summary>Returns true when <paramref name="launchArg"/> is present in command-line arguments.</summary>
        public static bool Has(string launchArg)
        {
            if (string.IsNullOrWhiteSpace(launchArg))
                return false;

            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], launchArg, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        /// <summary>Reads the value immediately following <paramref name="launchArg"/>, if present.</summary>
        public static bool TryGetValue(string launchArg, out string value)
        {
            value = null;
            if (string.IsNullOrWhiteSpace(launchArg))
                return false;

            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], launchArg, StringComparison.OrdinalIgnoreCase))
                {
                    value = args[i + 1];
                    return true;
                }
            }

            return false;
        }
    }
}
