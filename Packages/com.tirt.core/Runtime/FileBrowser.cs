using System;
using System.IO;
using UnityEngine;

namespace Tirt.Core
{
    /// <summary>
    /// Opens a local folder in the system file browser, or a file in its default app, in builds and the Editor.
    /// </summary>
    public static class FileBrowser
    {
        /// <summary>
        /// Windows receives the plain path after <c>file:///</c> so paths with spaces and non-ASCII names work;
        /// macOS and Linux receive an escaped file URI.
        /// </summary>
        public static void Open(string path)
        {
            string fullPath = Path.GetFullPath(path);
            if (!Directory.Exists(fullPath) && !File.Exists(fullPath))
            {
                throw new FileNotFoundException(
                    $"Expected an existing folder or file to open; actual: '{fullPath}' is missing.",
                    fullPath
                );
            }

            bool windows = Application.platform is RuntimePlatform.WindowsPlayer or RuntimePlatform.WindowsEditor;
            Application.OpenURL(windows ? "file:///" + fullPath : new Uri(fullPath).AbsoluteUri);
        }
    }
}
