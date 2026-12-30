using System;
using System.IO;
using System.Text;

namespace Tirt.SteamPipe
{
    public readonly struct SteamPipeUploadRequest
    {
        public string SteamCmdPath { get; }
        public string Username { get; }
        public uint AppId { get; }
        public uint DepotId { get; }
        public string ContentRoot { get; }
        public string Description { get; }
        public string Branch { get; }
        public bool Preview { get; }

        public SteamPipeUploadRequest(
            string steamCmdPath,
            string username,
            uint appId,
            uint depotId,
            string contentRoot,
            string description,
            string branch,
            bool preview
        )
        {
            SteamCmdPath = steamCmdPath;
            Username = username;
            AppId = appId;
            DepotId = depotId;
            ContentRoot = contentRoot;
            Description = description;
            Branch = branch;
            Preview = preview;
        }
    }

    /// <summary>Generates and validates SteamPipe <c>AppBuild</c> VDF scripts (pure string/IO for unit testing).</summary>
    public static class SteamPipeVdfGenerator
    {
        public static bool ValidateBranchAndDescription(string branch, string description, out string error)
        {
            error = null;
            string trimmedBranch = branch?.Trim() ?? string.Empty;
            if (string.Equals(trimmedBranch, "default", StringComparison.OrdinalIgnoreCase))
            {
                error =
                    "Steam does not allow SteamCMD to set the default branch live. Leave Branch empty or use a beta branch.";
                return false;
            }

            if (ContainsLineBreak(trimmedBranch))
            {
                error = "Steam branch names cannot contain line breaks.";
                return false;
            }

            if (ContainsLineBreak(description ?? string.Empty))
            {
                error = "Steam build descriptions cannot contain line breaks.";
                return false;
            }

            return true;
        }

        public static string BuildVdfContent(SteamPipeUploadRequest request, string outputDirectory)
        {
            var script = new StringBuilder();
            script.AppendLine("\"AppBuild\"");
            script.AppendLine("{");
            AppendValue(script, "AppID", request.AppId.ToString(), 1);
            AppendValue(script, "Desc", request.Description ?? string.Empty, 1);
            AppendValue(script, "ContentRoot", NormalizeVdfPath(request.ContentRoot ?? string.Empty), 1);
            AppendValue(script, "BuildOutput", NormalizeVdfPath(outputDirectory ?? string.Empty), 1);
            if (request.Preview)
                AppendValue(script, "Preview", "1", 1);
            if (!request.Preview && !string.IsNullOrWhiteSpace(request.Branch))
                AppendValue(script, "SetLive", request.Branch.Trim(), 1);
            script.AppendLine("\t\"Depots\"");
            script.AppendLine("\t{");
            script.AppendLine($"\t\t\"{request.DepotId}\"");
            script.AppendLine("\t\t{");
            script.AppendLine("\t\t\t\"FileMapping\"");
            script.AppendLine("\t\t\t{");
            AppendValue(script, "LocalPath", "*", 4);
            AppendValue(script, "DepotPath", ".", 4);
            AppendValue(script, "Recursive", "1", 4);
            script.AppendLine("\t\t\t}");
            script.AppendLine("\t\t}");
            script.AppendLine("\t}");
            script.AppendLine("}");
            return script.ToString();
        }

        public static string WriteBuildScript(
            SteamPipeUploadRequest request,
            string scriptDirectory,
            string outputDirectory
        )
        {
            Directory.CreateDirectory(scriptDirectory);
            Directory.CreateDirectory(outputDirectory);

            string path = Path.Combine(scriptDirectory, $"app_build_{request.AppId}_{Guid.NewGuid():N}.vdf");
            File.WriteAllText(
                path,
                BuildVdfContent(request, outputDirectory),
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)
            );
            return path;
        }

        private static void AppendValue(StringBuilder builder, string key, string value, int indentation)
        {
            builder.Append('\t', indentation);
            builder.Append('"').Append(EscapeVdfValue(key)).Append("\" \"");
            builder.Append(EscapeVdfValue(value)).AppendLine("\"");
        }

        private static string NormalizeVdfPath(string path) => path.Replace('\\', '/');

        private static string EscapeVdfValue(string value) => value.Replace("\\", "\\\\").Replace("\"", "\\\"");

        private static bool ContainsLineBreak(string value) => value.Contains("\r") || value.Contains("\n");
    }
}
